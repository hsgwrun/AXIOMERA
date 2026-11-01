using Chitose.Core;
using Axiomera.Runtime.Events;

namespace Axiomera.Runtime;

public sealed class AgentRuntime(ChitoseAgent agent, IEventBus events)
{
    public async Task<string> ReplyAsync(
        IReadOnlyList<ConversationMessage> conversation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        var correlationId = Guid.NewGuid();

        await events.PublishAsync(
            new RuntimeEvent(
                "ConversationReceived",
                DateTimeOffset.UtcNow,
                correlationId,
                new Dictionary<string, string> { ["messageCount"] = conversation.Count.ToString() }),
            cancellationToken);

        var reply = await agent.ReplyAsync(conversation, cancellationToken);

        await events.PublishAsync(
            new RuntimeEvent(
                "ConversationResponded",
                DateTimeOffset.UtcNow,
                correlationId,
                new Dictionary<string, string> { ["provider"] = "configured-llm" }),
            cancellationToken);

        return reply;
    }
}
