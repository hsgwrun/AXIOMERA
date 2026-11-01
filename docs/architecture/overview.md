# Initial architecture direction

**Status:** Bootstrap proposal  
**Date:** 2026-11-01

## Starting shape

Begin with one ASP.NET Core API host and a modular codebase. This keeps the first deployable small while leaving room to separate components if real workloads require it.

## Boundaries

- Keep provider-specific API calls, authentication details, and payload translation inside integration adapters.
- Keep orchestration and product rules independent of any one provider.
- Keep HTTP endpoints thin: validate requests and delegate work to application code.
- Do not commit credentials. Supply secrets through the eventual deployment environment.

## Decisions to make with the first workflow

- Which external system should AXIOMERA connect to first?
- Does the first workflow need background jobs or can it complete within an HTTP request?
- What data must be persisted, and for how long?
- What identity and access controls are required?
- Which operational signals are needed for failures and retries?

Add infrastructure such as a database, queue, or distributed service boundary when the first workflow establishes a concrete need.
