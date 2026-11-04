using System.Net;
using System.Text;
using System.Text.Json;
using Axiomera.Desktop;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class LocalModelClientResponseTests
{
    [Fact]
    public async Task ListModelsAsync_ReturnsModelIds()
    {
        using var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, """{"data":[{"id":"gpt-oss:20b"},{"id":"gemma4:e4b"},{"object":"model"}]}"""));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        var models = await modelClient.ListModelsAsync(CancellationToken.None);

        Assert.Equal(new[] { "gpt-oss:20b", "gemma4:e4b" }, models);
    }

    [Fact]
    public async Task ListModelsAsync_RejectsMissingDataArray()
    {
        using var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, """{"models":[]}"""));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            modelClient.ListModelsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ListModelsAsync_RejectsMalformedJson()
    {
        using var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, """{"data":[ """));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            modelClient.ListModelsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReplyAsync_ReturnsAssistantContent()
    {
        using var client = CreateClient(_ => JsonResponse(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"role":"assistant","content":"hello from local model"}}]}"""));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        var reply = await modelClient.ReplyAsync(
            "gpt-oss:20b",
            [new ChatMessage("User", "user", "hello")],
            CancellationToken.None);

        Assert.Equal("hello from local model", reply);
    }

    [Theory]
    [InlineData("""{"choices":[]}""")]
    [InlineData("""{"choices":[{"message":{}}]}""")]
    [InlineData("""{"choices":[{"message":{"content":42}}]}""")]
    [InlineData("""{"choices":[{"text":"wrong shape"}]}""")]
    public async Task ReplyAsync_RejectsIncompleteOrUnexpectedResponse(string json)
    {
        using var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, json));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            modelClient.ReplyAsync(
                "gpt-oss:20b",
                [new ChatMessage("User", "user", "hello")],
                CancellationToken.None));
    }

    [Fact]
    public async Task ReplyAsync_RejectsMalformedJson()
    {
        using var client = CreateClient(_ => JsonResponse(HttpStatusCode.OK, """{"choices":["""));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            modelClient.ReplyAsync(
                "gpt-oss:20b",
                [new ChatMessage("User", "user", "hello")],
                CancellationToken.None));
    }

    [Fact]
    public async Task ReplyAsync_SendsSelectedModelAndNonStreamingPayload()
    {
        string? capturedBody = null;
        using var client = CreateClient(async request =>
        {
            capturedBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse(
                HttpStatusCode.OK,
                """{"choices":[{"message":{"content":"ok"}}]}""");
        });
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await modelClient.ReplyAsync(
            "gpt-oss:20b",
            [new ChatMessage("User", "user", "hello")],
            CancellationToken.None);

        using var payload = JsonDocument.Parse(capturedBody!);
        Assert.Equal("gpt-oss:20b", payload.RootElement.GetProperty("model").GetString());
        Assert.False(payload.RootElement.GetProperty("stream").GetBoolean());
        Assert.Equal("hello", payload.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> responseFactory) =>
        new(new DelegateHandler(responseFactory));

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responseFactory) =>
        new(new DelegateHandler(request => Task.FromResult(responseFactory(request))));

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class DelegateHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responseFactory(request);
    }
}
