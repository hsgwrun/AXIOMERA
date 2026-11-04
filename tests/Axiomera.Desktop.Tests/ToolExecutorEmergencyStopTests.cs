using Axiomera.Desktop.Security;
using Axiomera.Runtime.Events;
using Axiomera.Runtime.Tools;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class ToolExecutorEmergencyStopTests
{
    [Fact]
    public async Task ExecuteAsync_RejectsNewToolInvocationAfterEmergencyStop()
    {
        using var stop = new EmergencyStopController();
        stop.Stop();
        var tool = new BlockingTool();
        var audit = new CapturingToolAuditWriter();
        var executor = CreateExecutor(tool, stop, audit);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            executor.ExecuteAsync(
                new ToolInvocation("blocking-tool", "scope", new Dictionary<string, string>(), Guid.NewGuid()),
                CancellationToken.None));

        Assert.Equal(0, tool.ExecutionCount);
        Assert.Empty(audit.Records);
    }

    [Fact]
    public async Task ExecuteAsync_CancelsActiveToolAndRecordsCancellation()
    {
        using var stop = new EmergencyStopController();
        var tool = new BlockingTool();
        var audit = new CapturingToolAuditWriter();
        var executor = CreateExecutor(tool, stop, audit);

        var execution = executor.ExecuteAsync(
            new ToolInvocation("blocking-tool", "scope", new Dictionary<string, string>(), Guid.NewGuid()),
            CancellationToken.None);

        await tool.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        stop.Stop();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);

        Assert.Equal(1, tool.ExecutionCount);
        Assert.Contains(audit.Records, record => record.Event == ToolAuditEventKind.OperationStarted);
        Assert.Contains(audit.Records, record => record.Event == ToolAuditEventKind.OperationCancelled);
    }

    [Fact]
    public async Task ExecuteAsync_DeniedInvocationRecordsOnlyMetadata()
    {
        using var stop = new EmergencyStopController();
        var tool = new BlockingTool();
        var audit = new CapturingToolAuditWriter();
        var executor = new ToolExecutor(
            new[] { tool },
            new DenyAllPermissions(),
            new AllowConfirmation(),
            stop,
            audit,
            new InMemoryEventBus());

        var result = await executor.ExecuteAsync(
            new ToolInvocation("blocking-tool", "private-path", new Dictionary<string, string>
            {
                ["prompt"] = "secret prompt",
                ["fileContent"] = "secret content"
            }, Guid.NewGuid()),
            CancellationToken.None);

        Assert.False(result.Success);
        var denied = Assert.Single(audit.Records);
        Assert.Equal(ToolAuditEventKind.OperationDenied, denied.Event);
        Assert.DoesNotContain("secret prompt", System.Text.Json.JsonSerializer.Serialize(denied));
        Assert.DoesNotContain("secret content", System.Text.Json.JsonSerializer.Serialize(denied));
        Assert.DoesNotContain("private-path", System.Text.Json.JsonSerializer.Serialize(denied));
    }

    private static ToolExecutor CreateExecutor(
        BlockingTool tool,
        EmergencyStopController stop,
        CapturingToolAuditWriter audit) =>
        new(
            new[] { tool },
            new GrantAllPermissions(),
            new AllowConfirmation(),
            stop,
            audit,
            new InMemoryEventBus());

    private sealed class BlockingTool : ITool
    {
        private int _executionCount;
        public int ExecutionCount => Volatile.Read(ref _executionCount);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ToolDescriptor Descriptor { get; } =
            new("blocking-tool", "A cancellable test tool", "TestPermission", RequiresConfirmation: false);

        public async Task<ToolExecutionResult> ExecuteAsync(
            ToolInvocation invocation,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _executionCount);
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new ToolExecutionResult(true, "unexpected completion");
        }
    }

    private sealed class GrantAllPermissions : IToolPermissionGate
    {
        public bool IsGranted(string permission, string scope) => true;
    }

    private sealed class DenyAllPermissions : IToolPermissionGate
    {
        public bool IsGranted(string permission, string scope) => false;
    }

    private sealed class AllowConfirmation : IConfirmationGate
    {
        public Task<bool> ConfirmAsync(
            ToolDescriptor tool,
            ToolInvocation invocation,
            CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class CapturingToolAuditWriter : IToolAuditWriter
    {
        public List<ToolAuditRecord> Records { get; } = new();

        public Task WriteAsync(ToolAuditRecord record, CancellationToken cancellationToken)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }
    }
}
