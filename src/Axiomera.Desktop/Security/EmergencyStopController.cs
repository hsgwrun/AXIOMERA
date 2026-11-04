using Axiomera.Runtime.Tools;

namespace Axiomera.Desktop.Security;

/// <summary>
/// Shared cancellation source for active model and tool operations.
/// Reset is explicit and must be initiated by the user-facing application layer.
/// </summary>
public sealed class EmergencyStopController : IDisposable, IEmergencyStopSignal
{
    private readonly object _sync = new();
    private CancellationTokenSource _source = new();
    private bool _disposed;

    public bool IsStopped
    {
        get
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _source.IsCancellationRequested;
            }
        }
    }

    public CancellationToken Token
    {
        get
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _source.Token;
            }
        }
    }

    public void Stop()
    {
        CancellationTokenSource source;

        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            source = _source;
        }

        source.Cancel();
    }

    public void Reset()
    {
        CancellationTokenSource previous;

        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_source.IsCancellationRequested)
            {
                return;
            }

            previous = _source;
            _source = new CancellationTokenSource();
        }

        previous.Dispose();
    }

    public void Dispose()
    {
        CancellationTokenSource source;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            source = _source;
        }

        source.Dispose();
    }
}
