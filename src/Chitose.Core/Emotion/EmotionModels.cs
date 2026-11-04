namespace Chitose.Core.Emotion;

/// <summary>
/// A conversational expression state. This is presentation metadata, not a claim
/// that the agent has subjective feelings.
/// </summary>
public sealed record EmotionVector(
    int Joy = 0,
    int Anger = 0,
    int Sadness = 0,
    int Amusement = 0,
    int Surprise = 0,
    int Trust = 0,
    int Confusion = 0,
    int Shyness = 0,
    int Excitement = 0,
    int Concern = 0)
{
    public EmotionVector Normalize() => new(
        Clamp(Joy), Clamp(Anger), Clamp(Sadness), Clamp(Amusement), Clamp(Surprise),
        Clamp(Trust), Clamp(Confusion), Clamp(Shyness), Clamp(Excitement), Clamp(Concern));

    private static int Clamp(int value) => Math.Clamp(value, 0, 100);
}

/// <summary>Persistent ambient mood, stored separately from conversation memory.</summary>
public sealed record PersistentMood(
    EmotionVector Baseline,
    DateTimeOffset UpdatedAt,
    string SchemaVersion = "1");

/// <summary>Short-lived session emotion, never written to the persistent mood store.</summary>
public sealed record SessionEmotion(
    EmotionVector Current,
    DateTimeOffset UpdatedAt,
    Guid SessionId);

/// <summary>Sanitized, permitted context used to influence expressive state.</summary>
public sealed record EmotionContext(
    DateTimeOffset ObservedAt,
    string? TimeOfDay = null,
    string? DayOfWeek = null,
    string? Season = null,
    string? Weather = null,
    double? TemperatureCelsius = null,
    double? HumidityPercent = null,
    IReadOnlyDictionary<string, string>? PermittedSignals = null);

/// <summary>Combined output for voice, subtitles and character animation adapters.</summary>
public sealed record ExpressionSnapshot(
    EmotionVector Emotion,
    DateTimeOffset GeneratedAt,
    double Intensity = 1.0)
{
    public ExpressionSnapshot Normalize() => this with
    {
        Emotion = Emotion.Normalize(),
        Intensity = Math.Clamp(Intensity, 0.0, 1.0)
    };
}
