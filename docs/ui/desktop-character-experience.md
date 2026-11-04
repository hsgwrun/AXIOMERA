# Desktop Character Experience

Status: user-approved direction, implementation in progress (2026-11-04).

## Product decision

AXIOMERA's primary desktop experience is a character-only, always-available desktop companion centered on **千歳冬音**. The interaction model should feel closer to Desktop Mate than to a conventional AI chat client.

The NERV/MAGI-inspired command-center concept is explicitly out of scope for AXIOMERA. It is a separate project to branch from the AXIOMERA codebase only after AXIOMERA is complete.

## Primary window

- Transparent, borderless, compact WPF window.
- The Live2D character is the only persistent visual element.
- No persistent chat transcript, settings dashboard, status panel, navigation rail, or system-monitor widgets.
- The character can be repositioned by dragging.
- Character presentation states (idle, thinking, responding, error, paused) are expressed through the character renderer, not through a permanent status dashboard.
- Avoid stealing focus during idle operation. Chat and settings surfaces appear only when explicitly invoked.
- Provide an unobtrusive way to reveal the interaction affordance (e.g. click/right-click context menu or a small transient radial/menu surface). Do not keep a large toolbar visible.

## Secondary surfaces

These are transient and opened from the character:
- Conversation: compact chat window or input overlay, hidden until requested.
- Settings: endpoint, model selection, favorites, startup behavior and appearance.
- Diagnostics: only on request; sensitive prompts, completions, credentials and raw server error bodies must never be copied into diagnostics.
- Exit / hide / show controls.

The secondary surfaces must not change the primary product identity back into a chat-first application.

## Live2D integration

- Target Live2D Cubism for the actual character rendering.
- Keep the existing renderer-neutral presentation boundary; the WPF host must not own Cubism model logic.
- Introduce a dedicated Live2D renderer adapter only after verifying the official SDK version, redistribution terms, required native/runtime assets, and Windows/WPF integration approach.
- Do not claim Live2D is implemented while a placeholder renderer is active.
- The repository currently has no confirmed user-supplied Cubism model asset in this issue. Model assets and any required SDK package/licensing must be handled explicitly; do not silently commit third-party SDK binaries or copyrighted model data.

## Interaction and safety

- The character is a presentation surface, not a privileged OS agent.
- Preserve Runtime/Core separation.
- Preserve default-deny tool permissions, explicit scope, confirmation gates, audit, cancellation, and Emergency Stop.
- Do not add screen capture, keyboard/mouse automation, process execution, camera/router/NAS access, or external network integrations as part of the UI refresh.
- Voice input/output and lip-sync remain separate capabilities and must not be represented as working until implemented and permissioned.

## Implementation sequence

1. Stabilize settings persistence and reproduce the user's restart failure with tests.
2. Refactor the WPF host into a compact character-only shell and move chat/settings to transient windows.
3. Define renderer lifecycle and input/event bridge without leaking WPF dependencies into Chitose.Core.
4. Verify Live2D Cubism SDK and licensing/integration requirements; implement the adapter only after that check.
5. Add UI automation/static validation where feasible and run CI build, tests and win-x64 publish.
6. Ask the user for a Windows smoke test only after the CI artifact is ready.

## Acceptance criteria

- Launch shows only 千歳冬音 as the persistent desktop element.
- No conventional chat UI or NERV/MAGI command center is shown by default.
- Character can be repositioned without opening a full application window.
- Chat and settings are available on demand and can be closed independently.
- App restart restores endpoint, selected model and favorite models.
- Live2D implementation status is stated honestly; placeholder rendering is not called Live2D.
- Existing safety boundaries remain unchanged.
