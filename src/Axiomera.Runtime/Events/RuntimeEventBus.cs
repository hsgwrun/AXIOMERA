namespace Axiomera.Runtime.Events;

public sealed record RuntimeEvent(
    string Name,
    DateTimeOffset Timestamp,
    Guid CorrelationId,
    IReadOnlyDictionary<string, string> Data);

public interface IEventBus
{
    IDisposable Subscribe(Func<RuntimeEvent, CancellationToken, ValueTask> handler);

    Task PublishAsync(RuntimeEvent runtimeEvent, CancellationToken cancellationToken);
}

public sealed class InMemoryEventBus : IEventBus
{
    private readonly object _sync = new();
    private readonly Dictionary<Guid, Func<RuntimeEvent, CancellationToken, ValueTask>> _handlers = new();

    public IDisposable Subscribe(Func<RuntimeEvent, CancellationToken, ValueTask> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);

        var id = Guid.NewGuid();
        lock (_sync)
        {
            _handlers.Add(id, handler);
        }

        return new Subscription(this, id);
    }

    public async Task PublishAsync(RuntimeEvent runtimeEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(runtimeEvent);

        Func<RuntimeEvent, CancellationToken, ValueTask>[] handlers;
        lock (_sync)
        {
            handlers = _handlers.Values.ToArray();
        }

        foreach (var handler in handlers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await handler(runtimeEvent, cancellationToken);
        }
    }

    private void Unsubscribe(Guid id)
    {
        lock (_sync)
        {
            _handlers.Remove(id);
        }
    }

    private sealed class Subscription(InMemoryEventBus owner, Guid id) : IDisposable
    {
        private InMemoryEventBus? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Unsubscribe(id);
        }
    }
}
