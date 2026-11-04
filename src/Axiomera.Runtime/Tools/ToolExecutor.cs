using Axiomera.Runtime.Events;

namespace Axiomera.Runtime.Tools;

/// <summary>
/// The only supported entry point for invoking registered tools.
/// Permission is checked for every invocation; confirmation defaults to deny.
/// </summary>
public sealed class ToolExecutor
{
    private readonly IReadOnlyDictionary<string, ITool> _tools;
    private readonly IToolPermissionGate _permissions;
    private readonly IConfirmationGate _confirmation;
    private readonly IEmergencyStopSignal _emergencyStop;
    private readonly IToolAuditWriter _audit;
    private readonly IEventBus _events;

    public ToolExecutor(
        IEnumerable<ITool> tools,
        IToolPermissionGate permissions,
        IConfirmationGate confirmation,
        IEmergencyStopSignal emergencyStop,
        IToolAuditWriter audit,
        IEventBus events)
    {
        ArgumentNullException.ThrowIfNull(tools);
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        _confirmation = confirmation ?? throw new ArgumentNullException(nameof(confirmation));
        _emergencyStop = emergencyStop ?? throw new ArgumentNullException(nameof(emergencyStop));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _events = events ?? throw new ArgumentNullException(nameof(events));

        var registry = new Dictionary<string, ITool>(StringComparer.OrdinalIgnoreCase);
        foreach (var tool in tools)
        {
            ArgumentNullException.ThrowIfNull(tool);
            if (string.IsNullOrWhiteSpace(tool.Descriptor.Name) ||
                string.IsNullOrWhiteSpace(tool.Descriptor.RequiredPermission))
            {
                throw new ArgumentException("Every tool must declare a name and required permission.", nameof(tools));
            }

            if (!registry.TryAdd(tool.Descriptor.Name, tool))
            {
                throw new ArgumentException($"Duplicate tool name: {tool.Descriptor.Name}", nameof(tools));
            }
        }

        _tools = registry;
    }

    public IReadOnlyCollection<ToolDescriptor> RegisteredTools =>
        _tools.Values.Select(tool => tool.Descriptor).ToArray();

    public async Task<ToolExecutionResult> ExecuteAsync(
        ToolInvocation invocation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(invocation);

        if (!_tools.TryGetValue(invocation.ToolName, out var tool))
        {
            return new ToolExecutionResult(false, "Tool is not registered.");
        }

        if (_emergencyStop.IsStopped)
        {
            throw new OperationCanceledException("AXIOMERA emergency stop is active.", _emergencyStop.Token);
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _emergencyStop.Token);
        var token = linked.Token;
        token.ThrowIfCancellationRequested();

        if (!_permissions.IsGranted(tool.Descriptor.RequiredPermission, invocation.Scope))
        {
            await RecordAsync(ToolAuditEventKind.OperationDenied, tool, invocation, "permission-denied");
            await PublishAsync("ToolOperationDenied", invocation, "permission-denied", CancellationToken.None);
            return new ToolExecutionResult(false, "Required permission has not been granted.");
        }

        if (tool.Descriptor.RequiresConfirmation &&
            !await _confirmation.ConfirmAsync(tool.Descriptor, invocation, token))
        {
            await RecordAsync(ToolAuditEventKind.OperationDenied, tool, invocation, "confirmation-denied");
            await PublishAsync("ToolOperationDenied", invocation, "confirmation-denied", CancellationToken.None);
            return new ToolExecutionResult(false, "User confirmation was not granted.");
        }

        await RecordAsync(ToolAuditEventKind.OperationStarted, tool, invocation, "started");
        await PublishAsync("ToolOperationStarted", invocation, "started", token);

        try
        {
            var result = await tool.ExecuteAsync(invocation, token);
            await RecordAsync(
                result.Success ? ToolAuditEventKind.OperationCompleted : ToolAuditEventKind.OperationFailed,
                tool,
                invocation,
                result.Success ? "completed" : "tool-reported-failure");
            await PublishAsync("ToolOperationCompleted", invocation, result.Success ? "completed" : "failed", CancellationToken.None);
            return result;
        }
        catch (OperationCanceledException)
        {
            await RecordAsync(ToolAuditEventKind.OperationCancelled, tool, invocation, "cancelled");
            await PublishAsync("ToolOperationCancelled", invocation, "cancelled", CancellationToken.None);
            throw;
        }
        catch
        {
            await RecordAsync(ToolAuditEventKind.OperationFailed, tool, invocation, "failed");
            await PublishAsync("ToolOperationFailed", invocation, "failed", CancellationToken.None);
            throw;
        }
    }

    private Task RecordAsync(
        ToolAuditEventKind eventKind,
        ITool tool,
        ToolInvocation invocation,
        string outcome) =>
        _audit.WriteAsync(
            new ToolAuditRecord(DateTimeOffset.UtcNow, eventKind, tool.Descriptor.Name, outcome, invocation.CorrelationId),
            CancellationToken.None);

    private Task PublishAsync(
        string eventName,
        ToolInvocation invocation,
        string outcome,
        CancellationToken cancellationToken) =>
        _events.PublishAsync(
            new RuntimeEvent(
                eventName,
                DateTimeOffset.UtcNow,
                invocation.CorrelationId,
                new Dictionary<string, string>
                {
                    ["tool"] = invocation.ToolName,
                    ["outcome"] = outcome
                }),
            cancellationToken);
}
