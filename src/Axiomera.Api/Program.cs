var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    service = "AXIOMERA",
    description = "Centralized AI-driven integration platform.",
    status = "running"
}));

app.MapHealthChecks("/healthz");

app.Run();
