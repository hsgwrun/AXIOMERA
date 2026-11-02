# AXIOMERA Integrated System

AXIOMERA is the Windows desktop execution environment for **千歳冬音 (Chitose Fuyune)**, the AI agent/persona. AXIOMERA is the system and execution environment; 千歳冬音 is the AI主体. They are separate projects/modules that currently run in the same process.

> Project status: active development. `main` now contains the WPF desktop prototype, local-model security foundations, user-confirmed read-only folder access, Chitose Core / AXIOMERA Runtime, memory and proactive foundations, and the emotion-system foundation. New work continues on feature branches and is integrated after review and CI.

## Product direction

- A local-first desktop AI companion.
- 千歳冬音 is the AI/persona; AXIOMERA provides the runtime and controlled capabilities.
- User-visible permissions and explicit boundaries for tools and environmental data.
- A character-centered experience, with voice and subtitles as the intended primary interaction rather than a text-only chat interface.
- Extensible boundaries for future voice, Live2D, local devices and home integrations.

## Architecture

| Project | Responsibility |
|---|---|
| `Chitose.Core` | AI persona, conversation orchestration, LLM and memory contracts, emotion state and expression contracts. |
| `Axiomera.Runtime` | Execution/runtime orchestration, events, tool permissions and execution, memory persistence/approval, proactive proposals, emotion background processing and mood persistence. |
| `Axiomera.Desktop` | Windows WPF host, UI and composition of Core and Runtime. |
| `Axiomera.Desktop.Tests` | Automated tests for runtime foundations, permissions, memory and emotion behavior. |

The Core and Runtime are separate assemblies but are hosted in the same process for now. They are not separate network services.

Architecture references:
- [Chitose Core / AXIOMERA Runtime design](docs/architecture/chitose-core-runtime-design.md)
- [Emotion system design](docs/architecture/emotion-system.md)

## Implemented foundations

### Desktop and local model connection

- Windows WPF desktop shell.
- Chat UI connected to a configurable OpenAI-compatible local inference endpoint.
- Default endpoint: `http://127.0.0.1:1234/v1` (commonly usable with a local server such as LM Studio).
- Model list discovery through the compatible endpoint.
- In-flight chat cancellation.
- The current implementation is a desktop chat shell; the planned voice-first experience is not yet wired. The selected model is resolved for each request, so changing the model selection applies to the next message.

### Chitose Core and AXIOMERA Runtime

- Separate `Chitose.Core` and `Axiomera.Runtime` projects.
- Persona profile for 千歳冬音.
- Conversation message and LLM provider contracts.
- Agent orchestration with relevant saved-memory context.
- Runtime event bus with subscription and unsubscription.
- Memory persistence using local JSON Lines storage.
- Approval-gated memory candidates.
- Proactive suggestion proposals. Proposals are not executable actions.

### Permissions and safety foundations

- Default-deny permission registry with exact-scope matching.
- Individual permission revocation and global emergency-stop foundation.
- Tool execution contracts and centralized `ToolExecutor`.
- Permission checks on every tool invocation.
- Explicit confirmation gate for tools that require confirmation; the default confirmation gate denies.
- Metadata-only audit records that avoid storing prompts, file contents and full paths.
- Selected-folder file access foundation is read-only and scoped to user-selected folders.
- The model is not directly granted Windows administrator rights.

### Emotion system (new)

The emotion system is an expression-control simulation for voice, subtitles and character behavior. It is not a claim of subjective experience.

- Emotion axes cover basic and nuanced states, including joy, anger, sadness, amusement, surprise, trust, confusion, shyness, excitement and concern.
- Values are normalized to the 0–100 range.
- Short-lived session emotion is separated from persistent long-term mood.
- Long-term mood is stored in a dedicated JSON file, separate from conversation history and ordinary memory.
- Background mood evaluation is triggered by allow-listed important events and a configurable timer.
- A bounded decay function gradually moves mood values toward neutral over time.
- Evaluation is rate-limited and isolated so failures do not block foreground chat.
- Environment context includes local time, weekday and season.
- Optional weather, indoor-environment and device signals can only be queried through individually enabled source permissions.
- The context provider does not resolve location, scan devices or probe the network by itself.
- Missing or denied context sources remain absent; the system does not guess missing values.
- Emotion state is not injected into ordinary chat responses and is not proactively disclosed.
- A programmatic diagnostic snapshot and reset operation are available in the Runtime service.

