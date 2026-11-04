using Chitose.Core;

namespace Axiomera.Desktop;

/// <summary>
/// Adapts the desktop's OpenAI-compatible local HTTP client to the Chitose.Core contract.
/// The model is resolved for every request so changing the selection takes effect immediately.
/// </summary>
internal sealed class LocalModelProviderAdapter : ILLMProvider
{
    private readonly LocalModelClient _client;
    private readonly Func<string> _modelSelector;

    public LocalModelProviderAdapter(LocalModelClient client, Func<string> modelSelector)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _modelSelector = modelSelector ?? throw new ArgumentNullException(nameof(modelSelector));
    }

    public string ProviderName => "OpenAI-compatible local endpoint";

    public Task<string> GenerateAsync(
        IReadOnlyList<ConversationMessage> conversation,
        CancellationToken cancellationToken)
    {
        var model = _modelSelector();
        if (string.IsNullOrWhiteSpace(model))
            throw new InvalidOperationException("Select a local model before sending a message.");

        var messages = conversation
            .Select(message => new ChatMessage(message.Role, message.Role, message.Content))
            .ToArray();

        return _client.ReplyAsync(model, messages, cancellationToken);
    }
}
