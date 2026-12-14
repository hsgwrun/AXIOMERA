# Desktop Character Experience

Status: user-approved direction, implementation in progress (2026-11-04).

## Product decision

AXIOMERA's primary desktop experience is a character-only, always-available desktop companion centered on **千歳冬音**. The interaction model should feel closer to Desktop Mate than to a conventional AI chat client.

The NERV/MAGI-inspired command-center concept is explicitly out of scope for AXIOMERA. It is a separate project to branch from the AXIOMERA codebase only after AXIOMERA is complete.

## Primary window

- Opaque, borderless, compact WPF window with a solid background; the desktop must not show through the window surface.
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
- The primary window is fully opaque and does not reveal the desktop behind it.
- Existing safety boundaries remain unchanged.


## Live2D SDK research (2026-11-04)

Official references:
- [Cubism SDK for Native](https://docs.live2d.com/cubism-sdk-manual/cubism-sdk-for-native/)
- [Cubism platform support status](https://docs.live2d.com/cubism-sdk-manual/platform/)
- [Cubism SDK download](https://www.live2d.com/sdk/download/native/)
- [SDK release license](https://www.live2d.com/sdk/license/)

Findings:
- Live2D's current platform matrix lists Windows support for the Native SDK with DirectX 9.0c, DirectX 11 and Vulkan rendering engines.
- WPF is not listed as a first-party Cubism host framework in that matrix. Integrating Native rendering into this WPF application therefore requires an application-owned graphics interop surface/adapter; it must not be described as an officially supported WPF integration.
- The SDK package is distributed through Live2D's official download page and requires acceptance of the applicable proprietary and open software license agreements.
- Cubism Core is not published as an ordinary GitHub source dependency; it is included in the official SDK package. Do not attempt to replace it with an unofficial binary or commit SDK/Core binaries to this repository.
- SDK verification/development and content release have different licensing stages. The release license page states that individual and small-scale users are generally exempt from the release license/payment except for Expandable Applications; the applicable category must be checked for the actual product and distribution model before public release.

Implementation decision:
- First evaluate the official Native SDK with DirectX 11 for the WPF desktop host, while keeping the renderer adapter isolated from Chitose.Core and AXIOMERA.Runtime.
- Do not add the SDK package, Core binary, or model files until the user has obtained the official package and confirmed the model asset's usage rights.
- A real model asset is required for end-to-end Live2D validation. Until then, the WPF vector placeholder remains explicitly temporary.