Current emotion implementation limits:
- The default evaluator is conservative and deterministic. It currently does not use weather/time signals to change mood and is not yet an LLM-based background evaluator; the context/evaluator contracts are ready for that later background-session implementation.
- Event classification is not yet connected to a consent-aware conversation classifier. Ordinary conversation-response events are ignored rather than classified as positive or negative.
- No real weather API, indoor sensor or device source is connected by default.
- Voice prosody, sentence-level subtitle synchronization and Live2D expression/animation adapters are not yet implemented.
- The emotion service still needs to be wired into the desktop host lifecycle and its user settings UI.

## Current capability boundaries

The following capabilities are **not implemented or not connected** in the current `main` branch:

- Screen capture/viewing.
- Keyboard and mouse control.
- Arbitrary process or terminal execution.
- External communications initiated by the AI.
- Home-device, camera, router or NAS integrations.
- Actual TTS/STT and push-to-talk UI.
- Wake-word listening.
- Live2D rendering and expression animation.
- Weather and indoor sensor integrations.
- Automatic AUTO / FAST / THINK model routing.
- Full desktop settings UI for permissions, environment sources and emotion diagnostics.

Do not interpret an interface or extension point as a completed integration. New tools must go through the Runtime permission and confirmation boundaries.

## Safety and privacy principles

1. Default deny: a tool cannot run without the required permission.
2. Exact scope: permissions are checked against the requested scope.
3. Confirmation: confirmation-required operations are denied unless explicitly approved.
4. Emergency stop: active tool operations must honor cancellation.
5. Least privilege: Chitose Core has no direct OS/device-control API.
6. No automatic location inference or device discovery.
7. Environmental data sources are individually enabled by the user.
8. Emotion state is internal expression metadata and is not copied into normal conversation or ordinary memory.
9. Proactive suggestions remain proposals; accepting a proposal does not itself execute a tool.
10. Selected-folder preview is user-granted and read-only; it is not exposed as a model-callable tool.

## Requirements

- Windows
- .NET 10 SDK (LTS)
- A local OpenAI-compatible inference server with at least one loaded model

## Run locally

```powershell
dotnet run --project src/Axiomera.Desktop/Axiomera.Desktop.csproj
```

## Build and test

```powershell
dotnet build AXIOMERA.slnx --configuration Release
dotnet test AXIOMERA.slnx --configuration Release --no-build
```

GitHub Actions builds, tests and publishes a self-contained Windows x64 artifact for configured pull request targets.

## Development status and verification

