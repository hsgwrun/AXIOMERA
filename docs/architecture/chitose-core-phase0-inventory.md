# Phase 0 — Chitose Core / AXIOMERA 現状棚卸し

**調査日:** 2026-11-01  
**対象:** Mio ソースアーカイブ `DesktopAssistant-AgentCore-v0.1`、AXIOMERA の累積実装ブランチ `codex/selected-folder-ui`  
**目的:** 千歳冬音を主体とする独立AIコアと、その実行基盤AXIOMERAの責務を分離し、既存機能を失わずに統合するための基準を作る。

## 1. 最上位のプロダクト定義

- **千歳冬音 (Chitose Core):** 主体となるAI。人格、記憶、判断、計画、LLMの利用、自発的な状況確認と提案を担う。
- **AXIOMERA:** 千歳冬音が利用する身体・実行基盤。PCやデバイスとの接続、Tool実行、権限、監査、イベント、緊急停止、UI・音声・キャラクター表示を担う。
- **両者の接続:** 明示的なAPI/契約を介する。千歳冬音の人格・記憶はAXIOMERAのUIや実装から独立させ、AXIOMERAの交換・更新で失われないようにする。
- **LLM:** 当初は既存LLMをアダプター経由で利用し、将来は独自モデルへ差し替え可能な構造を目指す。初期段階で独自基盤モデルの学習を必須にしない。

## 2. リポジトリ状態と基準点

### 2.1 GitHubの状態

- リポジトリ: `hsgwrun/AXIOMERA`（private）
- default branch: `main`
- 調査時点の `main` は初期READMEと.gitignoreが中心で、アプリ実装はまだ取り込まれていない。
- 実装はDraft PRの積み上げブランチにある。主要な累積ブランチは `codex/selected-folder-ui`（PR #11のhead、commit `0a20780c2e7e6d9701fcb93d98c2f68689fccef5`）。
- PR #11 → #10 → #9 → #8 → #1 の順にベースが連なる。PR #7はmain向けの別系統のドキュメント変更。
- したがって、Phase 0以降の設計・作業は累積ブランチを基準にし、`main`への直接変更やPRのマージは行わない。

### 2.2 AXIOMERAの技術基盤

- Windowsデスクトップアプリ、WPF、.NET 10 Windows。
- Solution: `AXIOMERA.slnx`
- アプリ: `src/Axiomera.Desktop`
- テスト: `tests/Axiomera.Desktop.Tests`
- CI: Windows runnerでRelease build、automated tests、win-x64 self-contained publish。
- PR #11 headのCIについて、直近の記録ではbuild・19 tests・publishが成功。これはCI上の検証であり、すべての実機操作が検証済みという意味ではない。
- READMEのモデル接続はOpenAI互換ローカルHTTP endpointを使用し、既定値は `http://127.0.0.1:1234/v1`。Ollama固有APIを直接呼ぶMioの実装とは接続方式が異なる。

## 3. AXIOMERAの現状インベントリ

| 領域 | 現在の実装 | 状態・制約 |
|---|---|---|
| Desktop UI | WPFのMainWindow、チャット、モデル選択 | 画面・入力操作Toolは未接続 |
| LLM接続 | `LocalModelClient`、OpenAI互換API | loopback前提、HTTP redirectを無効化。モデル一覧・チャット応答が中心 |
| 設定 | `AppSettings` | endpointとmodelが中心 |
| Permission | `PermissionService` | default-deny、PermissionKindと完全一致scopeのin-memory grant |
| Audit | `AuditLog` / `JsonLinesAuditSink` | prompt・ファイル内容・フルパスを含めないmetadata-only JSONL |
| Emergency Stop | `EmergencyStopController` | CancellationTokenSourceで稼働中処理をキャンセルできる基礎 |
| Folder access | `SelectedFolderReader` | ユーザー指定フォルダ直下の許可拡張子テキストをread-onlyで閲覧。最大1MiB、reparse point拒否、操作ごとにgrant確認 |
| Tool system | 未実装 | 汎用Tool契約、登録、実行仲介はまだない |
| Event system | 未実装 | システム横断Event Busはまだない |
| Memory | 未実装 | 長期記憶の保存・検索はまだない |
| Chitose persona/core | 未実装 | 千歳冬音の人格・判断・計画を担う独立コアはまだない |
| Proactive | 未実装 | 継続的な状況確認・提案の仕組みはまだない |
| Voice / Character | 将来領域 | 現在の実装ブランチでは千歳Coreと結び付いた完成機能ではない |

