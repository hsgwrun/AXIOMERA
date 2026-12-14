# AXIOMERA Integrated System

AXIOMERA is the Windows desktop execution environment for **千歳冬音 (Chitose Fuyune)**, the AI agent/persona. AXIOMERA is the system and execution environment; 千歳冬音 is the AI主体. They are separate projects/modules that currently run in the same process.

> Project status: active development. This branch (`feat/issue-28-desktop-character-shell`) is the current integration tip: it contains all of `main` plus the open PR stack — PR #26 (model settings foundations), PR #27 (WPF settings/diagnostics wiring) and PR #29 (character-only desktop shell). PRs #26–#29 are still draft; see "Integration status" below for merge order and CI results.

## Product direction

- A local-first desktop AI companion.
- 千歳冬音 is the AI/persona; AXIOMERA provides the runtime and controlled capabilities.
- User-visible permissions and explicit boundaries for tools and environmental data.
- A Desktop Mate-style, character-only desktop experience centered on 千歳冬音 is the approved primary UI direction.
- Conversation and settings are secondary surfaces opened on demand; no persistent chat panel or dashboard is shown by default.
- Live2D Cubism is the target renderer, but the current implementation still uses a temporary WPF vector placeholder pending SDK/licensing verification and a model asset.
- The NERV/MAGI command-center concept is a separate future project and is explicitly out of scope for AXIOMERA.

## Architecture

| Project | Responsibility |
|---|---|
| `Chitose.Core` | AI persona, conversation orchestration, LLM and memory contracts, emotion state and expression contracts. |
| `Axiomera.Runtime` | Execution/runtime orchestration, events, tool permissions and execution, memory persistence/approval, proactive proposals, emotion background processing and mood persistence. |
| `Axiomera.Desktop` | Windows WPF host, UI and composition of Core and Runtime. |
| `Axiomera.Desktop.Tests` | Automated tests for runtime foundations, permissions, memory, emotion, settings and renderer behavior. |

The Core and Runtime are separate assemblies but are hosted in the same process for now. They are not separate network services.

UI specification: [Desktop Character Experience](docs/ui/desktop-character-experience.md)

Architecture references:
- [Chitose Core / AXIOMERA Runtime design](docs/architecture/chitose-core-runtime-design.md)
- [Emotion system design](docs/architecture/emotion-system.md)

## Implemented foundations

### Desktop shell

