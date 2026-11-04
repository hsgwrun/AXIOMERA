using System;

namespace Axiomera.Desktop.Presentation;

public enum CharacterPresentationState { Idle, Thinking, Speaking, Listening, Error, Notification, Paused }

public sealed record CharacterExpression(double Joy = 0, double Anger = 0, double Sadness = 0,
    double Surprise = 0, double Concern = 0)
{
    public CharacterExpression Normalize() => new(Clamp(Joy), Clamp(Anger), Clamp(Sadness), Clamp(Surprise), Clamp(Concern));
    private static double Clamp(double value) => double.IsFinite(value) ? Math.Clamp(value, 0d, 1d) : 0d;
}

public sealed record CharacterPresentation(CharacterPresentationState State, CharacterExpression Expression, string? Subtitle = null);

/// <summary>Renderer adapter only; it must not own conversation, memory, permission or model orchestration.</summary>
public interface ICharacterRenderer : IDisposable
{
    void Update(CharacterPresentation presentation);
}

/// <summary>Safe no-op placeholder when no character graphics package is installed.</summary>
public sealed class PlaceholderCharacterRenderer : ICharacterRenderer
{
    public CharacterPresentation Current { get; private set; } = new(CharacterPresentationState.Idle, new CharacterExpression());

    public void Update(CharacterPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        Current = presentation with
        {
            Expression = (presentation.Expression ?? new CharacterExpression()).Normalize(),
            Subtitle = string.IsNullOrWhiteSpace(presentation.Subtitle) ? null : presentation.Subtitle
        };
    }

    public void Dispose() { }
}
