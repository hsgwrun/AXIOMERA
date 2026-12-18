namespace Axiomera.Voice;
public sealed record SpeechOptions(string? VoiceId = null, double Speed = 1.0, double Pitch = 1.0);
public interface ITextToSpeechProvider
{
    string ProviderName { get; }
    Task<Stream> SynthesizeAsync(string text, SpeechOptions options, CancellationToken cancellationToken);
}
public interface ISpeechToTextProvider
{
    string ProviderName { get; }
    Task<string> TranscribeAsync(Stream audio, string? language, CancellationToken cancellationToken);
}