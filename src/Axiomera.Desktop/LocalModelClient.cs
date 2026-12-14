using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Axiomera.Desktop;

internal sealed class LocalModelClient(HttpClient httpClient, Uri baseAddress)
{
    internal static HttpMessageHandler CreateHttpMessageHandler() =>
        new HttpClientHandler
        {
            // Never forward chat prompts or authorization headers to a redirect target.
            AllowAutoRedirect = false
        };

    public async Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var response = await httpClient.GetAsync(
            new Uri(baseAddress, "models"),
            cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw await CreateHttpExceptionAsync(response, cancellationToken).ConfigureAwait(false);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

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

    private static async Task<HttpRequestException> CreateHttpExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var modelMissing = response.StatusCode == HttpStatusCode.NotFound;
        if (!modelMissing && response.StatusCode == HttpStatusCode.BadRequest)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("error", out var error))
                {
                    var message = error.ValueKind == JsonValueKind.String
                        ? error.GetString()
                        : error.TryGetProperty("message", out var messageElement) ? messageElement.GetString() : null;
                    modelMissing = message?.Contains("model", StringComparison.OrdinalIgnoreCase) == true &&
                        (message.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                         message.Contains("does not exist", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (JsonException)
            {
                // Keep the HTTP status classification for malformed error payloads.
            }
        }

        return new HttpRequestException(
            modelMissing ? "The selected local model was not found." : "The local server returned an HTTP error.",
            null, response.StatusCode);
    }
    public async Task<string> ReplyAsync(
        string model,
        IReadOnlyList<ChatMessage> conversation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var messages = conversation.Select(message =>
            (object)new { role = message.Role, content = message.Content })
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
            cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw await CreateHttpExceptionAsync(response, cancellationToken);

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
