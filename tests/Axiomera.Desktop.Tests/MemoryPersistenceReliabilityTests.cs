using System.Text.Json;
using Axiomera.Runtime.Memory;
using Chitose.Core;
using Xunit;

namespace Axiomera.Desktop.Tests;

public sealed class MemoryPersistenceReliabilityTests
{
    [Fact]
    public async Task JsonlMemoryStore_DoesNotReplaceExistingFileWhenWriteIsCancelledBeforeCommit()
    {
        var directory = Path.Combine(Path.GetTempPath(), "AxiomeraMemoryReliability", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "memories.jsonl");
        Directory.CreateDirectory(directory);
        var original = JsonSerializer.Serialize(new MemoryEntry(
            Guid.NewGuid(), "preference", "existing-memory", 3, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        await File.WriteAllTextAsync(path, original);

        try
        {
            var store = new JsonlMemoryStore(path);
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                store.SaveAsync("preference", "new-memory", 4, cancelled.Token));

            Assert.Equal(original, await File.ReadAllTextAsync(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task MemoryApprovalService_KeepsCandidatePendingWhenPersistenceFails()
    {
        var store = new FailingMemoryStore();
        var approvals = new MemoryApprovalService(store);
        var candidate = approvals.Propose("preference", "keep this candidate", 3);

        await Assert.ThrowsAsync<IOException>(() =>
            approvals.ApproveAsync(candidate.Id, CancellationToken.None));

        Assert.Contains(approvals.Pending, item => item.Id == candidate.Id);
    }

    private sealed class FailingMemoryStore : IMemoryStore
    {
        public Task<IReadOnlyList<MemoryEntry>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MemoryEntry>>(Array.Empty<MemoryEntry>());

        public Task<IReadOnlyList<MemoryEntry>> SearchAsync(string query, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MemoryEntry>>(Array.Empty<MemoryEntry>());

        public Task<MemoryEntry> SaveAsync(string category, string content, int importance, CancellationToken cancellationToken) =>
            Task.FromException<MemoryEntry>(new IOException("simulated persistence failure"));

        public Task<MemoryEntry?> UpdateAsync(Guid id, string category, string content, int importance, CancellationToken cancellationToken) =>
            Task.FromResult<MemoryEntry?>(null);
    }
}
