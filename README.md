# AXIOMERA Integrated System

AXIOMERA is a Windows desktop companion for a locally hosted AI model. The long-term goal is to let the assistant work through explicit, user-controlled local tools.

## Current status

The current prototype is a **local-chat-only WPF shell**. It can connect to an OpenAI-compatible model server, list available models, send chat messages, stop an in-flight response, and persist the selected endpoint/model.

It does **not** currently read or write user files, capture the screen, or send keyboard or mouse input. UI permission indicators are not evidence that those capabilities are implemented.

## Security boundary

- The configured model endpoint must use HTTP or HTTPS and resolve as a loopback address.
- Keep the model server bound to loopback. Do not expose it to a LAN or the public internet.
- Do not place secrets or API keys in repository files or issue comments.
- Treat all model output as untrusted text. No shell, file mutation, or desktop-control tools are connected in this prototype.
- Review [the architecture notes](docs/architecture/overview.md) before adding new tool capabilities.

**Important:** Loopback URL validation alone is not sufficient if the HTTP client follows redirects. The redirect-hardening issue is tracked in [#2](https://github.com/hsgwrun/AXIOMERA/issues/2). Do not treat the local-only boundary as fully hardened until that issue and its regression tests are complete.

## Requirements

- Windows 10/11
- .NET 10 SDK
- A local OpenAI-compatible inference server with at least one model loaded

AXIOMERA does not bundle model weights or an inference runtime. The model server is installed and managed separately.

## Example: LM Studio

1. Install and start LM Studio.
2. Load a model compatible with your hardware.
3. Start its local server using the OpenAI-compatible API.
4. Keep the server bound to localhost.
5. In AXIOMERA, use the server's local base URL (the default is `http://127.0.0.1:1234/v1`) and select a listed model.

Other compatible local servers may work, but have not all been verified.

## Run locally

```powershell
dotnet run --project src/Axiomera.Desktop/Axiomera.Desktop.csproj
```

## Build

```powershell
dotnet build AXIOMERA.slnx --configuration Release --nologo
```

## Validation status

GitHub Actions has completed a Windows Release build successfully for the initial prototype. This verifies compilation only; it does not prove that the application has been launched or exercised on every target PC.

There is no automated application test suite yet. Test coverage is tracked in [#3](https://github.com/hsgwrun/AXIOMERA/issues/3). A manual Windows smoke test is also required before calling the prototype runtime-verified.

## Troubleshooting

### Connection refused

- Confirm the model server is running.
- Confirm its API server is enabled and bound to localhost.
- Confirm the port and base path match the server configuration.

### No models are listed

- Load a model in the inference application first.
- Confirm the server exposes the OpenAI-compatible `/models` endpoint.
- Check that AXIOMERA's base URL ends at the API root (for example, `/v1`), not at an individual endpoint.

### Unexpected response or JSON error

- Confirm the selected server implements OpenAI-compatible `/models` and `/chat/completions` response shapes.
- Check the model server logs for request errors.

### Response appears stuck

- Use the Stop control in AXIOMERA.
- If cancellation does not complete, stop the inference server separately and restart it.

## Roadmap

- [#2](https://github.com/hsgwrun/AXIOMERA/issues/2) Reject API redirects.
- [#3](https://github.com/hsgwrun/AXIOMERA/issues/3) Add automated tests.
- [#4](https://github.com/hsgwrun/AXIOMERA/issues/4) Add constrained, read-only browsing of a user-selected folder.
- [#5](https://github.com/hsgwrun/AXIOMERA/issues/5) Define per-tool permissions, audit logging, and emergency-stop behavior.
- [#6](https://github.com/hsgwrun/AXIOMERA/issues/6) Complete setup and manual runtime verification.
