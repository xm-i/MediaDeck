# バックグラウンドワーカー共通基盤（BackgroundWorker）

バックグラウンド処理の仕組みを段階的に共通化するための設計メモです。

## 方針

- 1 本のキューにまとめるのではなく、**レーン（処理の種類）ごとに別のワーカー** を持つ。
- 各レーンは共通の `BackgroundWorker<TItem>` を使い、起動・並行数・重複排除・件数管理・キャンセル・エラーログを統一する。

## BackgroundWorker&lt;TItem&gt;

`MediaDeck.Core/Services/BackgroundWorkers/`

| 機能 | 内容 |
| --- | --- |
| キュー | `PriorityQueue`（上限なし）＋投入件数分を解放する `SemaphoreSlim`。セマフォ待ちで起動するため、旧実装の `ThrottleFirst` による起動漏れが起きない |
| 項目の優先度 | `Enqueue` / `EnqueueRange` の `BackgroundItemPriority`（`Interactive` ＞ `Normal`（既定）＞ `Bulk`）。優先度の高い順、同じ優先度の中では投入順に処理する |
| 並行数 | `MaxConcurrency`（既定 1 = 投入順に 1 件ずつ）。2 以上では順序は保証しない |
| 重複排除 | `DeduplicatePendingItems` / `ItemComparer`。処理待ちの同一項目は無視（より高い優先度で投入された場合は優先度だけ引き上げ、件数は増やさない）、処理中の項目と同じものは再投入として受け付ける |
| 件数 | `TargetCount` / `CompletedCount`。未処理 0 の状態から投入されると 0 から数え直す |
| キャンセル | `Cancel()`：処理待ちを破棄し、処理中の項目のトークンをキャンセル、件数を 0 に戻す。キャンセル後も新しい投入は処理される |
| 停止 | `StopAsync()`（アプリ終了用）：以後の投入を受け付けず、キャンセルと同じ後始末をして処理ループを終える。戻り値のタスクで処理中の項目が終わるのを待てる。終わらなかった項目は破棄する |
| エラー | 1 件の例外はワーカーがログ出力して次へ進む |
| 後始末 | `OnItemFinished`：処理完了・失敗・キャンセル破棄のいずれでも 1 回呼ばれる |
| バッチ後処理 | `OnIdleAsync`：未処理が 0 になったとき（キャンセル時を除く）に呼ばれる |

型に依存しない操作は `IBackgroundWorker`（`Name` / 件数 / `IsIdle` / `Cancel()`）で扱える。
`IBackgroundWorker` は `MediaDeck.Composition/Interfaces/Services/` に置き、Core 以外（`IFileHashUpdaterService` など Composition のインターフェース）からも公開できるようにしている。

## ステータスバー表示

`BackgroundTasksModel.TaskItems` に並べた項目がステータスバーのバックグラウンドタスク一覧に表示される。
ワーカーを使うレーンは `BackgroundTaskStatusItemModel.FromWorker(表示名, ワーカー, 再実行処理)` で項目を作る。

- 件数はワーカーの `CompletedCount` / `TargetCount` をそのまま表示する。
- キャンセルはワーカーの `Cancel()` を呼ぶ。
- 再実行処理は省略できる（`null`）。省略した項目は再実行ボタンを表示しない。
- 詳しい進み具合の画面がある項目は `canOpenDetail` を渡すと、画面を開くボタンを表示する（今はサムネイルの再生成だけ）。

| 表示順 | 項目 | 元 | 再実行 |
| --- | --- | --- | --- |
| 1 | ファイル状態を更新 | `FileStatusUpdaterService`（自身が `IBackgroundWorker`） | あり（実行中のものをキャンセルしてやり直す） |
| 2 | ファイルを登録 | `FileRegistrar.Worker` | なし |
| 3 | ファイルハッシュを更新 | `IFileHashUpdaterService.PreHashWorker` | あり（PreHash 未計算の全件を投入） |
| 4 | フルハッシュを更新 | `IFileHashUpdaterService.FullHashWorker` | あり（PreHash 重複を検出して投入） |
| 5 | メタデータを更新 | `MediaItemMetadataUpdaterService.Worker` | あり（全件を投入） |
| 6 | サムネイルを再生成 | `IThumbnailRegenerationService.Worker` | なし（対象と方法は一括再生成ウィンドウで選ぶ） |

