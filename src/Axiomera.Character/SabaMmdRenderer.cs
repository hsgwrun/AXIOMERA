using System.IO.Pipes;
using System.Text;
using System.Text.Json;
namespace Axiomera.Character;
/// <summary>Client for a local AXIOMERA bridge hosted beside a Saba-based MMD renderer.</summary>
public sealed class SabaMmdRenderer(string pipeName = "AXIOMERA.MMD") : IMmdRenderer
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    public bool IsConnected => _pipe?.IsConnected == true;
    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        if (IsConnected) return;
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(3000, cancellationToken);
        _pipe = pipe;
        _reader = new StreamReader(pipe, new UTF8Encoding(false), leaveOpen: true);
        _writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
    }
    public Task LoadModelAsync(MmdModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        var path = Path.GetFullPath(model.FilePath);
        var ext = Path.GetExtension(path);
        if (!ext.Equals(".pmx", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".pmd", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("MMDモデルは .pmx または .pmd を指定してください。", nameof(model));
        return SendAsync("load_model", new { path }, cancellationToken);
    }
    public Task PlayMotionAsync(MmdMotion motion, bool loop, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(motion);
        var path = Path.GetFullPath(motion.FilePath);
        if (!Path.GetExtension(path).Equals(".vmd", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("モーションは .vmd を指定してください。", nameof(motion));
        return SendAsync("play_motion", new { path, loop }, cancellationToken);
    }
    public Task SetExpressionsAsync(IReadOnlyList<MmdExpression> expressions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expressions);
        var values = expressions.Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .Select(x => new { name = x.Name, weight = Math.Clamp(x.Weight, 0d, 1d) }).ToArray();
        return SendAsync("set_expressions", new { expressions = values }, cancellationToken);
    }
    public Task StopAsync(CancellationToken cancellationToken) => SendAsync("stop", new { }, cancellationToken);
    private async Task SendAsync(string command, object payload, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!IsConnected || _writer is null || _reader is null) throw new InvalidOperationException("Saba bridge is not connected.");
            var id = Guid.NewGuid();
            await _writer.WriteLineAsync(JsonSerializer.Serialize(new { id, command, payload }).AsMemory(), cancellationToken);
            var line = await _reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line)) throw new IOException("The MMD bridge closed the connection.");
            using var response = JsonDocument.Parse(line);
            var root = response.RootElement;
            if (!root.TryGetProperty("id", out var responseId) || responseId.GetGuid() != id)
                throw new InvalidDataException("MMD bridge response correlation mismatch.");
            if (!root.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                throw new InvalidOperationException(root.TryGetProperty("error", out var err) ? err.GetString() : "Renderer command failed.");
        }
        finally { _gate.Release(); }
    }
    public async ValueTask DisposeAsync()
    {
        if (_pipe is not null) await _pipe.DisposeAsync();
        _reader?.Dispose(); _writer?.Dispose();
        _pipe = null; _reader = null; _writer = null;
        _gate.Dispose();
    }
}