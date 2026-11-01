# AXIOMERA

AXIOMERA Integrated System is a centralized AI-driven integration platform.

## Project status

This repository contains the initial .NET API bootstrap. Product scope, the first external integration, identity model, and persistence strategy are still to be defined.

## Repository layout

- `src/Axiomera.Api` — ASP.NET Core API host
- `docs/architecture` — initial architecture direction and open design decisions

## Requirements

- .NET 10 SDK (LTS)

## Run locally

```sh
dotnet run --project src/Axiomera.Api/Axiomera.Api.csproj -- --urls http://localhost:5000
```

The API exposes:

- `GET /` — service name and running status
- `GET /healthz` — process health check

For example:

```sh
curl http://localhost:5000/healthz
```

## Architecture

The starting point is one API host. Keep provider-specific integration code behind adapters and introduce additional modules when a real workflow needs them. See [the architecture overview](docs/architecture/overview.md).

## Development

The GitHub Actions workflow builds the solution for pull requests and pushes to `main`. Tests and integrations will be added with the first defined product workflow.