## レーン一覧

並行数と優先度は `BackgroundLaneSettings`（`MediaDeck.Core/Services/BackgroundWorkers/`）に集約している。

| レーン | ワーカー | 項目 | 並行数 | 優先度 | 重複排除 |
| --- | --- | --- | --- | --- | --- |
| ファイル登録・再解析 | `FileRegistrar.Worker` | ファイルパス（再解析のときは MediaItemId も） | 1 | 高 | あり（パスの大文字小文字を区別しない。登録と再解析は別の項目として扱う） |
| メタデータ更新 | `MediaItemMetadataUpdaterService.Worker` | MediaItemId | 1 | 高 | あり |
| サムネイル一括再生成 | `ThumbnailRegenerationService.Worker` | まとまり（1 回の実行）と対象 1 件の組 | 1 | 高 | なし（同じアイテムを別の設定で続けて実行できる） |
| PreHash | `FileHashUpdaterService.PreHashWorker` | MediaItemId | 1 | 低 | あり |
| FullHash | `FileHashUpdaterService.FullHashWorker` | MediaItemId | 1 | 低 | あり |
| ファイル状態更新 | `FileStatusUpdaterService` 内部の `BackgroundWorker<Unit>` | 全件走査ジョブ 1 件 | 1 | 低 | あり（実行待ちの開始は 1 回にまとまる） |

レーン同士は独立して並行に動く。DB への書き込みは `IDatabaseWriteCoordinator` がアプリ全体で 1 本ずつに直列化する。

### 優先度制御

`BackgroundWorkPriorityGate`（シングルトン）で、高優先度のレーンが動いている間は低優先度のレーンを待たせる。

- 高優先度のワーカーは、未処理が 0 → 1 以上になったときに関所に入り、0 に戻ったとき（処理完了・キャンセル・破棄）に出る。
- 低優先度のワーカーは、各項目を処理する前に「高優先度の処理が無くなるまで」待つ。処理中の項目は中断しない。
- ファイル状態更新は 1 つの長いジョブなので、ジョブ開始時に加えて、走査 100 件ごとと DB 書き込み（100 件単位）の前にも待つ。
- 待機中もキャンセルは効く。関所の待機は書き込みロックの外で行うため、ロックを持ったまま待つことはない。
- トレードオフ：登録やサムネイルの一括再生成が途切れなく続く間（大量のフォルダー追加など）は、ハッシュ計算と起動時の走査が止まる。終われば自動で再開する。
- 高優先度のレーン同士は待ち合わせない。ファイル登録とサムネイルの一括再生成が重なると、サムネイル生成が最大 2 件同時に動く。
- `Normal`（既定）のワーカーは関所に参加しない。各サービスのコンストラクタで関所を省略した場合（単体テストなど）も優先度制御なしで動く。

DB 書き込みの直列化（`IDatabaseWriteCoordinator`）には優先度を付けていない。低優先度レーンがロックを持つ時間は 1 件（ファイル状態更新は 100 件）分の書き込みだけで短く、画面操作の書き込みが待たされても一瞬で済むため。

### 項目ごとの優先度

レーン同士の優先度（上記の関所）とは別に、1 つのレーンの中で項目ごとに優先度を付けられる（`BackgroundItemPriority`）。
レーンの構成はそのままで、「レーンの中でどの項目を先に処理するか」だけを決める。

| 値 | 用途 |
| --- | --- |
| `Interactive` | ユーザー操作に直結する項目。最優先 |
| `Normal` | 既定 |
| `Bulk` | 大量に投入される項目。他の項目が無いときに処理する |

- 優先度を引き上げた項目は、古いエントリーをキューに残したまま新しいエントリーを追加する。古いエントリーは取り出し時に読み飛ばす（`PriorityQueue` は要素の並べ替えができないため）。
- 優先度を下げる方向の再投入は無視する。
- 現在、項目の優先度を使っているのはファイル登録・再解析のレーンだけ（`BackgroundLaneSettings` の `ScanRegistrationItemPriority` / `AppliedChangeRegistrationItemPriority` など）。
  - フォルダースキャン（起動時の自動スキャンを含む）で見つかったファイル：`Bulk`
  - ファイル変更同期画面の「反映」で追加されたファイルと、ドロップされたファイル：`Interactive`（スキャン中でも先に登録される）
  - 再解析：利用者の操作と、更新された読み込みエラーのファイルを監視が見つけたときは `Interactive`、ファイル状態更新が見つけたときは `Normal`
