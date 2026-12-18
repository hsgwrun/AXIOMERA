# AXIOMERA Integrated System

> **開発終了（Discontinued）** — AXIOMERAの開発は2026-12-18をもって終了しました。今後の機能追加・不具合修正・保守は予定していません。このリポジトリは開発終了時点の記録として保持されています。


AXIOMERA is the Windows desktop execution environment for **千歳冬音 (Chitose Fuyune)**, the AI agent/persona. AXIOMERA is the system and execution environment; 千歳冬音 is the AI主体. They are separate projects/modules that currently run in the same process.

> Project status: discontinued. The `main` branch is the final development snapshot. Feature branches and outstanding pull requests are preserved as historical work; they are not scheduled for further integration.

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

## Project closure and final status

- Development ended on 2026-12-18.
- No further features, bug fixes, releases or maintenance are planned.
- The repository is retained as a historical snapshot of the work completed; existing source, documentation, tests, branches and commit history are not being deleted.
- The automated CI results documented above describe the specific commits and runs at the time they were executed. They do not imply that the application is complete or supported.
- Known limitations remain, including the outstanding target-Windows runtime verification and capabilities listed above as not implemented or not connected.

## Historical development workflow

The workflow below describes the process used while the project was active. It is retained for historical context only and is no longer in effect.

- Feature work was developed on dedicated branches and reviewed through pull requests against `main`.
- Changes were integrated after static review, passing CI and documenting any remaining manual runtime checks.
