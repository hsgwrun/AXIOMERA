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
        if (!_pending.TryGetValue(candidateId, out var candidate))
        {
            return null;
        }

        var saved = await store.SaveAsync(
            candidate.Category,
            candidate.Content,
            candidate.Importance,
            cancellationToken);

        // Remove only after storage succeeds. Concurrent duplicate approvals may both
        // call SaveAsync; the store's duplicate check makes this idempotent.
        _pending.TryRemove(candidateId, out _);
        return saved;
    }

    public bool Reject(Guid candidateId) => _pending.TryRemove(candidateId, out _);
}
