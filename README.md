# AXIOMERA Integrated System

AXIOMERA is a Windows desktop companion for an AI that lives on the user's PC and works through AXIOMERA tools.

## Product direction

- Keep the AI companion visible on the desktop.
- Run the AI locally on the PC.
- Let the AI work with files and desktop input through user-enabled local tools.
- Keep tool permissions visible and user-controlled.

## Current status

The first desktop shell now includes chat with a local OpenAI-compatible model server. By default it connects to `http://127.0.0.1:1234/v1`; the endpoint must stay on localhost. The AI runtime is managed separately. File, screen, keyboard, and mouse tools are not connected yet.

For example, LM Studio can serve a loaded local model through an OpenAI-compatible local API. Start its server, then connect from AXIOMERA and select a model.

## Requirements

- Windows
- .NET 10 SDK (LTS)
- A local OpenAI-compatible inference server with at least one loaded model

## Run locally

```powershell
dotnet run --project src/Axiomera.Desktop/Axiomera.Desktop.csproj
```

## Build

```powershell
dotnet build AXIOMERA.slnx --configuration Release
```

GitHub Actions builds the Windows desktop solution for pull requests and pushes to `main`.
