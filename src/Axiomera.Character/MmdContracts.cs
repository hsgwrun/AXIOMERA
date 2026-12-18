namespace Axiomera.Character;
public sealed record MmdModel(string FilePath);
public sealed record MmdMotion(string FilePath);
public sealed record MmdExpression(string Name, double Weight);
public interface IMmdRenderer : IAsyncDisposable
{
    bool IsConnected { get; }
    Task ConnectAsync(CancellationToken cancellationToken);
    Task LoadModelAsync(MmdModel model, CancellationToken cancellationToken);
    Task PlayMotionAsync(MmdMotion motion, bool loop, CancellationToken cancellationToken);
    Task SetExpressionsAsync(IReadOnlyList<MmdExpression> expressions, CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}