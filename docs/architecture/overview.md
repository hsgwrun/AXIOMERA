# AXIOMERA desktop architecture

**Status:** Initial architecture and safety constraints  
**Last updated:** 2026-11-01

## Product intent

AXIOMERA is a Windows desktop AI companion. The model runtime should remain replaceable and local-first. The assistant may eventually use local tools, but every capability must be implemented as a separate adapter behind a permission boundary.

## Current prototype boundary

The current WPF application can:
- Connect to an OpenAI-compatible API endpoint intended to be loopback-only.
- List models.
- Send non-streaming chat requests.
- Cancel an in-flight chat request.
- Persist the selected endpoint and model in the current user's LocalAppData folder.

It cannot:
- List, read, create, modify, move, or delete user files.
- Capture the screen.
- Send keyboard or mouse input.
- Execute shell commands or launch programs through AI tool calls.

Do not infer implementation from UI labels or future-direction documentation.

## Trust boundaries

1. **Model runtime:** The model server is a separate process. Its output is untrusted and may be incorrect or adversarial.
2. **HTTP transport:** The current endpoint parser checks for HTTP/HTTPS and loopback. Automatic redirects must be disabled; a loopback URL must never be allowed to redirect a request to a non-loopback destination. See issue #2.
3. **Desktop application:** The WPF app owns user-visible permission state and must be the authority for whether tools may run.
4. **Tool adapters:** Each adapter receives validated, typed requests. Model output must never be passed directly to operating-system APIs, a shell, or a filesystem path without validation.
5. **User data:** File access is denied unless a user explicitly selects and grants a directory.

## Required permission model

Use default-deny permissions. A permission grant must be explicit, scoped, visible, revocable, and checked at execution time—not merely when a task starts.

| Capability | Initial default | Required grant |
|---|---|---|
| Chat with local model | Allowed after user connects | User starts a chat |
| List selected-folder files | Denied | User selects a folder and enables read-only access |
| Read selected-folder text | Denied | Same scoped read-only grant |
| Create or edit files | Denied | Future separate capability and per-operation review |
| Delete or move files | Denied | Future separate capability and explicit confirmation |
| Screen capture | Denied | Future separate opt-in grant, with visible capture state |
| Keyboard/mouse input | Denied | Future separate opt-in grant and per-action policy |
| Shell/process execution | Denied | Not part of the initial roadmap |

The UI should show the capability, scope, current status, and a revoke control. A broad "computer access" permission is insufficient.

## First file milestone: read-only selected directory

The first file adapter should be limited to:
- A directory selected through a native Windows folder picker.
- Listing and reading supported text files only.
- A conservative configurable file-size limit.
- Canonical path checks that reject traversal and paths outside the granted directory.
- Reparse-point/symlink handling that prevents escaping the selected root.
- No write, rename, delete, execute, or upload operations.

The grant must be revocable immediately. The adapter must re-check the current grant on every operation.

## Future write workflow

Do not add file mutation until the read-only adapter and its tests are stable. When editing is introduced:
1. Prepare a proposed change without applying it.
2. Display a clear diff and target path.
3. Require explicit user approval.
4. Apply only the approved diff.
5. Keep a recoverable backup/undo record and report the result.

Deletion and execution must remain separate, higher-risk capabilities with confirmation.

## Stop and audit requirements

Before any tool can act on the desktop:
- A global stop control must cancel pending model and tool work.
- Each tool must accept cancellation tokens and enforce timeouts.
- Tool execution state must be visible.
- Record a local audit event for request, permission decision, approval, start, completion, cancellation, or failure.
- Audit records should avoid storing full file contents or sensitive chat text by default.
- A revoked permission must prevent queued work from starting.

## Agent/tool protocol

The agent coordinator should accept structured tool requests with:
- Tool name and version.
- Validated, typed arguments.
- Required permission identifier and scope.
- Cancellation token and deadline.
- Correlation ID for audit and UI status.

Unknown tools, malformed arguments, missing grants, expired grants, and stale approvals must fail closed.

## Non-goals for the current prototype

- Remote model endpoints.
- LAN-wide model server discovery.
- Autonomous shell commands.
- Unattended file modification or deletion.
- Background screen monitoring.
- Unprompted keyboard/mouse control.

## Validation milestones

1. Harden loopback HTTP behavior and add redirect regression tests (#2).
2. Add automated endpoint and response parsing tests (#3).
3. Verify permission, revocation, cancellation, and audit contracts (#5).
4. Implement selected-folder read-only access with path-boundary tests (#4).
5. Run a manual smoke test on the target Windows PC and document the actual result (#6).
