using System.IO;
using Axiomera.Desktop.Security;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class AuditSinkFailureTests
{
    [Fact]
    public async Task WriteAsync_PropagatesStorageFailureInsteadOfReportingSuccess()
    {
        var path = Path.Combine(Path.GetTempPath(), "AxiomeraAuditFailure", Guid.NewGuid().ToString("N"), "audit.jsonl");
        var directoryPath = Path.GetDirectoryName(path)!;

        // Creating a file where the parent directory should be makes Directory.CreateDirectory fail.
        Directory.CreateDirectory(Path.GetDirectoryName(directoryPath)!);
        await File.WriteAllTextAsync(directoryPath, "not-a-directory");

        var sink = new JsonLinesAuditSink(path);
        var record = new AuditRecord(
            DateTimeOffset.UtcNow,
            AuditEventKind.OperationStarted,
            null,
            "started",
            Guid.NewGuid());

        await Assert.ThrowsAnyAsync<IOException>(() =>
            sink.WriteAsync(record, CancellationToken.None));

        File.Delete(directoryPath);
        var parent = Path.GetDirectoryName(directoryPath)!;
        if (Directory.Exists(parent))
            Directory.Delete(parent, recursive: true);
    }

    [Fact]
    public async Task WriteAsync_AppendsIndependentJsonLinesRecords()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AxiomeraAudit", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "audit.jsonl");
        var sink = new JsonLinesAuditSink(path);
        var first = new AuditRecord(DateTimeOffset.UtcNow, AuditEventKind.OperationStarted, null, "started", Guid.NewGuid());
        var second = new AuditRecord(DateTimeOffset.UtcNow, AuditEventKind.OperationCompleted, null, "completed", Guid.NewGuid());

        await sink.WriteAsync(first, CancellationToken.None);
        await sink.WriteAsync(second, CancellationToken.None);

        var lines = await File.ReadAllLinesAsync(path);
        Assert.Equal(2, lines.Length);
        Assert.All(lines, line => System.Text.Json.JsonDocument.Parse(line).Dispose());

        Directory.Delete(directory, recursive: true);
    }
}