- The primary window is a compact, fully opaque, borderless, always-on-top character window showing 千歳冬音 as a desktop character (drag to position, double-click opens conversation, right-click menu for conversation/exit). The visible character is a temporary WPF vector placeholder; Live2D Cubism SDK and a model asset are not integrated.
- Conversation, local-model settings, diagnostics and permission UI live in a separate secondary window opened from the character. The existing Core/Runtime composition and security boundaries are preserved in that host.
- Desktop-wide Emergency Stop ("全処理停止") and Resume ("再開") controls. Emergency Stop cancels chat generation and model discovery, blocks new tool invocations, cancels active tool work, pauses the emotion service, and is recorded in the metadata-only audit log. Resume is explicit and user-initiated.
- Settings are saved when endpoint/model fields lose focus and are flushed again before shutdown; the flush is not cancelled by Emergency Stop, and stopping also saves settings first (PR #29 / commit `a77ae3b`).

### Desktop and local model connection

- Chat UI connected to a configurable OpenAI-compatible local inference endpoint.
- Default endpoint: `http://127.0.0.1:1234/v1` (commonly usable with a local server such as LM Studio).
- Editable endpoint and model selection with manual model ID entry, the gpt-oss preset and user-managed model favorites; endpoint, selected model and favorites persist via the atomic settings store and are restored on startup.
- Model list discovery through the compatible endpoint, with an explicit refresh action.
- Connection diagnostics with a safe, copyable report; prompts, completions, credentials and raw server error payloads are excluded from diagnostics.
- Safe model-not-found detection for HTTP 404 and compatible HTTP 400 error envelopes without exposing raw server error bodies.
- Endpoint changes invalidate the previously connected client and require a fresh loopback-validated connection; the selected model ID is captured per request so an in-flight request cannot silently switch models.
- In-flight chat cancellation; changing the model selection applies to the next message.
- The planned voice-first experience is not yet wired; interaction is text-based chat today.

### Chitose Core and AXIOMERA Runtime

- Separate `Chitose.Core` and `Axiomera.Runtime` projects.
- Persona profile for 千歳冬音.
- Conversation message and LLM provider contracts.
- Agent orchestration with relevant saved-memory context.
- Runtime event bus with subscription and unsubscription.
- Memory persistence using local JSON Lines storage with failure-safe atomic snapshot writes (same-directory temp file + replace). Cancellation preserves the previous file; a persistence failure keeps approval candidates pending so approval can be retried; concurrent approvals are serialized per candidate.
- Approval-gated memory candidates.
- Proactive suggestion proposals. Proposals are not executable actions.

### Permissions and safety foundations

- Default-deny permission registry with exact-scope matching.
- Individual permission revocation and a global emergency-stop controller; in-memory permission grants are revoked when the desktop window closes.
- Tool execution contracts and centralized `ToolExecutor`; permission is checked on every invocation and confirmation-required tools are denied unless explicitly approved (the default confirmation gate denies).
- Emergency stop propagates through the tool execution path: new invocations are denied, active operations are cancelled, and denied/cancelled operations are recorded as metadata-only audit records.
- Metadata-only audit records that avoid storing prompts, file contents and full paths; audit sink storage failures propagate instead of silently reporting success.
- Selected-folder file access foundation is read-only and scoped to user-selected folders (user-confirmed grant, top-level allow-listed text files, reparse-point rejection, 1 MiB read cap, immediate revocation).
- The model is not directly granted Windows administrator rights.

### Emotion system

The emotion system is an expression-control simulation for voice, subtitles and character behavior. It is not a claim of subjective experience.

- Emotion axes cover basic and nuanced states, including joy, anger, sadness, amusement, surprise, trust, confusion, shyness, excitement and concern.
- Values are normalized to the 0–100 range.
- Short-lived session emotion is separated from persistent long-term mood.
- Long-term mood is stored in a dedicated JSON file (`%LocalAppData%/AXIOMERA/Chitose/mood.json`), separate from conversation history and ordinary memory.
- Background mood evaluation is triggered by allow-listed important events and a configurable timer.
- A bounded decay function gradually moves mood values toward neutral over time.
- Evaluation is rate-limited and isolated so failures do not block foreground chat; disposal waits for in-flight evaluation/reset work.
- The WPF host owns the emotion service lifecycle: started on window load, mood persisted on close, no optional environmental providers registered and all environmental source permissions denied by default (only local calendar context is available).
- During Emergency Stop the emotion service pauses event intake, evaluation and expression output; queued sanitized events are retained and resume only after explicit user action.
- Environment context includes local time, weekday and season.
- Optional weather, indoor-environment and device signals can only be queried through individually enabled source permissions.
- The context provider does not resolve location, scan devices or probe the network by itself.
- Missing or denied context sources remain absent; the system does not guess missing values.
- Emotion state is not injected into ordinary chat responses and is not proactively disclosed.
- A programmatic diagnostic snapshot and reset operation are available in the Runtime service.
- The WPF host drives renderer-neutral placeholder presentation states (Idle, Thinking, Speaking, Error, Paused; Listening and Notification exist in the contract but are not yet driven by voice or notification subsystems).

Current emotion implementation limits:
- The default evaluator is conservative and deterministic. It currently does not use weather/time signals to change mood and is not yet an LLM-based background evaluator; the context/evaluator contracts are ready for that later background-session implementation.
- Event classification is not yet connected to a consent-aware conversation classifier. Ordinary conversation-response events are ignored rather than classified as positive or negative.
- No real weather API, indoor sensor or device source is connected by default.
- Voice prosody, sentence-level subtitle synchronization and Live2D expression/animation adapters are not yet implemented.
- User settings UI for environment-source permissions, mood reset and emotion diagnostics is not implemented.

## Current capability boundaries

The following capabilities are **not implemented or not connected** in the current branch:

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
- Settings UI for permissions, environment sources, mood reset and emotion diagnostics (model/endpoint settings UI exists; these do not).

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

## Integration status and verification

Merged into `main`:

- Phase 0 inventory and architecture notes ([PR #12](https://github.com/hsgwrun/AXIOMERA/pull/12)); Chitose Core / AXIOMERA Runtime foundations ([PR #13](https://github.com/hsgwrun/AXIOMERA/pull/13)); emotion and background mood foundation ([PR #14](https://github.com/hsgwrun/AXIOMERA/pull/14)).
- Stabilization tracker and emotion architecture correction ([PR #15](https://github.com/hsgwrun/AXIOMERA/pull/15)); local-model HTTP response regression tests, all 42 tests passing in CI Run #50 ([PR #16](https://github.com/hsgwrun/AXIOMERA/pull/16)).
- Failure-safe atomic memory persistence with cancellation and concurrent-approval coverage ([PR #17](https://github.com/hsgwrun/AXIOMERA/pull/17)).
- Emergency-stop coverage in the tool execution path, metadata-only denied audit records ([PR #18](https://github.com/hsgwrun/AXIOMERA/pull/18)); audit sink failure propagation ([PR #19](https://github.com/hsgwrun/AXIOMERA/pull/19)).
- Desktop-wide Emergency Stop / Resume linked to chat and model discovery cancellation ([PR #20](https://github.com/hsgwrun/AXIOMERA/pull/20)).
- Emotion service disposal synchronization ([PR #21](https://github.com/hsgwrun/AXIOMERA/pull/21)); emotion service integrated into the WPF host lifecycle with external context disabled by default ([PR #22](https://github.com/hsgwrun/AXIOMERA/pull/22)); emotion pause during Emergency Stop with queued-event retention ([PR #23](https://github.com/hsgwrun/AXIOMERA/pull/23)). Main CI runs #69, #71, #75 passed build, all 53 tests, win-x64 publish and artifact upload.

Open draft PR stack (contained in this branch, not yet merged):

- [PR #26](https://github.com/hsgwrun/AXIOMERA/pull/26): model-favorite settings normalization, atomic settings persistence, structured local-model diagnostics, renderer-neutral character presentation contract, placeholder renderer and focused tests. CI Run #83 passed build, tests, win-x64 publish and artifact upload.
- [PR #27](https://github.com/hsgwrun/AXIOMERA/pull/27): wires the settings foundation into the WPF host — endpoint/model profiles, manual model ID, favorites, diagnostics, safe report copy, per-request model capture and renderer-state integration; adds regression tests (model-not-found, redaction, timeout/cancellation, renderer states). CI Run #104 passed build, all 73 tests, win-x64 publish and artifact upload.
- [PR #29](https://github.com/hsgwrun/AXIOMERA/pull/29): character-only desktop shell (this branch's base is the PR #27 branch, not `main`). Replaces the chat-first MainWindow with the transparent character host and moves conversation/settings to a secondary window; adds focus-loss settings save and a shutdown settings flush that is not cancelled by Emergency Stop. CI Run #110 passed for the tested code commit; commit `a77ae3b` (settings save across emergency stop) passed build, tests and publish in CI Run #113 — the final artifact upload step failed because the GitHub Actions artifact storage quota was hit, which is an infrastructure issue, not a code defect.

Merge order note: PR #29 is stacked on the PR #27 branch, and PR #27/PR #26 both target `main`. Decide the merge order for PRs #25–#29 together; do not merge this branch into `main` directly while its base is the Issue #24 branch.

CI verification does not replace a manual Windows desktop runtime test. See [the stabilization tracker](docs/development/stabilization-milestones.md) for the full milestone checklist and [the Issue #28 persistence handoff](docs/development/issue-28-persistence-handoff.md) for the latest session state.

## Next development steps

1. Target-PC restart test (highest priority): run this branch on the Windows PC, change Endpoint / Model / favorites, press Emergency Stop, close and relaunch, and verify settings are retained. Record the result in Issue #28; the persistence part of #28 can then be closed.
2. Resolve the GitHub Actions artifact storage quota (delete old artifacts or adjust retention), rerun CI and confirm the artifact upload step succeeds.
3. Decide the merge order for the draft PR stack (#25–#29) and integrate into `main` after review and passing CI.
4. Add automated settings persistence tests (`AtomicSettingsStore` round-trip and `AppSettings.Normalize()`) to guard the Issue #28 fix against regression.
5. Add persistent user settings for individual environment-source permissions and mood reset, plus an emotion diagnostics UI.
6. Add a consent-aware conversation event classifier and a separate background evaluator that combines permitted weather, time-of-day and other context without storing raw conversation text in the mood store.
7. Implement AUTO / FAST / THINK model routing with measured model-switch and first-token behavior.
8. Implement push-to-talk, speech-to-text and text-to-speech.
9. Synchronize sentence-level subtitles with spoken output.
10. Connect emotion snapshots to voice prosody and future Live2D expression/animation adapters.
11. Add user-approved weather, indoor sensor and device integrations.
12. Continue regression testing and verify the complete application on a Windows desktop (Milestones 1–6 in the stabilization tracker).

## Development workflow

- Keep feature work on dedicated branches and open reviewable PRs against `main`.
- Integrate changes only after static review, passing CI and a clear statement of any remaining manual runtime checks. Direct changes to `main` require explicit user approval.
- Do not remove working features without review.
- Record implementation status, verification results and next steps in GitHub so future sessions can continue from the repository.