- フォルダーグループは「同じ優先度の中では投入順」に頼って配下ファイルの後に登録している。配下ファイルが `Bulk` で処理待ちの間に、そのフォルダーグループ自体が `Interactive` で投入されると先に登録され、代表サムネイルが取れない。スキャン時点で存在したフォルダーは「追加」として検出されないため、通常は起こらない。
- 1 つのレーンの中では低い優先度の項目は高い優先度の項目が無くなるまで進まない（飢餓対策はしていない）。`Interactive` で投入されるのは、ユーザー操作によるものと、更新された読み込みエラーのファイルの再解析だけなので、途切れなく続くことは想定していない。

### 並行数を 1 のままにした理由

- ファイル登録：フォルダーグループは配下のファイルが登録された後に処理する必要があり、投入順に 1 件ずつ処理することでそれを保証している。また、サムネイル生成（Magick.NET / FFmpeg）はメモリ使用量が大きい。
- メタデータ更新：メディア種別ごとのオペレーターを 1 組だけ作って使い回しており、同時に呼ばれる前提になっていない。
- サムネイル一括再生成：フォルダーグループは配下のアイテムのサムネイルを複製して使うため、配下のアイテムの後に処理する必要がある。また、サムネイル生成はメモリ使用量が大きい。
- PreHash：1 件あたりの読み取りは小さく、1 件ごとの DB 書き込み（直列化されている）が律速になるため、並行にしても速くならない。HDD では読み取り位置の行き来でかえって遅くなる。
- FullHash：ファイル全体を読むため、並行にするとディスクを占有して他の処理（登録時のサムネイル生成など）を遅くする。

### ファイル状態更新の設計

ファイル状態の確認は「DB の全件を読み、ファイルの状態と比べ、差分を 100 件ずつ書き込み、最後にハッシュ更新へ投入する」1 つのジョブで、項目ごとのキューには向かない。
そこで、ジョブ 1 件だけを扱う `BackgroundWorker<Unit>`（重複排除あり）でキュー・キャンセル・エラーログを共通化し、件数はジョブ内でファイル単位に数える。
`FileStatusUpdaterService` 自身が `IBackgroundWorker` を実装し、件数はファイル単位、`Cancel()` / `IsIdle` は内部ワーカーに委譲するので、ステータスバーには他のレーンと同じ `FromWorker` で表示できる。

- `Start()`：ジョブを投入（実行待ちがあれば 1 回にまとまる）。起動時に `BackgroundTasksModel.Start()` から呼ぶ。
- `Restart()`：実行中・実行待ちをキャンセルしてから投入（再実行ボタン）。
- `Cancel()`：キャンセルして件数を 0 に戻す。

### サムネイル一括再生成の設計

1 回の実行を `ThumbnailRegenerationBatch`（まとまり）として投入し、進み具合・件数・キャンセルをまとまりごとに扱う（`MediaDeck.Core/Services/ThumbnailRegeneration/`）。

- 画面から渡すのはアイテムの ID・種別・設定値と、表示用のパス（`ThumbnailRegenerationTarget`）だけで、処理のたびに DB から読み直す。そのため、ウィンドウを閉じても、検索結果が変わって表示中のオブジェクトが破棄されても続けられる。
- 対象ごとの最後の状態（`ThumbnailRegenerationItem.LatestProgress`）と設定値はまとまりが持ち、ウィンドウはそれを表示するだけにする。ウィンドウを閉じても、ステータスバーのバックグラウンドタスク一覧から `BulkThumbnailRegenerationViewModel.ShowCurrentRun` で同じ表示を作り直せる。
  - 開けるのは `IThumbnailRegenerationService.CurrentBatch`、つまり処理中のまとまりか、なければ最後に終わったまとまりの 1 つだけ。アプリを終了すると消える。
  - 開き直すときは、先に `Progress` を購読してから `LatestProgress` を読む。重なって 2 回届いた結果は、画面側で数え直さない。
  - メモリ：残すのは文字列と状態だけで、画像は持たない。1 件あたり約 0.7KB（1 万件で約 7MB、失敗した対象は例外の分だけ増えて約 0.8KB）。表示に使わない情報を `ThumbnailRegenerationProgress` に足さないこと。
