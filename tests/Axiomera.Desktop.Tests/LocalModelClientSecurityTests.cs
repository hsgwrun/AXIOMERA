using System.Net;
using System.Net.Http;
using Axiomera.Desktop;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class LocalModelClientSecurityTests
{
    [Fact]
    public void HttpMessageHandler_DisablesAutomaticRedirects()
    {
        using var handler = LocalModelClient.CreateHttpMessageHandler();

        var httpHandler = Assert.IsType<HttpClientHandler>(handler);
        Assert.False(httpHandler.AllowAutoRedirect);
    }

    [Fact]
    public async Task ReplyAsync_RejectsRedirectResponse()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.TemporaryRedirect)
            {
                Headers = { Location = new Uri("https://example.invalid/collect") }
            });
        using var client = new HttpClient(handler);
        var modelClient = new LocalModelClient(client, new Uri("http://127.0.0.1:1234/v1/"));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            modelClient.ReplyAsync(
                "test-model",
                [new ChatMessage("User", "user", "private prompt")],
                CancellationToken.None));

        Assert.Equal(1, handler.RequestCount);
    }

    [Theory]
    [InlineData("http://127.0.0.1:1234/v1", "http://127.0.0.1:1234/v1/")]
    [InlineData("https://localhost:5001/api/", "https://localhost:5001/api/")]
    [InlineData("http://[::1]:8080/v1", "http://[::1]:8080/v1/")]
    public void Parse_AcceptsLoopbackHttpEndpoints(string input, string expected)
    {
        Assert.Equal(new Uri(expected), LocalEndpointParser.Parse(input));
    }

    [Theory]
    [InlineData("http://example.com/v1")]
    [InlineData("https://192.0.2.10/v1")]
    [InlineData("ftp://127.0.0.1/v1")]
    [InlineData("http://127.0.0.1/v1?token=secret")]
    [InlineData("http://127.0.0.1/v1#fragment")]
    [InlineData("")]
    public void Parse_RejectsUnsafeOrInvalidEndpoints(string input)
    {
        Assert.Throws<UriFormatException>(() => LocalEndpointParser.Parse(input));
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(responseFactory(request));
        }
    }
}
