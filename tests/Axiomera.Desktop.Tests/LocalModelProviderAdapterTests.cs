using System.Net;
using System.Text;
using System.Text.Json;
using Axiomera.Desktop;
using Chitose.Core;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class LocalModelProviderAdapterTests
{
    [Fact]
    public async Task GenerateAsync_UsesLatestSelectedModelForEachRequest()
    {
        var handler = new ModelCaptureHandler();
        using var httpClient = new HttpClient(handler);
        var client = new LocalModelClient(httpClient, new Uri("http://127.0.0.1:1234/v1/"));
        var selectedModel = "gemma4:e4b";
        var adapter = new LocalModelProviderAdapter(client, () => selectedModel);
        var conversation = new[] { new ConversationMessage("user", "test") };

        await adapter.GenerateAsync(conversation, CancellationToken.None);
        selectedModel = "gpt-oss:20b";
        await adapter.GenerateAsync(conversation, CancellationToken.None);

        Assert.Equal(new[] { "gemma4:e4b", "gpt-oss:20b" }, handler.Models);
    }

    private sealed class ModelCaptureHandler : HttpMessageHandler
    {
        public List<string> Models { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(body);
            Models.Add(document.RootElement.GetProperty("model").GetString()!);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"choices\":[{\"message\":{\"content\":\"test reply\"}}]}",
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }
}
