using System.Text.Json;
using Chitose.Core;

namespace Axiomera.Runtime.Memory;

/// <summary>
/// Local JSONL persistence for Chitose memories. The caller controls the storage path.
/// Writes are staged in the same directory and committed with a replace/move so an
/// interrupted write does not truncate the last known-good memory file.
/// </summary>
public sealed class JsonlMemoryStore(string filePath) : IMemoryStore
{
    private const int MaximumContentLength = 2000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<MemoryEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await ReadAllCoreAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<MemoryEntry>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(limit));
        }

        var entries = await GetAllAsync(cancellationToken);
        var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return entries
            .Select(entry => new
            {
                Entry = entry,
                Score = terms.Length == 0
                    ? 0
                    : terms.Count(term => entry.Content.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                          entry.Category.Contains(term, StringComparison.OrdinalIgnoreCase))
            })
            .Where(item => terms.Length == 0 || item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.Entry.Importance)
            .ThenByDescending(item => item.Entry.UpdatedAt)
            .Take(limit)
            .Select(item => item.Entry)
            .ToArray();
    }

    public async Task<MemoryEntry> SaveAsync(
        string category,
        string content,
        int importance,
        CancellationToken cancellationToken)
    {
        Validate(category, content, importance);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await ReadAllCoreAsync(cancellationToken);
            var existing = entries.FirstOrDefault(entry =>
                string.Equals(entry.Content, content.Trim(), StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                return existing;
            }

            var now = DateTimeOffset.UtcNow;
            var entry = new MemoryEntry(Guid.NewGuid(), category.Trim(), content.Trim(), importance, now, now);
            entries.Add(entry);
            await WriteAllCoreAsync(entries, cancellationToken);
            return entry;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<MemoryEntry?> UpdateAsync(
        Guid id,
        string category,
        string content,
        int importance,
        CancellationToken cancellationToken)
    {
        Validate(category, content, importance);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var entries = await ReadAllCoreAsync(cancellationToken);
            var index = entries.FindIndex(entry => entry.Id == id);
            if (index < 0)
            {
                return null;
            }

            var updated = entries[index] with
            {
                Category = category.Trim(),
                Content = content.Trim(),
                Importance = importance,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            entries[index] = updated;
            await WriteAllCoreAsync(entries, cancellationToken);
            return updated;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<MemoryEntry>> ReadAllCoreAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return new List<MemoryEntry>();
        }

        var lines = await File.ReadAllLinesAsync(filePath, cancellationToken);
        var entries = new List<MemoryEntry>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var entry = JsonSerializer.Deserialize<MemoryEntry>(line, JsonOptions);
            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    private async Task WriteAllCoreAsync(
        IReadOnlyList<MemoryEntry> entries,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            directory = Directory.GetCurrentDirectory();
        }

        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.Asynchronous | FileOptions.WriteThrough))
            await using (var writer = new StreamWriter(stream))
            {
                foreach (var entry in entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await writer.WriteLineAsync(JsonSerializer.Serialize(entry, JsonOptions).AsMemory(), cancellationToken);
                }

                await writer.FlushAsync(cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(filePath))
            {
                File.Replace(temporaryPath, filePath, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temporaryPath, filePath);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (IOException)
            {
                // A stale temporary file is safer than risking the committed memory file.
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup; the original memory file remains untouched.
            }
        }
    }

    private static void Validate(string category, string content, int importance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        if (content.Trim().Length > MaximumContentLength)
        {
            throw new ArgumentOutOfRangeException(nameof(content), "Memory content must be 2000 characters or fewer.");
        }

        if (importance is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(importance), "Importance must be between 1 and 5.");
        }
    }
}
