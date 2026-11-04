namespace Chitose.Core.Emotion;

public interface IEmotionStateStore
{
    Task<PersistentMood?> LoadMoodAsync(CancellationToken cancellationToken);

    Task SaveMoodAsync(PersistentMood mood, CancellationToken cancellationToken);

    Task ResetMoodAsync(CancellationToken cancellationToken);
}

public interface IEmotionContextProvider
{
    /// <summary>
    /// Returns only signals explicitly enabled by the user. Missing/disabled
    /// sources must be represented as absent values, never inferred.
    /// </summary>
    Task<EmotionContext> GetContextAsync(CancellationToken cancellationToken);
}

public interface IEmotionEvaluator
{
    Task<EmotionVector> EvaluateAsync(
        EmotionVector currentMood,
        EmotionContext context,
        IReadOnlyList<string> sanitizedEventKinds,
        CancellationToken cancellationToken);
}

public interface IEmotionExpressionSink
{
    ValueTask ApplyAsync(ExpressionSnapshot snapshot, CancellationToken cancellationToken);
}
