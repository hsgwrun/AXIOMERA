using Axiomera.Runtime.Events;
using Axiomera.Runtime.Memory;
using Axiomera.Runtime.Tools;
using Chitose.Core;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class ChitoseRuntimeFoundationTests
{
    [Fact]
    public async Task ChitoseAgent_UsesPersonaAndRelevantMemoryThroughProviderContract()
    {
        var provider = new CapturingProvider();
        var memory = new FakeMemoryStore();
        await memory.SaveAsync("preference", "列車旅行が好き", 3, CancellationToken.None);
        var agent = new ChitoseAgent(provider, memory, new PersonaProfile("千歳冬音", "あなたは千歳冬音です。"));

        var response = await agent.ReplyAsync(
            new[] { new ConversationMessage("user", "旅行の計画を覚えてる？") },
            CancellationToken.None);

        Assert.Equal("テスト応答", response);
        Assert.Equal("system", provider.LastConversation![0].Role);
        Assert.Contains("千歳冬音", provider.LastConversation[0].Content);
        Assert.Contains("旅行", provider.LastConversation[0].Content);
    }

    [Fact]
    public async Task MemoryCandidate_IsNotPersistedUntilApproved()
    {
        var store = new FakeMemoryStore();
        var approvals = new MemoryApprovalService(store);
        var candidate = approvals.Propose("preference", "列車旅行が好き", 3);

        Assert.Empty(await store.GetAllAsync(CancellationToken.None));
        Assert.Contains(approvals.Pending, item => item.Id == candidate.Id);

        var saved = await approvals.ApproveAsync(candidate.Id, CancellationToken.None);

        Assert.NotNull(saved);
        Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Empty(approvals.Pending);
    }

    [Fact]
    public async Task JsonlMemoryStore_SavesSearchesAndUpdatesEntries()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AxiomeraTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "memories.jsonl");
        try
        {
            var store = new JsonlMemoryStore(path);
            var saved = await store.SaveAsync("preference", "列車旅行が好き", 3, CancellationToken.None);

            var found = await store.SearchAsync("列車旅行", 5, CancellationToken.None);
            Assert.Single(found);
            Assert.Equal(saved.Id, found[0].Id);

            var updated = await store.UpdateAsync(
                saved.Id,
                "preference",
                "列車で旅行するのが好き",
                4,
                CancellationToken.None);

            Assert.NotNull(updated);
            Assert.Equal(4, updated.Importance);
            Assert.Single(await store.GetAllAsync(CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ToolExecutor_DeniesUnpermittedToolWithoutExecutingIt()
    {
        var tool = new CountingTool(requiresConfirmation: false);
        var audit = new CapturingAuditWriter();
        var executor = new ToolExecutor(
            new[] { tool },
            new FixedPermissionGate(false),
            new AllowConfirmationGate(),
            new FixedEmergencyStop(),
            audit,
            new InMemoryEventBus());

        var result = await executor.ExecuteAsync(
            new ToolInvocation("test-tool", "scope-a", new Dictionary<string, string>(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(0, tool.ExecutionCount);
        Assert.Contains(audit.Records, record => record.Event == ToolAuditEventKind.OperationDenied);
    }

    [Fact]
    public async Task ToolExecutor_RequiresExplicitConfirmationWhenDeclared()
    {
        var tool = new CountingTool(requiresConfirmation: true);
        var executor = new ToolExecutor(
            new[] { tool },
            new FixedPermissionGate(true),
            new DenyConfirmationGate(),
            new FixedEmergencyStop(),
            new CapturingAuditWriter(),
            new InMemoryEventBus());

        var result = await executor.ExecuteAsync(
            new ToolInvocation("test-tool", "scope-a", new Dictionary<string, string>(), Guid.NewGuid()),
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(0, tool.ExecutionCount);
    }

    [Fact]
    public async Task EventBus_NotifiesSubscribersAndSupportsUnsubscribe()
    {
        var bus = new InMemoryEventBus();
        var received = 0;
        using var subscription = bus.Subscribe((_, _) =>
        {
            received++;
            return ValueTask.CompletedTask;
        });

        await bus.PublishAsync(
            new RuntimeEvent("test", DateTimeOffset.UtcNow, Guid.NewGuid(), new Dictionary<string, string>()),
            CancellationToken.None);

        Assert.Equal(1, received);
        subscription.Dispose();

        await bus.PublishAsync(
            new RuntimeEvent("test", DateTimeOffset.UtcNow, Guid.NewGuid(), new Dictionary<string, string>()),
            CancellationToken.None);

        Assert.Equal(1, received);
    }

    private sealed class CapturingProvider : ILLMProvider
    {
        public string ProviderName => "test";
        public IReadOnlyList<ConversationMessage>? LastConversation { get; private set; }

        public Task<string> GenerateAsync(
            IReadOnlyList<ConversationMessage> conversation,
            CancellationToken cancellationToken)
        {
            LastConversation = conversation;
            return Task.FromResult("テスト応答");
        }
    }

    private sealed class FakeMemoryStore : IMemoryStore
    {
        private readonly List<MemoryEntry> _entries = new();

        public Task<IReadOnlyList<MemoryEntry>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MemoryEntry>>(_entries.ToArray());

        public Task<IReadOnlyList<MemoryEntry>> SearchAsync(
            string query,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MemoryEntry>>(
                _entries.Where(entry => entry.Content.Contains("旅行", StringComparison.Ordinal)).Take(limit).ToArray());

        public Task<MemoryEntry> SaveAsync(
            string category,
            string content,
            int importance,
            CancellationToken cancellationToken)
        {
            var now = DateTimeOffset.UtcNow;
            var entry = new MemoryEntry(Guid.NewGuid(), category, content, importance, now, now);
            _entries.Add(entry);
            return Task.FromResult(entry);
        }

        public Task<MemoryEntry?> UpdateAsync(
            Guid id,
            string category,
            string content,
            int importance,
            CancellationToken cancellationToken)
        {
            var index = _entries.FindIndex(entry => entry.Id == id);
            if (index < 0)
            {
                return Task.FromResult<MemoryEntry?>(null);
            }

            var updated = _entries[index] with
            {
                Category = category,
                Content = content,
                Importance = importance,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _entries[index] = updated;
            return Task.FromResult<MemoryEntry?>(updated);
        }
    }

    private sealed class CountingTool(bool requiresConfirmation) : ITool
    {
        public int ExecutionCount { get; private set; }
        public ToolDescriptor Descriptor { get; } =
            new("test-tool", "Test tool", "TestPermission", requiresConfirmation);

        public Task<ToolExecutionResult> ExecuteAsync(
            ToolInvocation invocation,
            CancellationToken cancellationToken)
        {
            ExecutionCount++;
            return Task.FromResult(new ToolExecutionResult(true, "executed"));
        }
    }

    private sealed class FixedPermissionGate(bool granted) : IToolPermissionGate
    {
        public bool IsGranted(string permission, string scope) => granted;
    }

    private sealed class FixedEmergencyStop : IEmergencyStopSignal
    {
        public bool IsStopped => false;
        public CancellationToken Token => CancellationToken.None;
    }

    private sealed class AllowConfirmationGate : IConfirmationGate
    {
        public Task<bool> ConfirmAsync(
            ToolDescriptor tool,
            ToolInvocation invocation,
            CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class CapturingAuditWriter : IToolAuditWriter
    {
        public List<ToolAuditRecord> Records { get; } = new();

        public Task WriteAsync(ToolAuditRecord record, CancellationToken cancellationToken)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }
    }
}
