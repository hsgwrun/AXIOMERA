using System.Text.Json;
using Axiomera.Desktop.Security;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class PermissionAndSafetyContractTests
{
    [Fact]
    public void PermissionService_IsDefaultDeny_AndRequiresExactScope()
    {
        var permissions = new PermissionService();

        Assert.False(permissions.IsGranted(PermissionKind.SelectedFolderRead, "C:/AXIOMERA"));

        var grant = permissions.Grant(PermissionKind.SelectedFolderRead, "C:/AXIOMERA");

        Assert.True(permissions.IsGranted(PermissionKind.SelectedFolderRead, "C:/AXIOMERA"));
        Assert.False(permissions.IsGranted(PermissionKind.SelectedFolderRead, "C:/AXIOMERA-OTHER"));
        Assert.False(permissions.IsGranted(PermissionKind.ScreenCapture, "C:/AXIOMERA"));
        Assert.True(permissions.Revoke(grant.Id));
        Assert.False(permissions.IsGranted(PermissionKind.SelectedFolderRead, "C:/AXIOMERA"));
        Assert.False(permissions.Revoke(grant.Id));
    }

    [Fact]
    public void PermissionService_RevokeAll_RemovesEveryGrant()
    {
        var permissions = new PermissionService();
        permissions.Grant(PermissionKind.SelectedFolderRead, "C:/Documents");
        permissions.Grant(PermissionKind.ScreenCapture, "current-session");

        permissions.RevokeAll();

        Assert.False(permissions.IsGranted(PermissionKind.SelectedFolderRead, "C:/Documents"));
        Assert.False(permissions.IsGranted(PermissionKind.ScreenCapture, "current-session"));
    }

    [Fact]
    public void EmergencyStop_CancelsCurrentWork_AndRequiresExplicitReset()
    {
        using var emergencyStop = new EmergencyStopController();
        var activeToken = emergencyStop.Token;

        emergencyStop.Stop();

        Assert.True(emergencyStop.IsStopped);
        Assert.True(activeToken.IsCancellationRequested);

        emergencyStop.Reset();

        Assert.False(emergencyStop.IsStopped);
        Assert.False(emergencyStop.Token.IsCancellationRequested);
        Assert.True(activeToken.IsCancellationRequested);
    }

    [Fact]
    public async Task AuditSink_WritesMetadataOnlyJsonLines()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AxiomeraTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "audit.jsonl");
        var record = new AuditRecord(
            DateTimeOffset.UtcNow,
            AuditEventKind.OperationStarted,
            PermissionKind.SelectedFolderRead,
            "authorized",
            Guid.NewGuid());

        var sink = new JsonLinesAuditSink(path);
        await sink.WriteAsync(record, CancellationToken.None);

        var line = await File.ReadAllTextAsync(path);
        using var document = JsonDocument.Parse(line);
        Assert.Equal("OperationStarted", document.RootElement.GetProperty("Event").GetString());
        Assert.Equal("SelectedFolderRead", document.RootElement.GetProperty("Permission").GetString());
        Assert.DoesNotContain("prompt", line, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fileContent", line, StringComparison.OrdinalIgnoreCase);
    }
}
