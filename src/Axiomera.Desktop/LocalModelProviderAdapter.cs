using Chitose.Core;

namespace Axiomera.Desktop;

/// <summary>
/// Adapts the desktop's OpenAI-compatible local HTTP client to the Chitose.Core contract.
/// </summary>
internal sealed class LocalModelProviderAdapter(LocalModelClient client, string model) : ILLMProvider
{
    public string ProviderName => "OpenAI-compatible local endpoint";

    public Task<string> GenerateAsync(
        IReadOnlyList<ConversationMessage> conversation,
        CancellationToken cancellationToken)
    {
        var messages = conversation
            .Select(message => new ChatMessage(message.Role, message.Role, message.Content))
            .ToArray();

        return client.ReplyAsync(model, messages, cancellationToken);
    }
}
