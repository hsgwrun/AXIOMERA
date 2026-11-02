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
- Default branch: `main`。直近の確認対象HEAD: `7cfa35050c3f722b3b0225430433dab7bb9d6d6b`。
- Solution: `AXIOMERA.slnx`。Projects: `Chitose.Core`, `Axiomera.Runtime`, `Axiomera.Desktop`, `Axiomera.Desktop.Tests`。
- CI: Windows runner / .NET 10。Release build → automated tests → win-x64 self-contained publish → artifact upload。
- WPF host currently composes Core/Runtime in `MainWindow`; `App.xaml.cs` has no explicit service lifecycle wiring.
- `EmotionBackgroundService` exists in Runtime but is not created, started, or disposed by the WPF host.
- Chat path uses `AgentRuntime` and `LocalModelProviderAdapter`; selected model is resolved through a callback on each generation.
- Local endpoint parser requires absolute HTTP/HTTPS loopback URI and rejects query/fragment; HTTP handler disables automatic redirects.
- Selected-folder UI is user-confirmed and read-only; model-callable file tool is not connected.
- Memory store and approval service are instantiated by `MainWindow`; integration-level persistence behavior still requires verification.
- `ToolExecutor` exists with empty tool list and deny-by-default confirmation gate; no operational tools are registered in desktop.
- README documents voice, screen viewing, keyboard/mouse, terminal, external comms, AUTO/FAST/THINK and device integrations as not implemented/not connected.

### Known documentation discrepancy
- `docs/architecture/emotion-system.md` currently describes response events as a placeholder with a small positive adjustment.
- Actual `EmotionBackgroundService.OnRuntimeEventAsync` only accepts `ImportantEventOccurred` and allow-listed `kind` values; ordinary `ConversationResponded` events are ignored.
- Update the architecture document to match the implementation in a separate documentation change.

### GitHub housekeeping findings
- PR #7 is an old open Draft whose documentation scope is superseded by merged PRs #8–#14 and current README. Close as superseded after recording this rationale.
- Open Issues #3–#6 are stale historical tasks. Their original requirements are partly implemented; convert them into current verification/remaining-work checklists rather than assuming the old acceptance criteria are still pending unchanged.

## Milestone 1 — Core / Runtime integration
- [ ] Verify Core → Runtime → local model provider → UI response path.
- [ ] Verify model change applies to next request.
- [ ] Verify cancellation, timeout, malformed response and endpoint failure behavior.
- [ ] Verify app close while request is active.
- [ ] Verify no concurrent request state corruption.

## Milestone 2 — Memory verification
- [ ] Save and approve a memory candidate.
- [ ] Search and update existing memory.
- [ ] Restart app and verify JSONL persistence.
- [ ] Verify malformed/partially-written storage failure handling.
- [ ] Verify conversation prompts do not accidentally disclose unrelated memories.

## Milestone 3 — Permission / safety verification
- [ ] Test default-deny and exact-scope enforcement.
- [ ] Test selected-folder grant, path boundaries, reparse points and revocation.
- [ ] Test confirmation-deny behavior.
- [ ] Test emergency-stop cancellation propagation.
- [ ] Review audit output for absence of prompts, file content and full paths.
- [ ] Clearly distinguish foundations from UI-connected/usable tools.

## Milestone 4 — Emotion / event verification
- [ ] Test event allow-list and sanitized payload behavior.
- [ ] Test bounded event queue and retry after evaluator/store failure.
- [ ] Test decay, persistence, reset and restart recovery.
- [ ] Decide and implement explicit WPF lifecycle ownership before enabling the service.
- [ ] Correct emotion architecture document's obsolete response-event description.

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

### 2026-11-02 — Initial inventory
- Inspected main README, solution, CI workflow, project files, core/runtime design, emotion design, WPF `App.xaml.cs`, `MainWindow.xaml.cs`, `LocalModelClient.cs`, `LocalEndpointParser.cs`, and `EmotionBackgroundService.cs`.
- Confirmed latest README commit and prior merged PRs #8–#14.
- Confirmed CI workflow definition; latest historical CI summaries from PR #14 report Release build, tests, publish and artifact upload succeeded. No new CI run has yet been triggered for this tracker.
- No Windows desktop runtime test was performed in this session.
- Main open technical integration gap: emotion service is not wired into WPF lifecycle.
- Main document inconsistency: emotion-system design page still states response event changes mood, while implementation ignores ordinary response events.
- Next action: documentation alignment and repository issue/PR housekeeping, followed by focused tests and Windows manual smoke test.