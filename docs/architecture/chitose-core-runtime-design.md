# Chitose Core / AXIOMERA Runtime Design

**Decision:** Initial deployment uses separate projects in one process (Option A).

## Project boundaries

- Chitose.Core is the AI主体. It owns persona metadata, conversation orchestration, memory contracts, and the LLM provider contract. It does not reference WPF, Windows APIs, or AXIOMERA tools.
- Axiomera.Runtime is the execution environment. It owns tool registration/execution, permission and confirmation contracts, audit contracts, cancellation contracts, event delivery, memory persistence, memory approval, and proactive proposal workflow.
- Axiomera.Desktop is the WPF host. It composes the Core and Runtime projects and presents chat, approvals, status, and emergency-stop controls.

All projects run in the same process initially. The Core and Runtime remain separate assemblies and communicate through typed interfaces so a future out-of-process transport can replace the in-process calls without moving persona or memory ownership into the UI.

## Safety invariants

1. Chitose.Core has no direct operating-system or device-control API.
2. Tool requests are executed only through ToolExecutor.
3. Every tool invocation requires an exact permission grant for its declared permission and scope.
4. Tools that require confirmation are denied unless a confirmation gate explicitly approves them.
5. Emergency-stop cancellation is linked to every active tool operation.
6. Audit events exclude prompts, file contents, and full paths.
7. Proactive suggestions are proposals only. Approval does not itself execute a tool; a separate authorized invocation is still required.
8. Memory candidates remain pending until explicitly approved.

## Initial implementation boundaries

- The first LLM adapter remains the existing OpenAI-compatible local model client.
- The memory store is local JSONL with explicit save/update/search operations.
- The current selected-folder reader remains read-only. It is not automatically exposed as a model-callable tool until a dedicated adapter and UI confirmation flow exist.
- Screen capture, keyboard/mouse control, process execution, external communications, and device integrations remain unimplemented.


## Emotion subsystem

- Emotion value types and expression contracts belong to Chitose.Core; scheduling, persistence and environmental source gating belong to AXIOMERA Runtime.
- Short-lived session emotion is not persisted. Long-term mood is stored in a dedicated JSON file, separate from conversation history and user memory.
- Background evaluation is triggered by allow-listed important events and a configurable timer. A bounded decay function gradually returns values toward neutral.
- Environmental sources are injected by the host and are disabled unless individually permitted. Local clock context is available without location access; weather must use a user-configured region.
- Emotion data is an expressive simulation and is not treated as evidence of subjective experience. It is not injected into normal dialogue or proactively disclosed.
- Current implementation provides a deterministic evaluator and extension interfaces; voice, subtitle, Live2D, weather and device adapters remain future integrations.
