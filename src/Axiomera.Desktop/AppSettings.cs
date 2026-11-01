namespace Axiomera.Desktop;

internal sealed class AppSettings
{
    public string Endpoint { get; init; } = "http://127.0.0.1:1234/v1";
    public string? Model { get; init; }
}
