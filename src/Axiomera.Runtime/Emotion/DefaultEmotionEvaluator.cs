using Chitose.Core.Emotion;

namespace Axiomera.Runtime.Emotion;

/// <summary>
/// Deterministic, bounded context evaluator. It deliberately does not infer
/// emotional valence from weather or time alone. LLM-backed evaluation can be
/// added behind IEmotionEvaluator after privacy and latency review.
/// </summary>
public sealed class DefaultEmotionEvaluator : IEmotionEvaluator
{
    public Task<EmotionVector> EvaluateAsync(
        EmotionVector currentMood,
        EmotionContext context,
        IReadOnlyList<string> sanitizedEventKinds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(currentMood);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sanitizedEventKinds);
        cancellationToken.ThrowIfCancellationRequested();

        // Environment observations are context, not a deterministic "mood command".
        // Only explicitly defined application events make a bounded adjustment.
        var next = currentMood;
        foreach (var eventKind in sanitizedEventKinds)
        {
            next = eventKind switch
            {
                "ConversationPositive" => next with { Joy = Math.Min(100, next.Joy + 3), Amusement = Math.Min(100, next.Amusement + 2) },
                "ConversationDifficult" => next with { Concern = Math.Min(100, next.Concern + 2) },
                "ConversationSurprising" => next with { Surprise = Math.Min(100, next.Surprise + 3) },
                _ => next
            };
        }

        return Task.FromResult(next.Normalize());
    }
}
