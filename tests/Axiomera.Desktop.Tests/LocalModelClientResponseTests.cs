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
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"data":[{"id":"gpt-oss:20b"},{"id":"gemma4:e4b"},{"object":"model"}]}""")));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        var models = await modelClient.ListModelsAsync(CancellationToken.None);

        Assert.Equal(new[] { "gpt-oss:20b", "gemma4:e4b" }, models);
    }

    [Fact]
    public async Task ListModelsAsync_RejectsMissingDataArray()
    {
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"models":[]}""")));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            modelClient.ListModelsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ListModelsAsync_RejectsMalformedJson()
    {
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"data":[ """)));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAnyAsync<JsonException>(() =>
            modelClient.ListModelsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReplyAsync_ReturnsAssistantContent()
    {
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.OK,
            """{"choices":[{"message":{"role":"assistant","content":"hello from local model"}}]}""")));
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
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, json)));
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
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"choices":[""")));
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

    [Fact]
    public async Task ReplyAsync_ThrowsHttpExceptionForUnknownModelWithoutExposingBody()
    {
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.NotFound,
            """{"error":{"message":"Model private-model not found; token=secret-value"}}""")));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            modelClient.ReplyAsync("private-model", [new ChatMessage("User", "user", "private prompt")], CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, exception.StatusCode);
        Assert.Equal("The selected local model was not found.", exception.Message);
        Assert.DoesNotContain("secret-value", exception.Message);
        Assert.DoesNotContain("private prompt", exception.Message);
    }

    [Fact]
    public async Task ReplyAsync_DetectsModelNotFoundInBadRequestPayload()
    {
        using var client = CreateClient(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.BadRequest,
            """{"error":{"message":"The model does not exist"}}""")));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            modelClient.ReplyAsync("missing", [new ChatMessage("User", "user", "hello")], CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.Equal("The selected local model was not found.", exception.Message);
    }

    [Fact]
    public async Task ReplyAsync_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var client = new HttpClient(new DelegateHandler(_ =>
            Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"choices":[{"message":{"content":"unexpected"}}]}"""))));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            modelClient.ReplyAsync("model", [new ChatMessage("User", "user", "hello")], cancellation.Token));
    }

    [Fact]
    public async Task ReplyAsync_UsesSelectedModelIdOnEachRequest()
    {
        var captured = new List<string>();
        using var client = CreateClient(async request =>
        {
            var body = await request.Content!.ReadAsStringAsync();
            using var payload = JsonDocument.Parse(body);
            captured.Add(payload.RootElement.GetProperty("model").GetString()!);
            return JsonResponse(HttpStatusCode.OK, """{"choices":[{"message":{"content":"ok"}}]}""");
        });
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await modelClient.ReplyAsync("gpt-oss:20b", [new ChatMessage("User", "user", "a")], CancellationToken.None);
        await modelClient.ReplyAsync("custom-gemma-e4b-tag", [new ChatMessage("User", "user", "b")], CancellationToken.None);

        Assert.Equal(new[] { "gpt-oss:20b", "custom-gemma-e4b-tag" }, captured);
    }

    [Fact]
    public async Task ListModelsAsync_ClassifiesConnectionCancellationSeparatelyFromMalformedData()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var client = new HttpClient(new DelegateHandler(_ =>
            Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"data":[]}"""))));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => modelClient.ListModelsAsync(cancellation.Token));
    }

    [Fact]
    public async Task ReplyAsync_PropagatesTimeoutFromHttpHandler()
    {
        using var client = CreateClient(new Func<HttpRequestMessage, Task<HttpResponseMessage>>(_ => Task.FromException<HttpResponseMessage>(new TaskCanceledException("request timed out"))));
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAsync<TaskCanceledException>(() =>
            modelClient.ReplyAsync("model", [new ChatMessage("User", "user", "hello")], CancellationToken.None));
    }

    [Fact]
    public void ConversationWindow_UsesDeferredScrollAfterLayoutAndGuardsShutdown()
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", "Axiomera.Desktop", "ConversationWindow.xaml.cs");
        var source = File.ReadAllText(path);

        Assert.Contains("DispatcherPriority.Loaded", source);
        Assert.Contains("!MessagesScrollViewer.IsLoaded", source);
        Assert.Contains("Dispatcher.HasShutdownStarted", source);
        Assert.Equal(1, source.Split("MessagesScrollViewer.ScrollToEnd();", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void ConversationWindow_HandlesUnexpectedRuntimeExceptionsWithoutEscapingUiHandler()
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", "Axiomera.Desktop", "ConversationWindow.xaml.cs");
        var source = File.ReadAllText(path);
        var sendStart = source.IndexOf("private async Task SendMessageAsync()", StringComparison.Ordinal);
        var sendEnd = source.IndexOf("private async void StopButton_Click", sendStart, StringComparison.Ordinal);
        Assert.True(sendStart >= 0 && sendEnd > sendStart);
        var sendMethod = source[sendStart..sendEnd];

        Assert.Contains("catch (Exception)", sendMethod);
        Assert.Contains("アプリは継続して使用できます", sendMethod);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AXIOMERA.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate AXIOMERA.slnx.");
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> responseFactory) =>
        new(new DelegateHandler(responseFactory));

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
