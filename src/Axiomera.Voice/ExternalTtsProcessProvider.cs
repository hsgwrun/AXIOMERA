using System.Diagnostics;
namespace Axiomera.Voice;
/// <summary>Adapter for a user-configured local TTS wrapper. Model output never supplies executable paths or arguments.</summary>
public sealed class ExternalTtsProcessProvider(string executablePath, IReadOnlyList<string> arguments, string temporaryDirectory) : ITextToSpeechProvider
{
    public string ProviderName => "External TTS process";
    public async Task<Stream> SynthesizeAsync(string text, SpeechOptions options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Speech text cannot be empty.", nameof(text));
        var exe = Path.GetFullPath(executablePath);
        if (!File.Exists(exe)) throw new FileNotFoundException("Configured TTS executable was not found.", exe);
        Directory.CreateDirectory(temporaryDirectory);
        var output = Path.Combine(temporaryDirectory, $"axiomera-{Guid.NewGuid():N}.wav");
        var start = new ProcessStartInfo { FileName = exe, UseShellExecute = false, RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe)! };
        foreach (var arg in arguments)
            start.ArgumentList.Add(arg.Replace("{output}", output, StringComparison.Ordinal)
                .Replace("{voice}", options.VoiceId ?? "", StringComparison.Ordinal)
                .Replace("{speed}", options.Speed.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{pitch}", options.Pitch.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new InvalidOperationException("Could not start configured TTS process.");
        await process.StandardInput.WriteAsync(text.AsMemory(), cancellationToken);
        process.StandardInput.Close();
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var stderr = await stderrTask;
        if (process.ExitCode != 0) throw new InvalidOperationException($"TTS process failed ({process.ExitCode}): {stderr}");
        if (!File.Exists(output)) throw new InvalidDataException("TTS process did not create its output file.");
        return new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.DeleteOnClose);
    }
}