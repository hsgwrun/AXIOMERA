# AXIOMERA

**Status: Restart in progress**  
**Product direction updated: 2026-12-18**

AXIOMERA is a Windows desktop AI assistant built around a local-first agent runtime, a user-selected MMD character and pluggable voice software.

## Product decisions
- MMD-first character presentation using existing PMX/PMD models and VMD motions.
- No original character. 千歳冬音 is retired and is not part of the current product.
- Voice synthesis and recognition are provider-based. Vendor-specific support is added only after its interface is verified.
- WPF desktop application with opaque, modern UI surfaces.
- Local LLM support through OpenAI-compatible endpoints such as LM Studio and compatible Ollama APIs.
- Permissions, confirmation, audit and emergency stop are Runtime responsibilities, not model privileges.

## Projects
| Project | Responsibility |
|---|---|
| Axiomera.Agent.Core | Conversation orchestration and provider/memory contracts. |
| Axiomera.Runtime | Permissioned execution, event bus, memory and audit foundations. |
| Axiomera.Desktop | WPF host and user interface. |
| Axiomera.Character | MMD renderer contracts and local Saba bridge client. |
| Axiomera.Voice | TTS/STT contracts and local process adapter. |
| Axiomera.Desktop.Tests | Automated regression and safety tests. |

## MMD
The character project currently contains renderer contracts and a named-pipe client for the AXIOMERA MMD bridge. The Saba-side bridge host and full WPF integration remain outstanding. The client accepts PMX/PMD models and VMD motions; it does not bundle model assets. Check licenses for every model, motion, texture and audio asset.

Saba upstream: https://github.com/benikabocha/saba

## Voice
Voice providers are replaceable. The initial external TTS adapter uses a user-configured executable and fixed argument template. It does not accept executable paths or shell commands from model output. A specific VOICEROID product is not claimed to be supported until its official interface or a compatible wrapper is verified.

## Safety
- Default-deny permissions.
- Explicit confirmation for sensitive operations.
- Selected-folder access remains read-only by default.
- No arbitrary model-generated shell execution.
- Metadata-only audit records.
- Emergency stop and cancellation for active operations.

## Build and test
Requires Windows and the .NET 10 SDK.
  
    dotnet build AXIOMERA.slnx --configuration Release
    dotnet test AXIOMERA.slnx --configuration Release --no-build

## Development status
This restart branch is an active implementation workspace. Interfaces and protocols are not completed integrations. MMD rendering, speech I/O, desktop wiring, complete settings, packaging and consolidated regression testing remain to be implemented and verified.

See docs/architecture/mmd-first-restart.md and docs/development/restart-roadmap.md.