- 種別ごとの生成は `IThumbnailRegenerator`（`MediaDeck.MediaItemTypes/*/Models/*ThumbnailRegenerator.cs`）が行う。
- 実行中に別の対象で実行すると後ろに並ぶ。ウィンドウのキャンセルは自分のまとまりだけ、ステータスバーのキャンセルは順番待ちを含むすべてを止める。
- 作り直した結果は `FileNotifications.ThumbnailRegenerated` で流し、`MediaContentLibrary` が各タブの読み込み済みモデルへ ID で反映する。サイズが同じだとファイルパスが変わらないため、`IMediaItemModel.ThumbnailRevision` を進めて表示を更新する。
- 最後まで終わると、成功・スキップ・失敗の件数をアプリ内通知で知らせる。キャンセルした場合は通知しない。

### DB 書き込みの直列化

SQLite への書き込みはすべて `IDatabaseWriteCoordinator.ExecuteAsync` の中で行う。ファイル読み取りやメタデータ抽出など時間のかかる処理はロックの外で行い、ロック内は DB 操作だけにする。
ロックは再入できないため、`ExecuteAsync` の中から別の `ExecuteAsync` を呼ばないこと。メモリ上のモデル（タグの付け外しなど）の更新は、ロックを抜けて DB への反映が確定してから行う。

例外：`DatabaseMigrationService`（起動時、他の処理が始まる前に実行されるため対象外）。

### BackgroundTasksModel.Actions

再実行ボタンから呼ばれる「DB から対象を読み込んで各ワーカーへ投入する」処理（PreHash 全件・FullHash 重複チェック・メタデータ全件）だけを 1 つずつ実行するキュー。
処理本体は各ワーカーが実行する。全件読み込みが同時に何本も走らないよう直列にしている。

## アプリ終了時の停止

終了経路（最後のウィンドウを閉じる・メニューの「終了」・自己更新）はすべて `App.RequestShutdown` / `ShutdownForUpdate` に集約し、1 回だけ実行する。最後のウィンドウが閉じただけではプロセスは終わらない（`DispatcherShutdownMode.OnExplicitShutdown`）。

1. サブウィンドウを閉じて内容を保存させ、メインウィンドウの入力を止める。700ms 以内に終わらなければ「終了処理中」を表示する。
2. `GracefulShutdownService.StopAsync`（`MediaDeck.Core/Services/Shutdown/`）
   1. フォルダー監視・更新の自動確認・Web ビューア・全ワーカーの停止と、動画の再生位置の保存を同時に依頼し、最大 6 秒待つ。対象ごとの所要時間とタイムアウトをログに残す。
   2. 残っている子プロセス（`ffprobe` / `ffmpeg`）を終了する。
   3. `IDatabaseWriteCoordinator.StopAsync` で新しい書き込みを止め、受付済みの書き込みを最大 2 秒待つ。停止後の書き込みは `OperationCanceledException` になる。
3. メディアエンジンを止め、状態・設定を保存し、DB の最適化（最大 30 秒。更新時と、止まらなかった処理がある場合は省く）と接続の解放、DI コンテナの破棄をして終了する。

- 各段階の上限時間を過ぎても終わらない場合は、監視用のタイマーが状態を保存してプロセスを強制終了する。
- 終わらなかったファイル登録・再解析・メタデータ更新・サムネイルの一括再生成は破棄し、次回起動時に再開しない（登録は再スキャンで、その他は再操作でやり直す）。ハッシュ計算は、起動時のファイル状態更新で DB の内容（ハッシュの有無と日時）から対象が改めて決まる。
- Windows のシャットダウン・サインアウトでは `WM_ENDSESSION` を受けて、短い上限時間で停止と保存だけを同期的に行う（`SessionEndingHook`）。
- 終了処理中に 2 回目の起動要求を受けた場合は、終了処理が済んでから起動し直す。
- ワーカーを追加したときは、`GracefulShutdownService` の停止対象にも追加すること。

## 移行状況

