using System.Text.Json;
using Chitose.Core.Emotion;

namespace Axiomera.Runtime.Emotion;

/// <summary>
/// Persists only long-term mood. Session emotion and conversation text are never written here.
/// </summary>
public sealed class JsonEmotionStateStore(string filePath) : IEmotionStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<PersistentMood?> LoadMoodAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(filePath))
                return null;

            await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return await JsonSerializer.DeserializeAsync<PersistentMood>(stream, JsonOptions, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveMoodAsync(PersistentMood mood, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mood);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var temporaryPath = filePath + ".tmp";
            await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, mood with { Baseline = mood.Baseline.Normalize() }, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, filePath, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ResetMoodAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
        finally
        {
            _gate.Release();
        }
    }
}
