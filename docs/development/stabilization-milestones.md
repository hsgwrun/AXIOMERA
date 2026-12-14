# AXIOMERA Stabilization — Milestone Tracker

この文書は、2026-11-02に開始したStabilize / Milestone開発の継続記録。

## 方針
- 優先事項: Stabilize（既存機能の統合検証と安定化）
- 進め方: Milestone方式。各段階の完了条件を満たしてから次へ進む。
- 変更は原則ブランチ + PR + CI。安全な文書修正はmainへ直接反映可。
- CI成功とWindows実機での起動・操作確認を区別する。
- 実装済みと検証済みを混同しない。未確認項目は未確認と記録する。

## Milestone 0 — Repository inventory

### 確認済み
- Default branch: `main`。直近の確認対象HEAD: `e14e9173160f9770edae4b9729ae12f1a005964c`。
- Solution: `AXIOMERA.slnx`。Projects: `Chitose.Core`, `Axiomera.Runtime`, `Axiomera.Desktop`, `Axiomera.Desktop.Tests`。
- CI: Windows runner / .NET 10。Release build → automated tests → win-x64 self-contained publish → artifact upload。
- WPF host currently composes Core/Runtime in `MainWindow`; `App.xaml.cs` has no explicit service lifecycle wiring.
- `EmotionBackgroundService` is created and started by the WPF host; the host awaits disposal during window closing (PR #22).
- Chat path uses `AgentRuntime` and `LocalModelProviderAdapter`; selected model is resolved through a callback on each generation.
- Local endpoint parser requires absolute HTTP/HTTPS loopback URI and rejects query/fragment; HTTP handler disables automatic redirects.
- Selected-folder UI is user-confirmed and read-only; model-callable file tool is not connected.
- Memory store and approval service are instantiated by `MainWindow`; integration-level persistence behavior still requires verification.
- `ToolExecutor` exists with empty tool list and deny-by-default confirmation gate; no operational tools are registered in desktop.
- README documents voice, screen viewing, keyboard/mouse, terminal, external comms, AUTO/FAST/THINK and device integrations as not implemented/not connected.

### Documentation alignment completed in PR #15
- `docs/architecture/emotion-system.md` was updated: ordinary `ConversationResponded` events are ignored; only allow-listed sanitized important-event kinds may be enqueued.
- This was documentation-only; no runtime behavior was changed.

### GitHub housekeeping completed
- PR #7 was closed unmerged as superseded by PRs #8–#14 and the current README. Its branch/history was retained.
- Issues #3–#6 were rewritten as regression and manual-verification checklists reflecting the current implementation.

## Milestone 1 — Core / Runtime integration
- [x] Add direct local-model HTTP response regression tests for model listing, completion parsing, malformed/incomplete payloads and request model selection (PR #16).
- [ ] Verify Core → Runtime → local model provider → UI response path.
- [ ] Verify model change applies to next request.
- [ ] Verify cancellation, timeout, malformed response and endpoint failure behavior.
- [ ] Verify app close while request is active.
- [ ] Verify no concurrent request state corruption.

## Milestone 2 — Memory verification
- [x] Atomic JSONL snapshot writes, cancellation safety and preservation of pending approval candidates after storage failure (PR #17).
- [x] Serialize concurrent approve/reject operations per candidate and cover concurrent approvals (PR #17).
- [ ] Save and approve a memory candidate.
- [ ] Search and update existing memory.
- [ ] Restart app and verify JSONL persistence.
- [ ] Verify malformed/partially-written storage failure handling.
- [ ] Verify conversation prompts do not accidentally disclose unrelated memories.

## Milestone 3 — Permission / safety verification
- [x] Add ToolExecutor integration tests for deny-after-stop, active-operation cancellation, OperationCancelled audit event and metadata-only denied audit record (PR #18; CI Run #60 passed; merged).
- [x] Verify audit JSONL append and failure propagation (PR #19; CI Run #63 passed; merged).
- [x] Add Desktop-wide Emergency Stop / Resume controls and link chat/model discovery cancellation to the shared stop token (PR #20; CI Run #65 passed; merged).
- [x] Test default-deny and exact-scope enforcement (existing PermissionAndSafetyContractTests).
- [ ] Verify Emergency Stop / Resume on the target Windows PC.
- [ ] Test selected-folder grant, path boundaries, reparse points and revocation.
- [ ] Test confirmation-deny behavior.
- [x] Test emergency-stop cancellation propagation through ToolExecutor and the metadata-only audit trail.
- [x] Review audit output for absence of prompts, file content and full paths.
- [ ] Clearly distinguish foundations from UI-connected/usable tools.
- [x] Provide explicit global stop/resume controls; chat generation and model discovery share the Runtime Emergency Stop token.

## Milestone 4 — Emotion / event verification
- [x] Test event allow-list, sanitized payload behavior and rejection of ordinary ConversationResponded events (EmotionSystemTests).
- [x] Test bounded event queue, retry after evaluator/store failure, decay, persistence and reset (EmotionSystemTests and EmotionBackgroundService coverage).
- [x] Add disposal synchronization and regression test for in-flight evaluation (PR #21; CI Run #68 and main Run #69 passed; merged).
- [x] Integrate EmotionBackgroundService into WPF startup/shutdown lifecycle with external context signals disabled by default (PR #22; CI Run #70 and main Run #71 passed; merged).
- [x] Pause emotion event intake, evaluation and expression output during Emergency Stop; retain queued events and resume only after explicit user action (PR #23; CI Run #74 and main Run #75 passed; merged).
- [ ] Verify mood file creation, restart recovery and graceful shutdown on the target Windows PC.
- [ ] Verify global Emergency Stop pauses chat, model discovery, active tools and Emotion service; verify explicit Resume restores them.

## Milestone 5 — Windows desktop end-to-end
- [ ] Launch on target Windows PC.
- [ ] Connect to configured local OpenAI-compatible endpoint.
- [ ] Send/receive conversation; switch model; stop generation.
- [ ] Test folder grant/revoke and app close.
- [ ] Test restart settings and memory restoration.
- [ ] Test prolonged use and error recovery.

## Milestone 6 — Stabilization exit gate
- [ ] Release build passes.
- [ ] All automated tests pass.
- [ ] Windows x64 publish succeeds.
- [ ] Manual target-PC smoke test is recorded.
- [ ] Remaining limitations and next steps are synchronized across README/docs.

## Session log

### 2026-11-02 — Continued stabilization (after reconnection)
- PR #23 merged as `e14e9173160f9770edae4b9729ae12f1a005964c` after corrected CI Run #74 passed build, all 53 automated tests, win-x64 publish and artifact upload. Main Run #75 also passed all steps and uploaded the Windows artifact.
- Confirmed PRs #19–#22 merged to main.
- PR #19 audit JSONL append/failure tests passed in Run #63.
- PR #20 desktop-wide Emergency Stop UI passed Run #65 and main Run #67.
- PR #21 EmotionBackgroundService disposal synchronization passed Run #68 and main Run #69.
- PR #22 WPF Emotion lifecycle integration passed Run #70 and main Run #71.
- No manual Windows runtime verification was performed; target-PC launch, chat, stop/resume, file grant/revoke and close/relaunch remain required.
- External environmental context sources remain disabled; only local calendar context is used by the Emotion service.
- Emergency Stop now pauses the Emotion service; queued sanitized events received before pause are retained and evaluated after explicit Resume.

### 2026-11-02 — Initial inventory
- Inspected main README, solution, CI workflow, project files, core/runtime design, emotion design, WPF `App.xaml.cs`, `MainWindow.xaml.cs`, `LocalModelClient.cs`, `LocalEndpointParser.cs`, and `EmotionBackgroundService.cs`.
- Confirmed latest README commit and prior merged PRs #8–#14.
- Confirmed CI workflow definition. PR #15 run #47 passed. PR #15's latest run #49 passed Release build, automated tests, Windows x64 publish and artifact upload. PR #16 run #48 exposed two incorrect exact-exception expectations in the new tests; these were corrected to accept `JsonReaderException` via `ThrowsAnyAsync<JsonException>`. The corrected PR #16 run #50 is pending at the time of this update.
- No Windows desktop runtime test was performed in this session.
- The UI Stop button cancels only the active chat request; `EmergencyStopController` is currently wired to `ToolExecutor`, but the desktop UI has no dedicated global emergency-stop control.
- Emotion service is now wired into WPF lifecycle. Next open integration gap: background Emotion work should observe the shared Emergency Stop state, with a clearly defined pause/resume behavior.
- The emotion-system architecture page has been corrected to match the current event allow-list behavior.
- Added PR #16 with direct LocalModelClient response tests for model-list parsing, valid completion parsing, malformed/incomplete payload rejection and request-model payload verification.
- PR #15 merged to main via squash commit `4baff3c0af37feda3a1a4311df050038db4a528d` after its latest relevant Windows CI run succeeded. PR #16 is not merged pending corrected CI result.

### 2026-11-04 — Issue #24 implementation foundation and CI repair
- Created feature branch `feat/issue-24-local-models-diagnostics-renderer` from main and opened PR #26.
- Initial Git tree construction omitted `base_tree_sha`, causing the first PR diff to incorrectly show repository files as deletions. This was identified before merge; main was not modified.
- Rebuilt the feature tree on top of the main tree. Verified with GitHub compare: 0 deleted files; 5 new files and one changed file (AppSettings.cs). PR #26 currently reports 6 changed files, 303 additions and 0 deletions.
- Updated CI pull_request branch filter to all target branches so the feature PR is validated.
- GitHub Actions Run #80 for head `05d36bb25cfcb6d538f497ec4461a8d7708349a6` passed Release build, automated tests, win-x64 publish and artifact upload.
- Artifact `AXIOMERA-win-x64`: 60,624,001 bytes; artifact ID `13324913611`; expires 2026-11-11.
- Added AppSettings favorite-ID normalization, AtomicSettingsStore, ModelDiagnostics classification/safe report, CharacterPresentation / ICharacterRenderer / PlaceholderCharacterRenderer, focused tests and renderer boundary docs.
- Important: PR #26 is a foundation slice, not the full Issue #24 implementation. WPF profile/diagnostics UI wiring, dynamic endpoint client replacement, manual model ID entry, and host renderer state integration remain outstanding.
- No manual Windows runtime test was performed. Existing Issues #3–#6 remain open as verification checklists.
- PR #25 remains a separate documentation-only handoff PR; it was not changed or merged in this session.

### 2026-11-04 — Issue #24 WPF integration and pre-handoff verification
- PR #27 on feat/issue-24-wpf-settings-integration adds WPF endpoint/model settings UI, manually editable model IDs, preferred model presets, model favorites, atomic settings persistence, connection diagnostics and safe report copy.
- Added an explicit model-list refresh action. Editing the endpoint invalidates the previously connected client and requires a fresh loopback-validated connection.
- Captured the selected model ID at request start so an in-flight request cannot silently switch models if the editable selection changes.
- Added safe model-not-found classification for HTTP 404 and OpenAI-compatible HTTP 400 error envelopes. Raw server error bodies are not surfaced in exception messages or diagnostics reports.
- Connected the WPF host to the renderer-neutral placeholder presentation contract for Idle, Thinking, Speaking, Error and Paused lifecycle states. Listening and Notification remain supported by the renderer contract but are not yet driven by voice or notification subsystems.
- Added tests for model-not-found responses, error-body redaction, caller cancellation, per-request model selection and all seven renderer presentation states.
- Static XAML event-handler check: all declared event handlers have matching methods. Atomic settings store is used; legacy direct File.WriteAllText settings persistence was removed.
- CI Run #84 passed Release build, automated tests, win-x64 self-contained publish and artifact upload for the initial WPF integration commit.
- CI Run #104 passed Release build, all 73 automated tests, win-x64 self-contained publish and artifact upload. Artifact `AXIOMERA-win-x64`: 60,634,140 bytes; artifact ID `13329906246`; expires 2026-11-11. Run URL: https://github.com/hsgwrun/AXIOMERA/actions/runs/41842044521.
- No manual target-Windows runtime verification has been performed. Target-PC smoke tests remain deliberately unchecked and are the next user-facing gate. Live2D/Cubism rendering, TTS/STT and lip-sync remain unimplemented.


### 2026-11-04 — Issue #28 character-only desktop UI direction
- User selected the character-centered UI direction: AXIOMERA's primary window should behave like Desktop Mate, showing only 千歳冬音 as a persistent desktop character.
- NERV/MAGI-style command-center UI is explicitly reserved for a separate project after AXIOMERA is complete.
- PR #29 (`feat/issue-28-desktop-character-shell`) replaces the chat-first MainWindow with a transparent, borderless character host and moves conversation/settings into a secondary window.
- Added drag-to-position, double-click to open conversation and a right-click context menu.
- Current character visual is a temporary WPF vector placeholder. Live2D Cubism SDK and a model asset are not integrated; SDK runtime, redistribution/licensing and asset requirements must be verified before claiming Live2D support.
- Settings persistence hardening in PR #29 saves endpoint/model values on field focus loss and flushes settings before shutdown activates Emergency Stop. User-reported restart failure still requires Windows runtime reproduction and regression confirmation.
- Static XAML handler check passed for both windows. GitHub Actions Run #110 is pending/in progress at time of this note. No local Windows build or manual runtime test is claimed.

### 2026-11-21 — README integration and verification pass
- Rewrote README.md on `feat/issue-28-desktop-character-shell` as the single accurate description of the branch: merged stabilization work (PRs #17-#23), the open PR stack (#26 foundations, #27 WPF wiring, #29 character shell), current blockers (artifact storage quota, PR stack merge ordering, outstanding target-PC restart test), and a reordered next-steps list. Commit `c2c3a261`.
- Linux-side verification of the Windows-independent assemblies: reconstructed `Chitose.Core` and `Axiomera.Runtime` from the branch head and built them with the .NET 10 SDK (Release, 0 warnings / 0 errors). A standalone smoke harness exercised the event bus, JSONL memory store round-trip and validation, approval gating, ToolExecutor deny/confirm/emergency-stop paths, the full emotion lifecycle (start → evaluate → pause → resume → dispose, mood file persisted), AgentRuntime orchestration with a stub LLM, and proactive proposal decisions — 17/17 checks passed.
- The docs-only push triggered CI Run #44905951524, which reported failure after ~94 seconds. Job logs could not be retrieved with the available tooling; the fast failure on a docs-only change points to infrastructure (note: Run #113 already failed its artifact upload step because the GitHub Actions artifact storage quota was hit). Confirm the failure cause on the run page; if it is the quota, delete old artifacts or shorten retention before the next CI attempt, as recorded in the Issue #28 handoff.
- Attempted to add the stack branches to the CI `pull_request` filter, but the workflow file is not writable with the current token scope (403). PR #29's base branch is already in the filter, so its CI triggers; only future stacked PRs against new branch names would need the filter updated.
