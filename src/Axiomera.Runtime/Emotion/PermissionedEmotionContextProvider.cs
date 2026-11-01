using Chitose.Core.Emotion;

namespace Axiomera.Runtime.Emotion;

/// <summary>Explicit per-source permission gate for optional environmental inputs.</summary>
public interface IEnvironmentPermissionGate
{
    bool IsEnabled(string sourceId);
}

/// <summary>
/// Combines local calendar context with individually enabled sources. A source
/// returns null when unavailable; the provider never scans devices or probes
/// a network by itself.
/// </summary>
public sealed class PermissionedEmotionContextProvider(
    IEnvironmentPermissionGate permissions,
    IReadOnlyDictionary<string, Func<CancellationToken, Task<string?>>> sources,
    TimeProvider? timeProvider = null) : IEmotionContextProvider
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<EmotionContext> GetContextAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentNullException.ThrowIfNull(sources);
        var now = _timeProvider.GetLocalNow();
        var signals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!permissions.IsEnabled(pair.Key))
                continue;

            try
            {
                var value = await pair.Value(cancellationToken);
                if (!string.IsNullOrWhiteSpace(value))
                    signals[pair.Key] = value.Length <= 128 ? value : value[..128];
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Optional context sources fail closed and do not affect conversation.
            }
        }

        var hour = now.Hour;
        var timeOfDay = hour switch
        {
            >= 5 and < 11 => "morning",
            >= 11 and < 17 => "day",
            >= 17 and < 21 => "evening",
            _ => "night"
        };

        return new EmotionContext(
            now,
            timeOfDay,
            now.DayOfWeek.ToString(),
            GetSeason(now.Month),
            PermittedSignals: signals);
    }

    private static string GetSeason(int month) => month switch
    {
        3 or 4 or 5 => "spring",
        6 or 7 or 8 => "summer",
        9 or 10 or 11 => "autumn",
        _ => "winter"
    };
}
