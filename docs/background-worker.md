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
`IBackgroundWorker` は `MediaDeck.Composition/Interfaces/Services/` に置き、Core 以外（`IFileHashUpdatorService` など Composition のインターフェース）からも公開できるようにしている。

## ステータスバー表示

`BackgroundTasksModel.TaskItems` に並べた項目がステータスバーのバックグラウンドタスク一覧に表示される。
ワーカーを使うレーンは `BackgroundTaskStatusItemModel.FromWorker(表示名, ワーカー, 再実行処理)` で項目を作る。

- 件数はワーカーの `CompletedCount` / `TargetCount` をそのまま表示する。
- キャンセルはワーカーの `Cancel()` を呼ぶ。
- 再実行処理は省略できる（`null`）。省略した項目は再実行ボタンを表示しない。

| 表示順 | 項目 | 元 | 再実行 |
| --- | --- | --- | --- |
| 1 | ファイル状態を更新 | `FileStatusUpdatorService`（ステップ 3 で移行） | あり |
| 2 | ファイルを登録 | `FileRegistrar.Worker` | なし |
| 3 | ファイルハッシュを更新 | `IFileHashUpdatorService.PreHashWorker` | あり（PreHash 未計算の全件を投入） |
| 4 | フルハッシュを更新 | `IFileHashUpdatorService.FullHashWorker` | あり（PreHash 重複を検出して投入） |
| 5 | メタデータを更新 | `MediaItemMetadataUpdatorService`（ステップ 3 で移行） | あり |

## 移行状況

| ステップ | 内容 | 状況 |
| --- | --- | --- |
| 1 | 基盤作成、`FileRegistrar` と PreHash / FullHash キューを置き換え | 実装済み |
| 2 | すべてのワーカーを `BackgroundTasksModel` 経由でステータスバーに表示 | 実装済み |
| 3 | ファイル状態更新・メタデータ更新を基盤へ移行、DB 書き込みを `DatabaseWriteCoordinator` に統一 | 未着手 |
| 4 | 優先度・並行数の調整 | 未着手 |

### ステップ 1 での挙動の変化

- `FileRegistrar`：同じパス（大文字小文字は区別しない）が処理待ちにある間の重複投入は無視する。登録順（ファイル → フォルダーグループ）は従来どおり投入順で保たれる（並行数 1）。
- PreHash / FullHash：処理待ちの同一 ID の重複投入は無視する。
- PreHash / FullHash の件数は、キューが空になった後の新しい投入で 0 から数え直す（従来は加算のみ）。
- `CheckAndEnqueueFullHashUpdatesAsync` は「PreHash が処理待ち・処理中でない」場合のみ実行する（従来は処理待ちキューが空かどうかのみで判定）。処理中の場合は PreHash キューが空になった時点で同じチェックが行われる。
- `IFileHashUpdatorService.HashUpdateQueue` / `FullHashUpdateQueue` と `FileRegistrar.RegistrationQueue` / `TryDequeue` は削除した。

### ステップ 2 での挙動の変化

- ステータスバーのバックグラウンドタスク一覧に「ファイルを登録」が追加された。フォルダー走査やファイル監視で登録待ちになったファイルの件数が表示される。
- 「ファイルを登録」のキャンセルボタンで、登録待ちのファイルを破棄できる（処理中の 1 件にはキャンセルを通知する）。破棄したファイルの分、フォルダーの残り件数・走査中表示も更新される。
- 「ファイルを登録」には再実行ボタンを表示しない。
- `IFileHashUpdatorService` の件数プロパティ（`TargetCount` / `CompletedCount` / `FullHashTargetCount` / `FullHashCompletedCount`）はインターフェースから外し、代わりに `PreHashWorker` / `FullHashWorker` を公開した（実装クラスには件数のショートカットを残している）。
