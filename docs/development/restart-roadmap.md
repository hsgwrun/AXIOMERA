# AXIOMERA restart roadmap
Updated: 2026-12-18.

## Decisions
- Continue on a dedicated restart branch.
- MMD-first presentation using existing user-selected models and motions.
- No original character. 千歳冬音 is retired.
- Existing speech software is connected through replaceable TTS/STT providers.
- WPF desktop with opaque surfaces.
- Implement feature groups first, then run the consolidated bug/regression pass.

## Workstreams
1. Identity migration: remove persona-specific names, namespaces, storage paths and prompts.
2. MMD: lifecycle, PMX/PMD loading, VMD playback, morph mapping, camera/animation state, reconnect, Saba-side bridge.
3. Voice: provider settings, TTS, STT, push-to-talk, playback, cancellation and subtitle sync.
4. Agent: model discovery, endpoint validation, streaming, cancellation, sessions and context-safe history.
5. Memory: user-approved persistence, search, edit/delete and import/export.
6. PC actions: allow-listed Runtime capabilities, exact-scope permissions, confirmation, audit and cancellation. No unrestricted shell.
7. Desktop UI: opaque modern layout, settings, character/voice status, permission center, audit and emergency stop.
8. Packaging: Windows x64 publish, first-run setup, local data paths, logs, recovery and uninstall.
9. Quality gate: unit/integration tests, CI, Windows manual test and regression.

## Verification
Do not mark a workstream complete based only on interfaces or documentation. Record commit, test command, result and manual Windows checks. Do not merge to main before review and CI.
