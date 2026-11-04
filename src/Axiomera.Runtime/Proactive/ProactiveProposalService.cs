using System.Collections.Concurrent;
using Axiomera.Runtime.Events;

namespace Axiomera.Runtime.Proactive;

public enum ProposalStatus
{
    Pending,
    Approved,
    Rejected
}

public sealed record ProactiveProposal(
    Guid Id,
    string Title,
    string Rationale,
    string SuggestedAction,
    DateTimeOffset CreatedAt,
    ProposalStatus Status);

/// <summary>
/// Stores user-reviewable suggestions. It never executes a suggested action.
/// </summary>
public sealed class ProactiveProposalService(IEventBus events)
{
    private readonly ConcurrentDictionary<Guid, ProactiveProposal> _proposals = new();

    public IReadOnlyCollection<ProactiveProposal> Pending =>
        _proposals.Values
            .Where(proposal => proposal.Status == ProposalStatus.Pending)
            .OrderBy(proposal => proposal.CreatedAt)
            .ToArray();

    public async Task<ProactiveProposal> ProposeAsync(
        string title,
        string rationale,
        string suggestedAction,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(rationale);
        ArgumentException.ThrowIfNullOrWhiteSpace(suggestedAction);

        var proposal = new ProactiveProposal(
            Guid.NewGuid(),
            title.Trim(),
            rationale.Trim(),
            suggestedAction.Trim(),
            DateTimeOffset.UtcNow,
            ProposalStatus.Pending);

        _proposals.TryAdd(proposal.Id, proposal);
        await events.PublishAsync(
            new RuntimeEvent(
                "ProactiveProposalCreated",
                DateTimeOffset.UtcNow,
                proposal.Id,
                new Dictionary<string, string> { ["title"] = proposal.Title }),
            cancellationToken);

        return proposal;
    }

    public async Task<bool> SetDecisionAsync(
        Guid proposalId,
        bool approved,
        CancellationToken cancellationToken)
    {
        if (!_proposals.TryGetValue(proposalId, out var current) ||
            current.Status != ProposalStatus.Pending)
        {
            return false;
        }

        var updated = current with
        {
            Status = approved ? ProposalStatus.Approved : ProposalStatus.Rejected
        };

        if (!_proposals.TryUpdate(proposalId, updated, current))
        {
            return false;
        }

        await events.PublishAsync(
            new RuntimeEvent(
                approved ? "ProactiveProposalApproved" : "ProactiveProposalRejected",
                DateTimeOffset.UtcNow,
                proposalId,
                new Dictionary<string, string> { ["title"] = current.Title }),
            cancellationToken);

        return true;
    }
}
