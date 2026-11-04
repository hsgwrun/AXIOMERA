using Axiomera.Desktop.Security;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class SelectedFolderReaderTests
{
    [Fact]
    public void ListFiles_OnlyReturnsSupportedTopLevelTextFiles()
    {
        var root = CreateTestFolder();
        File.WriteAllText(Path.Combine(root, "notes.md"), "hello");
        File.WriteAllText(Path.Combine(root, "data.json"), "{}");
        File.WriteAllText(Path.Combine(root, "image.bin"), "not a text file");
        Directory.CreateDirectory(Path.Combine(root, "nested"));
        File.WriteAllText(Path.Combine(root, "nested", "hidden.txt"), "not listed");

        var reader = SelectedFolderReader.Grant(new PermissionService(), root);

        var files = reader.ListFiles();

        Assert.Equal(new[] { "data.json", "notes.md" }, files.Select(file => file.Name));
    }

    [Fact]
    public async Task ReadTextFileAsync_ReadsAllowedTextAndRejectsInvalidNames()
    {
        var root = CreateTestFolder();
        File.WriteAllText(Path.Combine(root, "readme.txt"), "AXIOMERA local file");
        File.WriteAllText(Path.Combine(root, "payload.bin"), "not allowed");

        var reader = SelectedFolderReader.Grant(new PermissionService(), root);

        var text = await reader.ReadTextFileAsync("readme.txt", CancellationToken.None);

        Assert.Equal("AXIOMERA local file", text);
        var traversalName = string.Concat("..", Path.DirectorySeparatorChar, "outside.txt");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reader.ReadTextFileAsync(traversalName, CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reader.ReadTextFileAsync("payload.bin", CancellationToken.None));
    }

    [Fact]
    public async Task Revoke_PreventsSubsequentListingAndReading()
    {
        var root = CreateTestFolder();
        File.WriteAllText(Path.Combine(root, "notes.txt"), "private");

        var reader = SelectedFolderReader.Grant(new PermissionService(), root);

        Assert.True(reader.Revoke());
        Assert.Throws<UnauthorizedAccessException>(() => reader.ListFiles());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            reader.ReadTextFileAsync("notes.txt", CancellationToken.None));
    }

    [Fact]
    public void ListFiles_ExcludesOversizedFiles()
    {
        var root = CreateTestFolder();
        File.WriteAllText(
            Path.Combine(root, "large.txt"),
            new string('x', (int)SelectedFolderReader.MaximumFileSizeBytes + 1));

        var reader = SelectedFolderReader.Grant(new PermissionService(), root);

        Assert.Empty(reader.ListFiles());
    }

    private static string CreateTestFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "AxiomeraFolderTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
