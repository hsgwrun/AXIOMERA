using Axiomera.Runtime.Emotion;
using Axiomera.Runtime.Events;
using Chitose.Core.Emotion;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class EmotionSystemTests
{
    [Fact]
    public void EmotionVector_Normalize_ClampsEveryAxis()
    {
        var normalized = new EmotionVector(Joy: 150, Anger: -4, Concern: 42).Normalize();
        Assert.Equal(100, normalized.Joy);
        Assert.Equal(0, normalized.Anger);
        Assert.Equal(42, normalized.Concern);
    }

    [Fact]
    public async Task JsonEmotionStateStore_PersistsAndResetsLongTermMood()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AxiomeraEmotionTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "mood.json");
        try
        {
            var store = new JsonEmotionStateStore(path);
            var mood = new PersistentMood(new EmotionVector(Joy: 35, Trust: 20), DateTimeOffset.UtcNow);
            await store.SaveMoodAsync(mood, CancellationToken.None);

            var loaded = await store.LoadMoodAsync(CancellationToken.None);
            Assert.Equal(35, loaded!.Baseline.Joy);
            Assert.Equal(20, loaded.Baseline.Trust);

            await store.ResetMoodAsync(CancellationToken.None);
            Assert.Null(await store.LoadMoodAsync(CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ContextProvider_UsesOnlyExplicitlyEnabledSources()
    {
        var called = 0;
        var sourceMap = new Dictionary<string, Func<CancellationToken, Task<string?>>>
        {
            ["weather"] = _ => { called++; return Task.FromResult<string?>("rain"); },
            ["room.sensor"] = _ => { called++; return Task.FromResult<string?>("warm"); }
        };
        var provider = new PermissionedEmotionContextProvider(
            new FixedEnvironmentPermissions(new HashSet<string> { "weather" }),
            sourceMap,
            new FixedTimeProvider(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.FromHours(9))));

        var context = await provider.GetContextAsync(CancellationToken.None);

        Assert.Equal(1, called);
        Assert.Equal("morning", context.TimeOfDay);
        Assert.Equal("rain", context.PermittedSignals!["weather"]);
        Assert.False(context.PermittedSignals.ContainsKey("room.sensor"));
    }

    [Fact]
    public async Task BackgroundService_ProcessesEventsAndCanResetWithoutExposingStateToChat()
    {
        var bus = new InMemoryEventBus();
        var store = new InMemoryEmotionStore();
        var provider = new FixedContextProvider();
        var service = new EmotionBackgroundService(
            bus, store, provider, new DefaultEmotionEvaluator(),
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, EnableAutomaticEvaluation: false));

        await service.StartAsync();
        await bus.PublishAsync(
            new RuntimeEvent("ImportantEventOccurred", DateTimeOffset.UtcNow, Guid.NewGuid(),
                new Dictionary<string, string> { ["kind"] = "ConversationPositive" }),
            CancellationToken.None);
        await service.EvaluateNowAsync();

        var snapshot = service.GetDiagnosticSnapshot();
        Assert.True(snapshot.Mood!.Baseline.Joy > 0);
        await service.ResetAsync();
        Assert.Equal(0, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);
        await service.DisposeAsync();
    }

    [Fact]
    public async Task OrdinaryConversationResponse_DoesNotInferPositiveEmotion()
    {
        var bus = new InMemoryEventBus();
        var store = new InMemoryEmotionStore();
        var service = new EmotionBackgroundService(
            bus, store, new FixedContextProvider(), new DefaultEmotionEvaluator(),
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, false));

        await service.StartAsync();
        await bus.PublishAsync(
            new RuntimeEvent("ConversationResponded", DateTimeOffset.UtcNow, Guid.NewGuid(),
                new Dictionary<string, string> { ["provider"] = "configured-llm" }),
            CancellationToken.None);
        await service.EvaluateNowAsync();

        Assert.Equal(0, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);
        await service.DisposeAsync();
    }

    [Fact]
    public async Task SessionEmotion_IsEphemeralAndDoesNotChangePersistentMood()
    {
        var bus = new InMemoryEventBus();
        var store = new InMemoryEmotionStore();
        var service = new EmotionBackgroundService(
            bus, store, new FixedContextProvider(), new DefaultEmotionEvaluator(),
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, false));

        await service.StartAsync();
        await service.SetSessionEmotionAsync(Guid.NewGuid(), new EmotionVector(Excitement: 80));
        Assert.Equal(80, service.GetDiagnosticSnapshot().Session!.Current.Excitement);
        Assert.Equal(0, service.GetDiagnosticSnapshot().Mood!.Baseline.Excitement);
        await service.DisposeAsync();
    }

    [Fact]
    public async Task PauseAsync_SuppressesEvaluationAndResumeAllowsItAgain()
    {
        var bus = new InMemoryEventBus();
        var store = new InMemoryEmotionStore();
        var service = new EmotionBackgroundService(
            bus,
            store,
            new FixedContextProvider(),
            new DefaultEmotionEvaluator(),
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, false));

        await service.StartAsync();
        await service.PauseAsync();
        await bus.PublishAsync(
            new RuntimeEvent("ImportantEventOccurred", DateTimeOffset.UtcNow, Guid.NewGuid(),
                new Dictionary<string, string> { ["kind"] = "ConversationPositive" }),
            CancellationToken.None);
        await service.EvaluateNowAsync();

        Assert.Equal(0, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);

        await service.ResumeAsync();
        await service.EvaluateNowAsync();

        Assert.Equal(3, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);
        await service.DisposeAsync();
    }

    [Fact]
    public async Task PauseAsync_PreservesPendingEventsForLaterEvaluation()
    {
        var bus = new InMemoryEventBus();
        var store = new InMemoryEmotionStore();
        var service = new EmotionBackgroundService(
            bus, store, new FixedContextProvider(), new DefaultEmotionEvaluator(),
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, false));

        await service.StartAsync();
        await bus.PublishAsync(
            new RuntimeEvent("ImportantEventOccurred", DateTimeOffset.UtcNow, Guid.NewGuid(),
                new Dictionary<string, string> { ["kind"] = "ConversationPositive" }),
            CancellationToken.None);
        await service.PauseAsync();
        await service.EvaluateNowAsync();
        Assert.Equal(0, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);

        await service.ResumeAsync();
        await service.EvaluateNowAsync();
        Assert.Equal(3, service.GetDiagnosticSnapshot().Mood!.Baseline.Joy);
        await service.DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_WaitsForInFlightEvaluationBeforeReleasingResources()
    {
        var bus = new InMemoryEventBus();
        var store = new BlockingEmotionStore();
        var evaluator = new BlockingEmotionEvaluator();
        var service = new EmotionBackgroundService(
            bus,
            store,
            new FixedContextProvider(),
            evaluator,
            new EmotionOptions(TimeSpan.FromDays(1), TimeSpan.Zero, 0.08, false));

        await service.StartAsync();
        var evaluation = service.EvaluateNowAsync();
        await evaluator.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var disposal = service.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);

        evaluator.Release.TrySetResult();
        await evaluation;
        await disposal;
    }

    private sealed class BlockingEmotionStore : IEmotionStateStore
    {
        public Task<PersistentMood?> LoadMoodAsync(CancellationToken cancellationToken) =>
            Task.FromResult<PersistentMood?>(null);
        public Task SaveMoodAsync(PersistentMood mood, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public Task ResetMoodAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class BlockingEmotionEvaluator : IEmotionEvaluator
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<EmotionVector> EvaluateAsync(
            EmotionVector currentMood,
            EmotionContext context,
            IReadOnlyList<string> sanitizedEventKinds,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return currentMood;
        }
    }

    private sealed class InMemoryEmotionStore : IEmotionStateStore
    {
        private PersistentMood? _mood;
        public Task<PersistentMood?> LoadMoodAsync(CancellationToken cancellationToken) => Task.FromResult(_mood);
        public Task SaveMoodAsync(PersistentMood mood, CancellationToken cancellationToken)
        {
            _mood = mood;
            return Task.CompletedTask;
        }
        public Task ResetMoodAsync(CancellationToken cancellationToken)
        {
            _mood = null;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedEnvironmentPermissions(HashSet<string> enabled) : IEnvironmentPermissionGate
    {
        public bool IsEnabled(string sourceId) => enabled.Contains(sourceId);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(9), "test", "test");
    }

    private sealed class FixedContextProvider : IEmotionContextProvider
    {
        public Task<EmotionContext> GetContextAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new EmotionContext(DateTimeOffset.UtcNow, TimeOfDay: "day"));
    }
}