### 3.1 現在のテスト範囲

- `LocalModelClientSecurityTests`: ローカルendpointと応答処理のセキュリティ関連。
- `PermissionAndSafetyContractTests`: default-deny、scope、revoke、emergency stop、metadata-only audit。
- `SelectedFolderReaderTests`: 指定フォルダのread-onlyアクセス境界。
- テストは契約の回帰防止に役立つが、実際のWPF UI操作・全デバイス連携・千歳Coreの振る舞いを検証するものではない。

## 4. Mio v0.1の現状インベントリ

対象ZIP: `DesktopAssistant-AgentCore-v0.1(1).zip`

### 4.1 技術基盤

- WPF / .NET 10 Windows。
- README記載の標準モデルは `gpt-oss:20b`。環境変数 `MIO_OLLAMA_MODEL` で変更可能。
- Ollama native APIを利用する `OllamaLLMService`。
- 常駐キャラクターUI、チャット、設定、キャラクター選択が存在。
- ZIPには `bin/` と `obj/`、生成物、startup-error logも含まれている。移行対象はソースと必要なアセット・設定に限定し、コンパイル生成物は持ち込まない。

### 4.2 主なソースと責務

| Mioファイル / 型 | 現在の役割 | 統合時の扱い |
|---|---|---|
| `AgentCore.cs` / `AgentCore` | 会話処理、モード選択、TaskRouter、memory検索、prompt構築、LLM呼び出し | 千歳Coreの完成品とはみなさず、処理フローと契約を参考に再設計 |
| `ConversationSession.cs` | スレッド、会話状態、キャラクター状態、記憶候補承認 | UIセッションとCore会話コンテキストの責務を分けて再利用 |
| `MemoryStore.cs` / `JsonlMemoryStore` | JSONL記憶の保存、更新、検索 | 初期永続化実装として再利用候補。スキーマとCore側インターフェースを先に定義 |
| `MemoryCandidateExtractor.cs` | 会話から記憶候補を抽出 | 候補提示・承認の考え方を継承。自動保存はしない |
| `OllamaLLMService.cs` | Ollama chat API、thinking処理、応答解析 | LLM Adapterの実装参考。AXIOMERAのOpenAI互換クライアントと統合する共通契約が必要 |
| `OllamaModelSettings.cs` | モデル・接続設定 | モデル名を固定せず設定/Providerへ分離 |
| `AssistantFactory.cs` | 各サービスの生成・依存関係の組み立て | Composition Root/DIの参考 |
| `Configuration/AppConfiguration.cs` | Personality、Appearance、Permissions設定 | 人格設定をCore側へ、見た目と権限設定をAXIOMERA側へ分割 |
| `Character/CharacterControl` | キャラクター描画と状態表示 | AXIOMERA Presentation層。人格エンジンと分離 |
| `PermissionService`（AgentCore内） | chat許可とレベルの簡易確認 | 現行AXIOMERA PermissionServiceに置換。迂回・二重実装を作らない |

### 4.3 Mio側の制約・注意

- MioのAgentCoreはアシスタント応答のオーケストレーションであり、独立した主体としての千歳Core（記憶・判断・計画・自発性を含む）そのものではない。
- TaskRouterやプロンプトにモデル固有の前提があるため、モデル交換可能な契約に置き換える。
- MioのPermissionServiceはAXIOMERA側のgrant/audit/emergency-stop機構より単純。権限の正本はAXIOMERA側に置く。
- ConversationSessionのUI状態とCoreの長期状態を同じオブジェクトに閉じ込めない。
- キャラクター表示（CharacterControl）と人格（Personality）は別概念として扱う。

## 5. 統合マッピング案