| ステップ | 内容 | 状況 |
| --- | --- | --- |
| 1 | 基盤作成、`FileRegistrar` と PreHash / FullHash キューを置き換え | 実装済み |
| 2 | すべてのワーカーを `BackgroundTasksModel` 経由でステータスバーに表示 | 実装済み |
| 3 | ファイル状態更新・メタデータ更新を基盤へ移行、DB 書き込みを `DatabaseWriteCoordinator` に統一 | 実装済み |
| 4 | 優先度・並行数の調整 | 実装済み |
| 5 | 項目ごとの優先度（issue #103） | 実装済み |
| 6 | サムネイルの一括再生成をウィンドウから切り離してワーカーへ移行 | 実装済み |

### ステップ 1 での挙動の変化

- `FileRegistrar`：同じパス（大文字小文字は区別しない）が処理待ちにある間の重複投入は無視する。登録順（ファイル → フォルダーグループ）は従来どおり投入順で保たれる（並行数 1）。
- PreHash / FullHash：処理待ちの同一 ID の重複投入は無視する。
- PreHash / FullHash の件数は、キューが空になった後の新しい投入で 0 から数え直す（従来は加算のみ）。
- `CheckAndEnqueueFullHashUpdatesAsync` は「PreHash が処理待ち・処理中でない」場合のみ実行する（従来は処理待ちキューが空かどうかのみで判定）。処理中の場合は PreHash キューが空になった時点で同じチェックが行われる。
- `IFileHashUpdaterService.HashUpdateQueue` / `FullHashUpdateQueue` と `FileRegistrar.RegistrationQueue` / `TryDequeue` は削除した。

### ステップ 2 での挙動の変化

- ステータスバーのバックグラウンドタスク一覧に「ファイルを登録」が追加された。フォルダー走査やファイル監視で登録待ちになったファイルの件数が表示される。
- 「ファイルを登録」のキャンセルボタンで、登録待ちのファイルを破棄できる（処理中の 1 件にはキャンセルを通知する）。破棄したファイルの分、フォルダーの残り件数・走査中表示も更新される。
- 「ファイルを登録」には再実行ボタンを表示しない。
- `IFileHashUpdaterService` の件数プロパティ（`TargetCount` / `CompletedCount` / `FullHashTargetCount` / `FullHashCompletedCount`）はインターフェースから外し、代わりに `PreHashWorker` / `FullHashWorker` を公開した（実装クラスには件数のショートカットを残している）。

### ステップ 3 での挙動の変化

- メタデータ更新は共通ワーカーで 1 件ずつ実行する。処理待ちの同じアイテムを重複して投入しても 1 回にまとまる。キャンセルで処理待ちを破棄し、件数を 0 に戻す。再実行は全件を投入する（従来は実行中のものを止めてから全件をやり直していた）。
- メタデータ抽出（ファイル読み取り）は書き込みロックの外で行い、保存だけを `IDatabaseWriteCoordinator` で直列化する。
- ファイル状態更新とメタデータ更新は、従来は 1 本のキューで交互に待ち合っていたが、別々のレーンとして並行に動く（DB 書き込みは直列化されるため競合しない）。
- ファイル状態更新の開始が実行待ちの間に重なった場合は 1 回にまとまる。
- 次の書き込みも `IDatabaseWriteCoordinator` 経由にした：サムネイルの差し替え・一括再生成（`BaseThumbnailPickerModel`）、ファイルの削除（`FilesManager`）、アルバムの作成・削除・名前変更・アイテム追加（`AlbumRepository`）、タグ・タグカテゴリーの作成・更新・削除とタグの付け外し（`TagsManager`）。
- タグの付け外しでは、メモリ上のタグ表示の更新を DB への反映が確定した後に行うようにした（従来はコミット前に更新していた）。

### ステップ 4 での挙動の変化

- ファイル登録・メタデータ更新が動いている間は、PreHash / FullHash の計算と起動時のファイル状態更新が一時停止し、登録などが終わると再開する（処理中の 1 件は最後まで処理する）。
- 並行数はすべて 1 のまま（理由は上記）。

### ステップ 5 での挙動の変化

- フォルダースキャンの登録待ちが大量にあっても、ファイル変更同期画面で「反映」したファイルはその前に割り込んで登録される。
- スキャンで処理待ちのファイルを「反映」で投入し直した場合は、件数を増やさずに優先度だけ引き上げる。
