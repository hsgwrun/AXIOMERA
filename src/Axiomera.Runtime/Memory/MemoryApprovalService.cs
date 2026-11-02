using System.Collections.Concurrent;
using Chitose.Core;

namespace Axiomera.Runtime.Memory;

public sealed record PendingMemoryCandidate(
    Guid Id,
    string Category,
    string Content,
    int Importance,
    DateTimeOffset ProposedAt);

/// <summary>
/// Memory is never persisted merely because a candidate was proposed.
/// A caller must explicitly approve the candidate.
/// A candidate remains pending when persistence fails, allowing the user to retry.
/// </summary>
public sealed class MemoryApprovalService(IMemoryStore store)
{
    private readonly ConcurrentDictionary<Guid, PendingMemoryCandidate> _pending = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _approvalGates = new();

    public IReadOnlyCollection<PendingMemoryCandidate> Pending =>
        _pending.Values.OrderBy(candidate => candidate.ProposedAt).ToArray();

    public PendingMemoryCandidate Propose(string category, string content, int importance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        if (importance is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(importance));
        }

        var candidate = new PendingMemoryCandidate(
            Guid.NewGuid(),
            category.Trim(),
            content.Trim(),
            importance,
            DateTimeOffset.UtcNow);

        _pending.TryAdd(candidate.Id, candidate);
        return candidate;
    }

    public async Task<MemoryEntry?> ApproveAsync(Guid candidateId, CancellationToken cancellationToken)
    {
        if (!_pending.TryGetValue(candidateId, out _))
        {
            return null;
        }

        var gate = _approvalGates.GetOrAdd(candidateId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!_pending.TryGetValue(candidateId, out var candidate))
            {
                return null;
            }

            var saved = await store.SaveAsync(
                candidate.Category,
                candidate.Content,
                candidate.Importance,
                cancellationToken);

            _pending.TryRemove(candidateId, out _);
            return saved;
        }
        finally
        {
            gate.Release();
            if (!_pending.ContainsKey(candidateId) &&
                _approvalGates.TryRemove(candidateId, out var removedGate))
            {
                removedGate.Dispose();
            }
        }
    }

    public bool Reject(Guid candidateId)
    {
        if (!_pending.TryRemove(candidateId, out _))
        {
            return false;
        }

        // A currently executing approval re-checks Pending while holding this gate.
        if (_approvalGates.TryGetValue(candidateId, out var gate))
        {
            gate.Wait();
            try { }
            finally { gate.Release(); }
        }

        return true;
    }
}
