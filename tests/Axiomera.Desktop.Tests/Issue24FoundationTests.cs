using System.Net;
using System.Text.Json;
using Axiomera.Desktop;
using Axiomera.Desktop.Presentation;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class Issue24FoundationTests
{
    [Fact]
    public void SettingsNormalize_RemovesBlankAndDuplicateFavorites()
    {
        var settings = new AppSettings
        {
            Endpoint = "  http://127.0.0.1:1234/v1  ", Model = "  gpt-oss:20b ",
            FavoriteModels = ["gpt-oss:20b", " ", "gpt-oss:20b", "gemma-user-tag"]
        }.Normalize();
        Assert.Equal("http://127.0.0.1:1234/v1", settings.Endpoint);
        Assert.Equal("gpt-oss:20b", settings.Model);
        Assert.Equal(new[] { "gpt-oss:20b", "gemma-user-tag" }, settings.FavoriteModels);
    }

    [Fact]
    public async Task AtomicSettingsStore_RestoresSettingsAcrossReplacement()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AXIOMERA-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new AtomicSettingsStore(path);
            var first = new AppSettings { Endpoint = "http://127.0.0.1:1234/v1", Model = "gpt-oss:20b" };
            await store.SaveAsync(first);
            var second = new AppSettings { Endpoint = "http://127.0.0.1:1234/v1", Model = "custom-model",
                FavoriteModels = ["custom-model", "gemma-user-tag"] };
            await store.SaveAsync(second);
            var restored = await store.LoadAsync();
            Assert.Equal(second.Endpoint, restored.Endpoint);
            Assert.Equal(second.Model, restored.Model);
            Assert.Equal(second.FavoriteModels, restored.FavoriteModels);
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public async Task AtomicSettingsStore_DoesNotReplaceExistingFileWhenCancelled()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AXIOMERA-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new AtomicSettingsStore(path);
            await store.SaveAsync(new AppSettings { Model = "original" });
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                store.SaveAsync(new AppSettings { Model = "replacement" }, cancellation.Token));
            Assert.Equal("original", (await store.LoadAsync()).Model);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void Diagnostics_ClassifiesCommonFailures()
    {
        Assert.Equal(ModelDiagnosticKind.InvalidEndpoint, ModelDiagnostics.Classify(new UriFormatException()).Kind);
        Assert.Equal(ModelDiagnosticKind.MalformedResponse, ModelDiagnostics.Classify(new JsonException()).Kind);
        Assert.Equal(ModelDiagnosticKind.EmptyModelList, ModelDiagnostics.Classify(new InvalidOperationException(), modelListWasEmpty: true).Kind);
        Assert.Equal(ModelDiagnosticKind.ModelNotFound, ModelDiagnostics.Classify(new InvalidOperationException(), modelWasNotFound: true).Kind);
        Assert.Equal(ModelDiagnosticKind.Timeout, ModelDiagnostics.Classify(new TimeoutException()).Kind);
        Assert.Equal(ModelDiagnosticKind.Timeout, ModelDiagnostics.Classify(new TaskCanceledException()).Kind);
        Assert.Equal(ModelDiagnosticKind.Cancelled, ModelDiagnostics.Classify(new OperationCanceledException()).Kind);
        Assert.Equal(ModelDiagnosticKind.HttpError, ModelDiagnostics.Classify(
            new HttpRequestException("failure", null, HttpStatusCode.BadGateway)).Kind);
    }

    [Fact]
    public void DiagnosticsReport_RedactsEndpointCredentialsAndOmitsChatContent()
    {
        var report = ModelDiagnostics.CreateSafeReport(new Uri("http://user:secret@127.0.0.1:1234/v1"),
            "custom-model", new ModelDiagnostic(ModelDiagnosticKind.Timeout, "timed out"));
        Assert.DoesNotContain("user", report);
        Assert.DoesNotContain("secret", report);
        Assert.DoesNotContain("private prompt", report);
        Assert.Contains("127.0.0.1", report);
        Assert.Contains("custom-model", report);
    }

    [Theory]
    [InlineData(CharacterPresentationState.Idle)]
    [InlineData(CharacterPresentationState.Thinking)]
    [InlineData(CharacterPresentationState.Speaking)]
    [InlineData(CharacterPresentationState.Listening)]
    [InlineData(CharacterPresentationState.Error)]
    [InlineData(CharacterPresentationState.Notification)]
    [InlineData(CharacterPresentationState.Paused)]
    public void PlaceholderRenderer_PreservesEveryHostLifecycleState(CharacterPresentationState state)
    {
        using var renderer = new PlaceholderCharacterRenderer();

        renderer.Update(new CharacterPresentation(state, new CharacterExpression(), "state test"));

        Assert.Equal(state, renderer.Current.State);
        Assert.Equal("state test", renderer.Current.Subtitle);
    }

    [Fact]
    public void PlaceholderRenderer_ClearsBlankSubtitle()
    {
        using var renderer = new PlaceholderCharacterRenderer();

        renderer.Update(new CharacterPresentation(CharacterPresentationState.Idle, new CharacterExpression(), "  "));

        Assert.Null(renderer.Current.Subtitle);
    }

    [Fact]
    public void PlaceholderRenderer_NormalizesExpressionAndState()
    {
        using var renderer = new PlaceholderCharacterRenderer();
        renderer.Update(new CharacterPresentation(CharacterPresentationState.Thinking,
            new CharacterExpression(Joy: 1.5, Anger: -1, Surprise: double.NaN), "考え中"));
        Assert.Equal(CharacterPresentationState.Thinking, renderer.Current.State);
        Assert.Equal(1d, renderer.Current.Expression.Joy);
        Assert.Equal(0d, renderer.Current.Expression.Anger);
        Assert.Equal(0d, renderer.Current.Expression.Surprise);
        Assert.Equal("考え中", renderer.Current.Subtitle);
    }
}
