using System.Collections.Concurrent;
using Chitose.Core.Emotion;
using Axiomera.Runtime.Events;

namespace Axiomera.Runtime.Emotion;

/// <summary>
/// Background mood coordinator. Conversation events and important runtime
/// events enqueue sanitized event kinds; a timer applies elapsed-time decay.
/// Failures are isolated so the foreground conversation remains available.
/// </summary>
public sealed class EmotionBackgroundService : IAsyncDisposable
{
    private readonly IEventBus _events;
    private readonly IEmotionStateStore _store;
    private readonly IEmotionContextProvider _contextProvider;
    private readonly IEmotionEvaluator _evaluator;
    private readonly IEmotionExpressionSink? _expressionSink;
    private readonly EmotionOptions _options;
    private const int MaximumPendingEventKinds = 256;
    private readonly ConcurrentQueue<string> _pendingEventKinds = new();
    private int _pendingEventCount;
    private readonly SemaphoreSlim _evaluationGate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private IDisposable? _subscription;
    private Task? _timerTask;
    private PersistentMood? _mood;
    private SessionEmotion? _sessionEmotion;
    private DateTimeOffset _lastEvaluationAt = DateTimeOffset.MinValue;
    private int _started;
    private int _paused;
    private int _disposed;

    public EmotionBackgroundService(
        IEventBus events,
        IEmotionStateStore store,
        IEmotionContextProvider contextProvider,
        IEmotionEvaluator evaluator,
        EmotionOptions? options = null,
        IEmotionExpressionSink? expressionSink = null)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _options = (options ?? EmotionOptions.Default).Validate();
        _expressionSink = expressionSink;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Interlocked.CompareExchange(ref _started, 1, 0) != 0)
            return;

        try
        {
            _mood = await _store.LoadMoodAsync(cancellationToken)
                ?? new PersistentMood(new EmotionVector(), DateTimeOffset.UtcNow);
            _subscription = _events.Subscribe(OnRuntimeEventAsync);

            if (_options.EnableAutomaticEvaluation)
                _timerTask = RunTimerAsync(_shutdown.Token);
        }
        catch
        {
            Interlocked.Exchange(ref _started, 0);
            _subscription?.Dispose();
            _subscription = null;
            throw;
        }
    }

    public bool IsPaused => Volatile.Read(ref _paused) != 0;

    public async Task PauseAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        Interlocked.Exchange(ref _paused, 1);

        // Wait until any evaluation already in progress has observed the pause boundary
        // and completed before reporting that background work is fully paused.
        await _evaluationGate.WaitAsync(cancellationToken);
        _evaluationGate.Release();
    }

    public Task ResumeAsync()
    {
        EnsureStarted();
        Interlocked.Exchange(ref _paused, 0);
        return Task.CompletedTask;
    }

    /// <summary>Updates short-lived emotion for the active conversation only.</summary>
    public async Task SetSessionEmotionAsync(
        Guid sessionId,
        EmotionVector emotion,
        CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        ArgumentNullException.ThrowIfNull(emotion);
        _sessionEmotion = new SessionEmotion(emotion.Normalize(), DateTimeOffset.UtcNow, sessionId);
        await PublishExpressionAsync(cancellationToken);
    }

    public async Task ClearSessionEmotionAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        _sessionEmotion = null;
        await PublishExpressionAsync(cancellationToken);
    }

    /// <summary>Returns a diagnostic snapshot only; it is not injected into chat responses.</summary>
    public (PersistentMood? Mood, SessionEmotion? Session) GetDiagnosticSnapshot()
    {
        EnsureStarted();
        return (_mood, _sessionEmotion);
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        await _evaluationGate.WaitAsync(cancellationToken);
        try
        {
            await _store.ResetMoodAsync(cancellationToken);
            _mood = new PersistentMood(new EmotionVector(), DateTimeOffset.UtcNow);
            _sessionEmotion = null;
            while (_pendingEventKinds.TryDequeue(out _))
                Interlocked.Decrement(ref _pendingEventCount);
            await PublishExpressionAsync(cancellationToken);
        }
        finally
        {
            _evaluationGate.Release();
        }
    }

    public async Task EvaluateNowAsync(CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        if (IsPaused)
            return;

        await _evaluationGate.WaitAsync(cancellationToken);
        try
        {
            if (IsPaused)
                return;

            var now = DateTimeOffset.UtcNow;
            if (now - _lastEvaluationAt < _options.MinimumEvaluationInterval)
                return;

            _mood ??= await _store.LoadMoodAsync(cancellationToken)
                ?? new PersistentMood(new EmotionVector(), now);

            var elapsedHours = Math.Max(0, (now - _mood.UpdatedAt).TotalHours);
            var decayed = Decay(_mood.Baseline, elapsedHours * _options.DecayPerHour);
            var context = await _contextProvider.GetContextAsync(cancellationToken);
            var eventKinds = new List<string>();
            while (_pendingEventKinds.TryDequeue(out var eventKind))
            {
                Interlocked.Decrement(ref _pendingEventCount);
                eventKinds.Add(eventKind);
            }

            try
            {
                var evaluated = await _evaluator.EvaluateAsync(decayed, context, eventKinds, cancellationToken);
                var nextMood = new PersistentMood(evaluated.Normalize(), now);
                await _store.SaveMoodAsync(nextMood, cancellationToken);
                _mood = nextMood;
                _lastEvaluationAt = now;
            }
            catch
            {
                foreach (var eventKind in eventKinds)
                    EnqueueEventKind(eventKind);
                throw;
            }

            await PublishExpressionAsync(cancellationToken);
        }
        finally
        {
            _evaluationGate.Release();
        }
    }

    private ValueTask OnRuntimeEventAsync(RuntimeEvent runtimeEvent, CancellationToken cancellationToken)
    {
        if (!IsPaused && runtimeEvent.Name == "ImportantEventOccurred")
        {
            var eventKind = SanitizeEventKind(runtimeEvent);
            if (eventKind is not null)
                EnqueueEventKind(eventKind);
        }

        return ValueTask.CompletedTask;
    }

    private void EnqueueEventKind(string eventKind)
    {
        Interlocked.Increment(ref _pendingEventCount);
        _pendingEventKinds.Enqueue(eventKind);

        while (Volatile.Read(ref _pendingEventCount) > MaximumPendingEventKinds &&
               _pendingEventKinds.TryDequeue(out _))
        {
            Interlocked.Decrement(ref _pendingEventCount);
        }
    }

    private static string? SanitizeEventKind(RuntimeEvent runtimeEvent)
    {
        if (runtimeEvent.Data.TryGetValue("kind", out var kind) &&
            kind is "ConversationPositive" or "ConversationDifficult" or "ConversationSurprising")
            return kind;

        return null;
    }

    private async Task RunTimerAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.DecayInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try { await EvaluateNowAsync(cancellationToken); }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
                catch { /* Background evaluation must never terminate foreground chat. */ }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task PublishExpressionAsync(CancellationToken cancellationToken)
    {
        if (_expressionSink is null || IsPaused)
            return;

        var mood = _mood?.Baseline ?? new EmotionVector();
        var emotion = _sessionEmotion?.Current ?? mood;
        await _expressionSink.ApplyAsync(new ExpressionSnapshot(emotion, DateTimeOffset.UtcNow).Normalize(), cancellationToken);
    }

    private static EmotionVector Decay(EmotionVector vector, double amount)
    {
        var delta = (int)Math.Ceiling(Math.Clamp(amount, 0, 100));
        return new EmotionVector(
            TowardZero(vector.Joy, delta), TowardZero(vector.Anger, delta),
            TowardZero(vector.Sadness, delta), TowardZero(vector.Amusement, delta),
            TowardZero(vector.Surprise, delta), TowardZero(vector.Trust, delta),
            TowardZero(vector.Confusion, delta), TowardZero(vector.Shyness, delta),
            TowardZero(vector.Excitement, delta), TowardZero(vector.Concern, delta));
    }

    private static int TowardZero(int value, int delta) =>
        value > 0 ? Math.Max(0, value - delta) : value < 0 ? Math.Min(0, value + delta) : 0;

    private void EnsureStarted()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Volatile.Read(ref _started) == 0)
            throw new InvalidOperationException("Emotion background service has not been started.");
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        _subscription?.Dispose();
        _shutdown.Cancel();

        if (_timerTask is not null)
        {
            try { await _timerTask; }
            catch (OperationCanceledException) { }
        }

        // Wait for any explicit EvaluateNowAsync / ResetAsync operation already in flight
        // before disposing the synchronization primitive they release in finally blocks.
        await _evaluationGate.WaitAsync();
        try
        {
            _sessionEmotion = null;
        }
        finally
        {
            _evaluationGate.Release();
        }

        _evaluationGate.Dispose();
        _shutdown.Dispose();
    }
}
