# Issue #28 設定・お気に入り永続化 — 引き継ぎメモ

最終更新: 2026-11-18（Marie / Muse が作業）
対象ブランチ: `feat/issue-28-desktop-character-shell`（PR #29、Draft）
注意: PR #29 のベースは `main` ではなく `feat/issue-24-wpf-settings-integration` です。このブランチだけを main へ直接マージしないでください。マージ順序は PR #25〜#29 の依存関係を確認してから決めてください。

## やったこと（2026-11-18）

1. Issue #28 を調査し、main の不具合の原因を特定した。
   - main の `SaveSettings()` は接続成功時とメッセージ送信完了時にしか呼ばれない。入力欄の編集・フォーカス離脱・ウィンドウ終了・Emergency Stop のいずれでも保存されない。
   - main の復元は Endpoint のみで、Model は画面に復元されない。お気に入り（FavoriteModels）機能自体が main に存在しない。
   - 保存先は `%LocalAppData%/AXIOMERA/settings.json`。
2. PR #29 ブランチに既に入っていた対策を確認した。
   - `AtomicSettingsStore` による一時ファイル + `File.Move` の原子的な保存、`AppSettings.Normalize()`、`FavoriteModels` の保存/復元、Endpoint/Model 入力欄の LostFocus 保存、終了時（Closing）の保存フラッシュ。
   - この時点の CI（Run #110）は成功していた。
3. 残っていた穴を修正した（コミット `a77ae3b` "fix: persist settings across emergency stop shutdown"、対象は `src/Axiomera.Desktop/ConversationWindow.xaml.cs` のみ）。
   - 問題: `SaveSettingsAsync()` が Emergency Stop のトークンで保存するため、Emergency Stop を押した後にウィンドウを閉じると、Closing の保存フラッシュがキャンセルされ、無言で設定が失われた。StopButton_Click 自体にも保存がなかった。
   - 修正: (1) `SaveSettingsAsync(CancellationToken? cancellationToken = null)` とし、渡されたトークンを使うようにした（パラメータなし呼び出しは従来通り Emergency Stop トークン）。(2) Closing のフラッシュは `SaveSettingsAsync(CancellationToken.None)` で呼ぶ。これはローカル設定ファイルへの書き込みのみであり、外部通信やツール実行ではないため、Emergency Stop 後でも意図的に完了させる。(3) StopButton_Click で `_emergencyStop.Stop()` の前に `await SaveSettingsAsync();` を追加した。

## 検証状況

- CI Run #113（コミット a77ae3b、2026-11-18）: Build 成功、自動テスト成功、Publish Windows app 成功。
- ただし最後の "Upload Windows app" が失敗し、CI 全体は failed 表示。これはコードの問題ではなく、GitHub Actions のアーティファクト保存容量上限（"Artifact storage quota has been hit"）のため。
- 実機（Windows PC）での再起動テストは未実施。次に必要なことの 1 を参照。

## 次に必要なこと

1. 実機再起動テスト（最優先、May が後日実施予定）: このブランチを Windows PC で起動し、Endpoint / Model / お気に入りを変更 → Emergency Stop を押す → アプリを終了 → 再起動して、設定とお気に入りが保持されているか確認する。結果を Issue #28 に記録し、保持されていれば #28 の永続化部分は完了としてよい。
2. GitHub Actions のアーティファクト容量の解消: 古いアーティファクトを削除するか保持期間を見直し、CI を再実行して Upload まで成功することを確認する。
3. PR スタックの整理: PR #25〜#29（すべて Draft）の依存関係とマージ順序を決める。PR #29 は Issue #24 系ブランチの上に乗っている。
4. 設定まわりの自動テスト追加の検討: 現在、Settings を名前に含むテストファイルはない。`AtomicSettingsStore` の保存/読み込みラウンドトリップと `AppSettings.Normalize()` のテストがあると、永続化の回帰を防げる。
5. #28 のもう一つの範囲（UI刷新）: PR #29 のキャラクター専用シェルは仮の WPF ベクター表示であり、Live2D Cubism SDK / モデルデータは未統合。プレースホルダーを Live2D 完成版として扱わないこと。詳細は `docs/ui/desktop-character-experience.md`。

## 維持すべき安全境界

- Runtime/Core 分離、loopback-only 接続、default-deny 権限、監査、Emergency Stop、キャンセル、読み取り専用フォルダ許可を維持する。
- UI 刷新や永続化対応に伴い、画面キャプチャ、キー/マウス操作、任意プロセス実行、AI 発の外部通信を新たに追加しない。