- Phase 0 inventory and architecture notes were integrated through [PR #12](https://github.com/hsgwrun/AXIOMERA/pull/12).
- Chitose Core / AXIOMERA Runtime foundations were integrated through [PR #13](https://github.com/hsgwrun/AXIOMERA/pull/13).
- Emotion and background mood foundation were integrated through [PR #14](https://github.com/hsgwrun/AXIOMERA/pull/14).
- PR #14's GitHub Actions run #34 passed Release build, automated tests, win-x64 self-contained publish and artifact upload. This does not replace a manual Windows desktop runtime test.
- Stabilization tracker and emotion architecture correction were merged through [PR #15](https://github.com/hsgwrun/AXIOMERA/pull/15). Its Windows CI runs #47 and #49 passed Release build, automated tests, win-x64 publish and artifact upload.
- Direct local-model HTTP response regression tests were added through [PR #16](https://github.com/hsgwrun/AXIOMERA/pull/16). The corrected test run #50 passed build, all 42 automated tests, Windows x64 publish and artifact upload before merge.
- PRs #1 and #8–#16 are merged into `main`. CI verification does not replace a manual Windows desktop runtime test. Voice-first interaction, emotion host integration and external-device adapters remain future work.

## Next development steps

1. Integrate `EmotionBackgroundService` into the WPF host lifecycle and define explicit startup/shutdown ownership.
2. Add persistent user settings for individual environment-source permissions and mood reset.
3. Add a consent-aware conversation event classifier and a separate background evaluator that combines permitted weather, time-of-day and other context without storing raw conversation text in the mood store.
4. Implement AUTO / FAST / THINK model routing with measured model-switch and first-token behavior.
5. Implement push-to-talk, speech-to-text and text-to-speech.
6. Synchronize sentence-level subtitles with spoken output.
7. Connect emotion snapshots to voice prosody and future Live2D expression/animation adapters.
8. Add user-approved weather, indoor sensor and device integrations.
9. Continue regression testing and verify the complete application on a Windows desktop.

## Development workflow

- Keep feature work on dedicated branches and open reviewable PRs against `main`.
- Integrate changes only after static review, passing CI and a clear statement of any remaining manual runtime checks. Direct changes to `main` require explicit user approval.
- Do not remove working features without review.
- Record implementation status, verification results and next steps in GitHub so future sessions can continue from the repository.


## Next-session handoff — 2026-11-02

Current baseline: `main` includes the stabilization work through PR #23. The latest verified main commit at the start of this feature-planning session was `e14e9173160f9770edae4b9729ae12f1a005964c`. Main CI Run #75 passed Release build, automated tests, win-x64 publish and artifact upload. This is CI evidence only; target-PC manual verification is still outstanding.

### Completed in this session
- Recorded the configurable-model, diagnostics and Live2D-ready renderer requirements in [Issue #24](https://github.com/hsgwrun/AXIOMERA/issues/24).
- Created working branch `feat/model-settings-character-renderer-debug` from `main`.
- No application source code has been changed yet. No build, automated test run, publish or PR has been performed for Issue #24.
- Confirmed current LLM architecture remains one selected model per request through the local OpenAI-compatible endpoint. Default endpoint is `http://127.0.0.1:1234/v1`; model discovery uses `/models`; chat uses `/chat/completions`. The current endpoint parser is loopback-only.

### Next session — do these in order
1. Inspect Issue #24 and this branch before editing; confirm the branch is still based on current `main` and update it if necessary.
2. Implement user-configurable model settings: dynamically discovered models plus manual model ID entry; recommended presets `gpt-oss:20b` and Gemma 4 E4B, with the exact Gemma variant/tag selected by the user because installed forks/quantizations differ. Do not force a single model on every user.
3. Persist endpoint, selected model, favorites/presets and related preferences safely (atomic write/replace); add settings serialization and restore tests.
4. Add a diagnostics UI for endpoint validation, model refresh and connection test. Classify connection refused, timeout/cancellation, HTTP errors, malformed responses, empty model list and unknown model IDs. Never include prompts, completions, secrets or private memory in logs/reports.
5. Introduce a renderer-neutral character presentation contract and a placeholder WPF renderer. Keep emotion/persona contracts independent of the rendering SDK. Define states: Idle, Thinking, Speaking/Responding, Listening, Error, Notification and Paused. Keep normalized expression parameters and future lip-sync hooks renderer-neutral.
6. Keep Live2D/Cubism as an optional adapter/project. Do not add proprietary SDK binaries or make the main app depend on an installed Cubism runtime. Document SDK/license/runtime packaging requirements; do not claim Live2D is implemented until a real adapter is integrated and tested.
7. Add focused tests for model settings, diagnostics classification, cancellation, renderer state mapping and existing Emergency Stop behavior.
8. Run Release build, all tests and win-x64 publish through CI. Review the diff and open a draft PR linked to Issue #24. Do not merge unless CI passes.
9. Update README and `docs/development/stabilization-milestones.md` with exact commits, PR/CI results and remaining manual PC checks.

### Existing manual verification still required
Follow Issue #5 and Issue #6 for Windows target-PC smoke tests. In particular, verify launch, local endpoint connection, model selection, chat response, Emergency Stop/Resume, selected-folder grant/revoke, settings/memory/mood persistence and graceful close/relaunch. Do not mark these complete based on CI alone.

### Security / architecture constraints
- Keep local inference loopback-only unless a separately reviewed security design explicitly changes this.
- Preserve redirect blocking and cancellation propagation.
- Keep tool registration empty/default-deny; do not add screen capture, keyboard/mouse, terminal/process execution, camera/router/NAS access or external communications in this feature.
- Keep AXIOMERA as runtime/host and 千歳冬音 as the agent/persona core; renderer code must not absorb persona or memory responsibilities.