| 機能 | 正式な配置先 | Mioから | AXIOMERAから |
|---|---|---|---|
| 人格・自己設定 | Chitose.Core | PersonalityPrompt / configの考え方 | ほぼ新規 |
| 会話コンテキスト | Chitose.Core | ConversationSessionの一部 | ChatMessageの形式を参考 |
| 長期記憶の契約・検索 | Chitose.Core | IMemoryStore / JsonlMemoryStore | 新規 |
| 記憶永続化アダプター | Chitose.Infrastructure等 | JSONL実装を移植・改良 | AppData配置・監査との整合 |
| 判断・計画 | Chitose.Core | AgentCore / TaskRouterの処理フローを参考 | 新規 |
| LLM契約・Provider選択 | Chitose.Coreの抽象 + Adapter | ILLMService / Ollama実装 | LocalModelClientをProvider実装として整理 |
| Tool契約・実行 | AXIOMERA.Runtime | 新規 | 新規 |
| 権限・監査・停止 | AXIOMERA.Runtime | 移植しない | 現行PermissionService / AuditLog / EmergencyStopControllerを発展 |
| Event Bus | AXIOMERA.Runtime | AgentEventの概念を参考 | 新規 |
| Proactive提案 | Chitose.Coreが判断、AXIOMERA.Runtimeがイベント供給・実行制御 | 新規 | Event基盤と連携 |
| WPF・CharacterControl | AXIOMERA.Desktop | CharacterControlを参考移植 | 現行UIを維持・拡張 |
| Voice / Device adapters | AXIOMERA adapters | 将来の参考 | 新規 |

## 6. 目標アーキテクチャ案

```text
Chitose.Core
  ├─ Persona / Identity
  ├─ Conversation & Context
  ├─ Memory Contracts
  ├─ Decision / Planning
  ├─ Proactive Policy
  └─ LLM Contracts
          │
          │ typed request / result / proposal
          ▼
AXIOMERA.Runtime
  ├─ Agent Runtime / Orchestration
  ├─ Tool Registry & Executor
  ├─ Permission Service (default deny)
  ├─ Confirmation Gate
  ├─ Audit Sink
  ├─ Event Bus
  ├─ Cancellation / Emergency Stop
  └─ Device & OS Adapters
          │
          ▼
AXIOMERA.Desktop
  ├─ WPF Shell
  ├─ Chat / Status / Settings
  ├─ Character Presentation
  └─ User Approval / Stop UI
```

**重要:** 千歳Coreは実行権限を直接持たない。操作要求は必ずAXIOMERA.Runtimeへ渡し、Runtimeが権限・scope・確認・停止状態を検証してからToolを実行する。LLMへWindows管理者権限を与えない。

## 7. Phase 1〜4の実装順

1. **Phase 1 — Core Foundation:** Chitose.Coreプロジェクト、人格/会話/LLM契約、Provider Adapter、設定境界。UIからLLMへの直接依存をなくす。
2. **Phase 2 — Memory Foundation:** 記憶スキーマ、保存・検索・更新・重複処理、候補提示とユーザー承認。Mio JSONLの移行テストを用意。
3. **Phase 3 — Permission & Tool Foundation:** Tool契約、登録・実行器、default-deny権限、scope、確認ゲート、監査、緊急停止。既存Folder Readerを最初のTool Adapterとして接続するが、初期はread-onlyを維持。
4. **Phase 4 — Event & Proactive Foundation:** Event Bus、イベント購読、提案キュー、ユーザー通知、実行要求の権限ゲート。最初は提案のみで、無確認の高リスク操作を許可しない。

Phase 5以降（Voice、Character/Live2D、外部デバイス）は、上記の契約を利用する追加層として扱う。

## 8. 開発・安全ルール

- 動作中の既存機能を理由なく削除しない。
- Core、Runtime、UI、Provider、Device Adapterの責務を分離する。
- 新しい機能は既存のRuntime/Permission/Event契約を通す。権限チェックの迂回を禁止。
- ファイル削除、外部通信、コマンド実行などは明示確認を必須とする。
- 緊急停止は進行中処理のCancellationTokenへ伝播させる。停止解除はユーザー操作に限定する。
- 変更はfeature branchとDraft PRで管理し、`main`へ直接pushしない。
- 「完了」はbuild、automated tests、起動・実行時検証を区別して報告する。
- 変更ファイルと検証結果をPRに記録する。

## 9. Phase 0の結論

Mioから継承する価値が高いのは、会話フロー、LLM抽象化の考え方、記憶候補の承認、JSONL記憶、CharacterControlの分離である。一方、MioのAgentCoreを千歳Coreとしてそのまま採用することはしない。

AXIOMERA側で継承・発展させる中心は、default-deny Permission、scope付きgrant、metadata-only audit、Emergency Stop、SelectedFolderReaderである。

次はこの棚卸しを基準に、Phase 1〜4のプロジェクト境界とインターフェース契約を設計し、段階的に実装する。既存の累積PRは保持し、統合のために破壊的な整理やPRマージは行わない。
