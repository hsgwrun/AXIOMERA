namespace Axiomera.Runtime.Emotion;

/// <summary>Configuration for independent background mood evaluation.</summary>
public sealed record EmotionOptions(
    TimeSpan DecayInterval,
    TimeSpan MinimumEvaluationInterval,
    double DecayPerHour,
    bool EnableAutomaticEvaluation = true)
{
    public static EmotionOptions Default { get; } = new(
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(2),
        0.08);

    public EmotionOptions Validate()
    {
        if (DecayInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(DecayInterval));
        if (MinimumEvaluationInterval < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(MinimumEvaluationInterval));
        if (!double.IsFinite(DecayPerHour) || DecayPerHour is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(DecayPerHour));
        return this;
    }
}
