# AXIOMERA contribution and development guide

This repository currently contains a Windows WPF local-chat prototype. Treat the README and architecture overview as the source of truth for the implemented capability boundary.

## Before changing code
- Keep the model endpoint loopback-only; do not add remote endpoints or network discovery as a shortcut.
- Treat model output and all values derived from it as untrusted.
- Do not add file writes/deletes, shell execution, screen capture, or keyboard/mouse control without a separately reviewed permission design.
- Add automated tests for boundary logic and failure paths.
- Prefer small, reviewable pull requests. Do not merge a change solely because CI compiles.

## Build locally

```powershell
dotnet --info
dotnet build AXIOMERA.slnx --configuration Release --nologo
```

## Test locally

When the test project is added, run:

```powershell
dotnet test AXIOMERA.slnx --configuration Release --nologo
```

Until then, report that automated application tests are not present rather than implying that the build runs them.

## Pull request checklist
- [ ] Scope and user-visible behavior are described.
- [ ] Security impact and trust boundaries are considered.
- [ ] New validation and failure cases have automated tests.
- [ ] Cancellation and timeout behavior are defined for long-running work.
- [ ] Documentation distinguishes implemented features from planned features.
- [ ] GitHub Actions build and test jobs pass.
- [ ] Manual Windows runtime checks are recorded when UI or OS behavior changes.
- [ ] No secrets, personal files, or generated build output are committed.

## Security issue reporting
Do not publish credentials, tokens, private user data, or exploit payloads in an issue. Describe the affected boundary, impact, reproduction conditions at a high level, and expected fail-closed behavior.
