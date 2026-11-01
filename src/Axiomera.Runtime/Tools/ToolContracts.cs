namespace Axiomera.Runtime.Tools;

public sealed record ToolDescriptor(
    string Name,
    string Description,
    string RequiredPermission,
    bool RequiresConfirmation);

public sealed record ToolInvocation(
    string ToolName,
    string Scope,
    IReadOnlyDictionary<string, string> Arguments,
    Guid CorrelationId);

public sealed record ToolExecutionResult(bool Success, string Message, string? Data = null);

public sealed record ToolAuditRecord(
    DateTimeOffset Timestamp,
    ToolAuditEventKind Event,
    string ToolName,
    string Outcome,
    Guid CorrelationId);

public enum ToolAuditEventKind
{
    OperationStarted,
    OperationCompleted,
    OperationCancelled,
    OperationFailed,
    OperationDenied
}

public interface ITool
{
    ToolDescriptor Descriptor { get; }

    Task<ToolExecutionResult> ExecuteAsync(
        ToolInvocation invocation,
        CancellationToken cancellationToken);
}

public interface IToolPermissionGate
{
    bool IsGranted(string permission, string scope);
}

public interface IConfirmationGate
{
    Task<bool> ConfirmAsync(ToolDescriptor tool, ToolInvocation invocation, CancellationToken cancellationToken);
}

public interface IEmergencyStopSignal
{
    bool IsStopped { get; }

    CancellationToken Token { get; }
}

public interface IToolAuditWriter
{
    Task WriteAsync(ToolAuditRecord record, CancellationToken cancellationToken);
}

public sealed class DenyConfirmationGate : IConfirmationGate
{
    public Task<bool> ConfirmAsync(
        ToolDescriptor tool,
        ToolInvocation invocation,
        CancellationToken cancellationToken) =>
        Task.FromResult(false);
}
