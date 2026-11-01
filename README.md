# AXIOMERA Integrated System

AXIOMERA is a Windows desktop companion for an AI that lives on the user's PC and can work through explicitly enabled local tools.

## Product direction

- Keep the AI companion visible on the desktop.
- Run the agent and, as the first option, its model locally.
- Let the agent work with files and desktop input through AXIOMERA tools.
- Keep each tool's permissions visible and user-controlled.

## Current status

The repository contains the first desktop shell: a small, draggable, always-on-top WPF window. The AI runtime and file, screen, keyboard, and mouse tools are not connected yet. Their permission model and integration points are outlined in [the architecture overview](docs/architecture/overview.md).

## Requirements

- Windows
- .NET 10 SDK (LTS)

## Run locally

```powershell
dotnet run --project src/Axiomera.Desktop/Axiomera.Desktop.csproj
```

## Build

```powershell
dotnet build AXIOMERA.slnx --configuration Release
```

GitHub Actions builds the Windows desktop solution for pull requests and pushes to `main`.
