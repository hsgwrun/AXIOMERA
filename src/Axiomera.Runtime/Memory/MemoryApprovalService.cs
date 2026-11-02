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
    private sealed class CandidateState(PendingMemoryCandidate candidate)
    {
        public PendingMemoryCandidate Candidate { get; } = candidate;
        public SemaphoreSlim Gate { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<Guid, CandidateState> _pending = new();

    public IReadOnlyCollection<PendingMemoryCandidate> Pending =>
        _pending.Values
            .Select(state => state.Candidate)
            .OrderBy(candidate => candidate.ProposedAt)
            .ToArray();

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

        _pending.TryAdd(candidate.Id, new CandidateState(candidate));
        return candidate;
    }

    public async Task<MemoryEntry?> ApproveAsync(Guid candidateId, CancellationToken cancellationToken)
    {
        if (!_pending.TryGetValue(candidateId, out var state))
        {
            return null;
        }

        await state.Gate.WaitAsync(cancellationToken);
        try
        {
            if (!_pending.TryGetValue(candidateId, out var current) ||
                !ReferenceEquals(current, state))
            {
                return null;
            }

            var saved = await store.SaveAsync(
                state.Candidate.Category,
                state.Candidate.Content,
                state.Candidate.Importance,
                cancellationToken);

            _pending.TryRemove(new KeyValuePair<Guid, CandidateState>(candidateId, state));
            return saved;
        }
        finally
        {
            state.Gate.Release();
        }
    }

    public bool Reject(Guid candidateId)
    {
        if (!_pending.TryGetValue(candidateId, out var state))
        {
            return false;
        }

        state.Gate.Wait();
        try
        {
            return _pending.TryRemove(new KeyValuePair<Guid, CandidateState>(candidateId, state));
        }
        finally
        {
            state.Gate.Release();
        }
    }
}
