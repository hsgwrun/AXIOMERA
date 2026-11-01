using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Axiomera.Runtime.Tools;

namespace Axiomera.Desktop.Security;

public enum AuditEventKind
{
    PermissionGranted,
    PermissionRevoked,
    OperationStarted,
    OperationCompleted,
    OperationCancelled,
    OperationFailed,
    OperationDenied,
    EmergencyStopActivated
}

/// <summary>
/// Deliberately excludes prompts, file contents, and full filesystem paths.
/// </summary>
public sealed record AuditRecord(
    DateTimeOffset Timestamp,
    AuditEventKind Event,
    PermissionKind? Permission,
    string Result,
    Guid CorrelationId);

public interface IAuditSink
{
    Task WriteAsync(AuditRecord record, CancellationToken cancellationToken);
}

/// <summary>
/// Appends metadata-only JSON Lines records to the application's local data directory.
/// </summary>
public sealed class JsonLinesAuditSink(string filePath) : IAuditSink, IToolAuditWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _writeLock = new(1, 1);

    async Task IToolAuditWriter.WriteAsync(ToolAuditRecord record, CancellationToken cancellationToken)
    {
        var eventKind = record.Event switch
        {
            ToolAuditEventKind.OperationStarted => AuditEventKind.OperationStarted,
            ToolAuditEventKind.OperationCompleted => AuditEventKind.OperationCompleted,
            ToolAuditEventKind.OperationCancelled => AuditEventKind.OperationCancelled,
            ToolAuditEventKind.OperationDenied => AuditEventKind.OperationDenied,
            _ => AuditEventKind.OperationFailed
        };

        await WriteAsync(
            new AuditRecord(record.Timestamp, eventKind, null, record.Outcome, record.CorrelationId),
            cancellationToken);
    }

    public async Task WriteAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var line = JsonSerializer.Serialize(record, JsonOptions) + Environment.NewLine;

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(filePath, line, cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
