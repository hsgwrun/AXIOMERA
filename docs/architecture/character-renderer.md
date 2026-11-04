# Character Renderer Boundary

## Responsibility split

`Chitose.Core` owns persona, conversation, memory and emotion-domain contracts. `Axiomera.Runtime` owns execution orchestration and permissions. The desktop renderer is a presentation adapter only; it must not access conversation storage, the local model client, permission registry or tool executor.

## Contract

`Axiomera.Desktop.Presentation.ICharacterRenderer` accepts renderer-neutral `CharacterPresentation` values. Supported states are Idle, Thinking, Speaking, Listening, Error, Notification and Paused. Expression channels are normalized to 0.0–1.0. Renderer-specific parameter names and mappings belong inside the adapter.

`PlaceholderCharacterRenderer` keeps the host functional when no character graphics package is installed.

## Optional Live2D / Cubism adapter

A future adapter should live in a separate project and implement `ICharacterRenderer`. The default desktop project must build without Cubism SDK/runtime binaries. Obtain the Cubism SDK under applicable Live2D licensing terms, package runtime dependencies according to those terms, and do not commit proprietary SDK assets or binaries. Lip-sync and subtitle timing can later pass through renderer-neutral presentation data; this repository does not currently implement TTS, STT, lip-sync or Live2D rendering.
