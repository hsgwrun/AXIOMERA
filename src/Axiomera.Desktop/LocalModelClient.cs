using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Axiomera.Desktop;

internal sealed class LocalModelClient(HttpClient httpClient, Uri baseAddress)
{
    private const string SystemPrompt =
        "You are AXIOMERA, a local desktop AI companion. Reply in the user's language. " +
        "This build has no computer-operation tools connected, so do not claim to edit files or control the desktop.";

    internal static HttpMessageHandler CreateHttpMessageHandler() =>
        new HttpClientHandler
        {
            // Never forward chat prompts or authorization headers to a redirect target.
            AllowAutoRedirect = false
        };

    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(
            new Uri(baseAddress, "models"),
            cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(cancellationToken));

        if (!document.RootElement.TryGetProperty("data", out var data) ||
            data.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The local server returned an unexpected model list.");
        }

        return data.EnumerateArray()
            .Select(model => model.TryGetProperty("id", out var id) ? id.GetString() : null)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToArray();
    }

    public async Task<string> ReplyAsync(
        string model,
        IReadOnlyList<ChatMessage> conversation,
        CancellationToken cancellationToken)
    {
        var messages = new object[]
        {
            new { role = "system", content = SystemPrompt }
        }.Concat(conversation.Select(message =>
            (object)new { role = message.Role, content = message.Content }))
         .ToArray();

        var payload = JsonSerializer.Serialize(new
        {
            model,
            messages,
            stream = false
        });

        using var request = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await httpClient.PostAsync(
            new Uri(baseAddress, "chat/completions"),
            request,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(cancellationToken));

        if (!document.RootElement.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0 ||
            !choices[0].TryGetProperty("message", out var messageElement) ||
            !messageElement.TryGetProperty("content", out var contentElement) ||
            contentElement.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException("The local server returned an unexpected chat response.");
        }

        return contentElement.GetString() ?? string.Empty;
    }
}
