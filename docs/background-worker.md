# バックグラウンドワーカー共通基盤（BackgroundWorker）

バックグラウンド処理の仕組みを段階的に共通化するための設計メモです。

## 方針

- 1 本のキューにまとめるのではなく、**レーン（処理の種類）ごとに別のワーカー** を持つ。
- 各レーンは共通の `BackgroundWorker<TItem>` を使い、起動・並行数・重複排除・件数管理・キャンセル・エラーログを統一する。

## BackgroundWorker&lt;TItem&gt;

`MediaDeck.Core/Services/BackgroundWorkers/`

| 機能 | 内容 |
| --- | --- |
| キュー | `Channel<T>`（上限なし）。読み取り待ちで起動するため、旧実装の `ThrottleFirst` による起動漏れが起きない |
| 並行数 | `MaxConcurrency`（既定 1 = 投入順に 1 件ずつ）。2 以上では順序は保証しない |
| 重複排除 | `DeduplicatePendingItems` / `ItemComparer`。処理待ちの同一項目は無視、処理中の項目と同じものは再投入として受け付ける |
| 件数 | `TargetCount` / `CompletedCount`。未処理 0 の状態から投入されると 0 から数え直す |
| キャンセル | `Cancel()`：処理待ちを破棄し、処理中の項目のトークンをキャンセル、件数を 0 に戻す。キャンセル後も新しい投入は処理される |
| エラー | 1 件の例外はワーカーがログ出力して次へ進む |
| 後始末 | `OnItemFinished`：処理完了・失敗・キャンセル破棄のいずれでも 1 回呼ばれる |
| バッチ後処理 | `OnIdleAsync`：未処理が 0 になったとき（キャンセル時を除く）に呼ばれる |

型に依存しない操作は `IBackgroundWorker`（`Name` / 件数 / `IsIdle` / `Cancel()`）で扱える。

## 移行状況

| ステップ | 内容 | 状況 |
| --- | --- | --- |
| 1 | 基盤作成、`FileRegistrar` と PreHash / FullHash キューを置き換え | 実装済み |
| 2 | すべてのワーカーを `BackgroundTasksModel` 経由でステータスバーに表示 | 未着手 |
| 3 | ファイル状態更新・メタデータ更新を基盤へ移行、DB 書き込みを `DatabaseWriteCoordinator` に統一 | 未着手 |
| 4 | 優先度・並行数の調整 | 未着手 |

### ステップ 1 での挙動の変化

- `FileRegistrar`：同じパス（大文字小文字は区別しない）が処理待ちにある間の重複投入は無視する。登録順（ファイル → フォルダーグループ）は従来どおり投入順で保たれる（並行数 1）。
- PreHash / FullHash：処理待ちの同一 ID の重複投入は無視する。
- PreHash / FullHash の件数は、キューが空になった後の新しい投入で 0 から数え直す（従来は加算のみ）。
- `CheckAndEnqueueFullHashUpdatesAsync` は「PreHash が処理待ち・処理中でない」場合のみ実行する（従来は処理待ちキューが空かどうかのみで判定）。処理中の場合は PreHash キューが空になった時点で同じチェックが行われる。
- `IFileHashUpdatorService.HashUpdateQueue` / `FullHashUpdateQueue` と `FileRegistrar.RegistrationQueue` / `TryDequeue` は削除した。
