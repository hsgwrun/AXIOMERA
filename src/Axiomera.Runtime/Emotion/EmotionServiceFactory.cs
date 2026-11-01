using Chitose.Core.Emotion;
using Axiomera.Runtime.Events;

namespace Axiomera.Runtime.Emotion;

/// <summary>
/// Composition helper used by the desktop host. Environment sources are injected
/// explicitly so the runtime cannot discover locations or devices by itself.
/// </summary>
public static class EmotionServiceFactory
{
    public static EmotionBackgroundService Create(
        IEventBus events,
        string moodFilePath,
        IEnvironmentPermissionGate environmentPermissions,
        IReadOnlyDictionary<string, Func<CancellationToken, Task<string?>>> permittedSources,
        EmotionOptions? options = null,
        IEmotionExpressionSink? expressionSink = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moodFilePath);
        var contextProvider = new PermissionedEmotionContextProvider(
            environmentPermissions,
            permittedSources,
            timeProvider);

        return new EmotionBackgroundService(
            events,
            new JsonEmotionStateStore(moodFilePath),
            contextProvider,
            new DefaultEmotionEvaluator(),
            options,
            expressionSink);
    }
}
