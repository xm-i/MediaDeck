# バックグラウンドタスクの仕組み

本ドキュメントは、MediaDeck が UI スレッドとは別に実行しているバックグラウンド処理（ファイル登録・再解析・ファイル状態更新・メタデータ更新・サムネイル作成・ハッシュ作成・ファイル変更監視）について、各タスクが **いつ始まり、何をして、次に何が動くか** をまとめたものです。

キュー・優先度・並行数・重複排除・キャンセル・アプリ終了時の停止など、共通のワーカーの仕組みは [background-worker.md](background-worker.md) を参照してください。

中身がクラウドにしかないファイル（OneDrive の「オンラインのみ」など）は、どのタスクでも、設定に従って飛ばすかダウンロードします。まとめて [cloud-only-files.md](cloud-only-files.md) に書いています。

> 記載内容はコミット `4482dd02` 時点のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. 全体像

### 1.1 タスク一覧

| タスク | 主クラス | 起動契機 | ステータスバー表示 |
| --- | --- | --- | --- |
| ファイル登録（サムネイル作成を含む） | `FileRegistrar` | フォルダースキャン（手動・起動時） / ドロップ / ファイル変更の「反映」 | ○ |
| 再解析 | `FileRegistrar`（登録と同じレーン） | ユーザー操作 / 読み込みエラーのファイルが更新されたとき / 未読み込みのファイルがダウンロードされたとき | ○（ファイル登録に含む） |
| ファイル状態更新 | `FileStatusUpdaterService` | アプリ起動時 / 再実行ボタン | ○ |
| メタデータ更新 | `MediaItemMetadataUpdaterService` | 右クリックメニューの「メタデータのみ更新」 / 再実行ボタン（全件） | ○ |
| PreHash（部分ハッシュ）作成 | `FileHashUpdaterService` | 登録・再解析の完了時 / ファイル状態更新 / 再実行ボタン（全件） | ○ |
| FullHash（完全ハッシュ）作成 | `FileHashUpdaterService` | PreHash の処理待ちが無くなったとき / ファイル状態更新 / 再実行ボタン | ○ |
| サムネイル一括再生成 | `ThumbnailRegenerationService` | ユーザー操作（一括再生成ウィンドウ） | ○ |
| ファイル変更監視・差分計算 | `FileChangeMonitorService` / `FileChangeTracker` / `FileChangeReconciler` | `FileSystemWatcher` のイベント | ×（「ファイルの同期確認」画面に表示） |

### 1.2 タスク間の関係図

```mermaid
flowchart TD
    subgraph Trigger["起動契機"]
        Startup["アプリ起動"]
        ScanUI["フォルダ管理画面<br/>スキャン"]
        Drop["ファイルのドロップ"]
        ReanalyzeUI["再解析の操作"]
        MetaUI["メタデータのみ更新"]
        BulkUI["サムネイル一括再生成"]
        Watcher["FileSystemWatcher"]
        ApplyUI["ファイルの同期確認画面<br/>反映"]
    end

    FSU["ファイル状態更新"]
    REG["ファイル登録・再解析<br/>FileRegistrar"]
    MU["メタデータ更新"]
    TH["サムネイル一括再生成"]
    PH["PreHash"]
    FH["FullHash"]
    TR["FileChangeTracker<br/>差分計算"]
    UC["未処理の変更"]
    AP["FileChangeMonitorService<br/>ApplyChangesAsync"]
    UI["一覧・ツリーの更新"]

    Startup --> FSU
    Startup -->|"自動スキャンが有効なフォルダー"| REG
    ScanUI --> REG
    Drop --> REG
    ReanalyzeUI --> REG
    MetaUI --> MU
    BulkUI --> TH

    REG -->|"登録・再解析の成功後"| PH
    REG -->|"FileRegistered / FileReanalyzed"| UI
    TH -->|"ThumbnailRegenerated"| UI
    FSU -->|"ハッシュが古いもの"| PH
    FSU -->|"更新された読み込みエラーのファイル<br/>ダウンロードされた未読み込みのファイル"| REG
    FSU -->|"PreHash が動いていないとき"| FH
    PH -->|"PreHash が重複したもの"| FH

    Watcher --> TR
    TR --> UC
    TR -->|"更新された読み込みエラーのファイル<br/>ダウンロードされた未読み込みのファイル"| REG
    UC --> ApplyUI
    ApplyUI --> AP
    AP -->|"追加されたファイル"| REG
    AP -->|"FilesChanged"| UI
```

### 1.3 基本方針

- 処理の種類ごとに別のレーン（`BackgroundWorker<TItem>`）を持ち、レーンの中では 1 件ずつ順番に処理します。レーン同士は並行に動きます。
- ファイル登録・再解析、メタデータ更新、サムネイル一括再生成が動いている間は、ファイル状態更新・PreHash・FullHash は待ちます。
- SQLite への書き込みは `IDatabaseWriteCoordinator` でアプリ全体として直列化します。ファイル I/O・画像処理・ハッシュ計算などの重い処理は **ロックの外** で行います。
- 定期実行（タイマーによる再スキャンなど）はありません。

---

## 2. 起動と表示

`BackgroundTasksModel`（`MediaDeck.Core/Models/Tools/`、Singleton）が、起動時に始めるタスクと、ステータスバーに表示する一覧（`TaskItems`）を持ちます。一覧の項目・再実行ボタンの有無は [background-worker.md の「ステータスバー表示」](background-worker.md#ステータスバー表示) を参照してください。

### 2.1 アプリ起動時の順序

1. `App.InitializeAsync`（スプラッシュ画面の表示中）で、DB の復元予約の適用とマイグレーション、タグの初期化などを行う
2. その最後に `BackgroundTasksModel.Start()` を呼び、**ファイル状態更新** を始める
3. 続けて `FileChangeMonitorService.StartMonitoring()` を呼び、登録済みフォルダーの **ファイル変更監視** を始める
4. ウィンドウを復元してスプラッシュ画面を閉じる
5. `App.StartStartupFolderScan` が、「起動時に自動でスキャンする」（`FolderModel.ScanOnStartup`）が有効なフォルダーの **スキャン** を始める

### 2.2 表示の状態

- 一覧の各タスクは「実行中」「完了」「待機中」のいずれかです。件数は次の処理が始まるまで残るため、全件終わったタスクは「完了」、対象が無い（またはキャンセルされた）タスクは「待機中」になります。
- UI 側は `BackgroundTasksViewModel` / `BackgroundTaskStatusItemViewModel`（`MediaDeck.ViewModels/Panes/StatusPanes/`）が担当します。

---

## 3. ファイル登録と再解析

### 3.1 主要クラス

| クラス | 場所 | 役割 |
| --- | --- | --- |
| `FileRegistrar`（Singleton） | `MediaDeck.Core/Models/Files/` | 登録・再解析のワーカー、フォルダー走査、失敗時のやり直し |
| `FolderManagerModel` | `MediaDeck.Core/Models/FolderManager/` | 管理対象フォルダーの一覧とスキャンの呼び出し |
| `FolderScanRule` / `FolderScanScope` | `MediaDeck.Core/Models/FolderManager/` | 「サブフォルダを含める」と「除外するフォルダ」の判定。前者は登録フォルダー 1 つ分、後者はすべての登録フォルダーを合わせたもの |
| `ExternalDropRegistrar` | `MediaDeck.Core/Models/Files/` | ドロップされたファイル・フォルダーの登録 |
| `FileReanalyzer` | `MediaDeck.Core/Models/Files/` | ユーザー操作による再解析と、結果の通知 |
| `FileReadProblemReporter`（Singleton） | `MediaDeck.Core/Models/Files/` | 読み込めなかったファイルの通知をまとめる |
| `IMediaItemOperator` の実装 | `MediaDeck.MediaItemTypes/*/Models/*MediaItemOperator.cs` | メディア種別ごとの解析・登録（共通部分は `BaseMediaItemOperator`） |
| `MediaItemTypeService` | `MediaDeck.Core/Services/` | パスからのメディア種別の判定、Operator の生成 |

### 3.2 トリガー

| 契機 | 入口 | 項目の優先度 |
| --- | --- | --- |
| フォルダ管理画面のスキャン（全体・フォルダー単位） | `FolderManagerModel.Scan` / `ScanFolder` | `Bulk` |
| 起動時の自動スキャン | `FolderManagerModel.ScanStartupFoldersAsync` | `Bulk` |
| 登録フォルダーの中にあるファイルのドロップ | `ExternalDropRegistrar.RegisterAsync` | `Interactive` |
| 登録フォルダーの外にあるフォルダーのドロップ | `ExternalDropRegistrar.AddFoldersAndScanAsync`（フォルダーを追加してスキャン） | `Bulk` |
| ファイル変更の反映（追加されたもの） | `FileChangeMonitorService.ApplyChangesAsync` | `Interactive` |
| ユーザーによる再解析 | `FileReanalyzer.ReanalyzeAsync`（1 件ずつ完了を待つ） | `Interactive` |
| 読み込みエラーのファイルの更新や、未読み込みのファイルのダウンロードを監視が検出 | `FileChangeTracker.ReanalyzeRequested` | `Interactive` |
| 読み込みエラーのファイルの更新や、未読み込みのファイルのダウンロードをファイル状態更新が検出 | `FileStatusUpdaterService` | `Normal` |
| 今なら読める未読み込みのファイルをスキャンが検出 | `FileRegistrar.ScanFolderAsync` | `Bulk` |

### 3.3 フォルダーのスキャン

`FileRegistrar.ScanFolderAsync(folder)` をフォルダーごとに順番に呼びます。

- フォルダーを再帰的に列挙し（アクセスできない場所は無視）、`IsTargetPath` で対象の拡張子に絞ります。
- 登録済みのパスは、投入する前にまとめて除きます。大文字と小文字だけが違うパスも、登録済みの名前のファイルが見つからなければ、名前が変わった同じファイルとみなして除きます。両方のファイルがある場合は別のファイルとして登録しますが、違いが半角の英字だけのときは登録できません（[既知の問題](known-issues.md)）。
- `folder.IsGroupingRoot` の場合は **直下のディレクトリ** もフォルダーグループとして追加します。ファイル → ディレクトリの順に投入するため、フォルダーグループは配下のファイルより後に登録されます。
- `folder.TotalCount` / `RemainingCount` / `IsScanning` がフォルダー単位の進捗です。登録が終わる・失敗する・キャンセルされるたびに残りを減らします。
- スキャンは **追加** と、未読み込みのファイルの読み込み（[cloud-only-files.md](cloud-only-files.md)）だけを行います。無くなったファイルは、ファイル状態更新（4 章）とファイル変更監視（7 章）が扱います。
- 列挙に失敗したフォルダーは飛ばして次へ進み、最後にまとめてエラーを通知します。

### 3.4 登録の流れ

`FileRegistrar` は 1 件ごとに次の処理をします。

1. パスからメディア種別を判定する（`Backup.zip` のような名前でも、フォルダーならフォルダーグループとする）。`Unknown` は何もしない
2. 種別の `IMediaItemOperator.RegisterMediaItemAsync` を呼ぶ
3. 新しく登録されたら `FileNotifications.FileRegistered` を発行する

各 Operator の `RegisterMediaItemAsync` は、共通して次の順に進みます。

1. **重複の確認**：同じ `FilePath` が DB にあれば終了する
2. **解析**（`AnalyzeMediaItemAsync`、ロックの外）：サムネイルを作り、サイズ・メタデータ・位置情報を読む
3. **DB へ追加**（`IDatabaseWriteCoordinator` の中、1 トランザクション）：もう一度重複を確認し、`IsUnderFolderGroup` を計算して、`MediaItems` と `Positions` に追加する。追加しなかったときは、作ったサムネイルを削除する
4. **PreHash を予約**：`EnqueueHashUpdate(id)`

種別ごとの違い：

| 種別 | サムネイルの元 | 登録に失敗した扱いになる条件 |
| --- | --- | --- |
| Image | 画像本体（Magick.NET）。小サムネイルだけを作る。RAW は、埋め込みプレビューの大きさが足りればそれを使う | サムネイル・サイズ・メタデータのどれも取れない |
| Video | 動画の長さの 1/5 の位置のフレーム（FFmpeg） | 映像も音声も無い、または `ffprobe` で解析できない（上限 1 分） |
| Pdf | 1 ページ目 | サムネイルとプロパティのどちらも取れない |
| Archive | 中の画像のうち、名前の自然順で先頭のもの | アーカイブを開けない |
| FolderGroup | 配下（フォルダーグループを除く）でサムネイルを持つ、パス順で先頭のアイテムのサムネイルを複製。大サムネイルの複製元がなければ、大小とも作る | — |

- サムネイルだけが作れない場合は、サムネイル無しで登録を続けます。
- Video / Pdf / Archive / FolderGroup は、設定 `ThumbnailConfig.CreateLargeThumbnail` が有効なら大サムネイルも作ります。
- FolderGroup は、登録時に配下のアイテムの `IsUnderFolderGroup` を `true` にします。ハッシュは作りません。

### 3.5 失敗したとき

| 状況 | 動作 |
| --- | --- |
| ほかのプログラムが使用中（共有違反） | 0.5 秒・1 秒・2 秒の間隔で、最大 3 回やり直す |
| 登録待ちの間にファイルが無くなった、またはドライブが切断された | 警告ログだけを残して終わる |
| 解析に失敗した、またはやり直しても使用中のまま | **読み込みエラー**（`HealthStatus = ReadError`、`ErrorMessage` あり）として登録する。サムネイルとハッシュは作らない |
| 読み込みエラーとしての登録も失敗した | ログに残し、登録失敗として通知する |
| クラウドからダウンロードできない | 読み込みエラーにせず、**未読み込み**（`HealthStatus = NotRead`）として登録する |

読み込みエラーと登録失敗は `FileReadProblemReporter` が 3 秒分をまとめて通知します。1 件の失敗でレーン全体は止まりません。

### 3.6 再解析

登録済みのアイテムを、ファイルから読み直します（`BaseMediaItemOperator.ReanalyzeMediaItemAsync`）。

- 更新するもの：ファイルサイズ・日時・解像度・メタデータ・撮影情報・動画の長さと回転。成功すると `HealthStatus` が `Normal` に戻ります。
- サムネイルは、無い場合（読み込みエラーで登録されたアイテムなど）だけ作ります。
- 変えないもの：登録済みのサムネイル、評価、タグ、メモ。位置情報は、ファイルに無ければ登録済みのもの（地図で設定した位置など）を残します。
- ファイルが無ければ `IsExists = false` にします。ユーザーによる再解析では、失敗として通知します。
- ユーザーによる再解析では、種別をパスから判定せず、登録されているものを使います。無くなったフォルダーは、パスだけではフォルダーグループだと分からないためです。
- ユーザーによる再解析の途中で登録のレーンを中止すると、残りは再解析しません。中止した分は失敗に数えず、それまでの結果だけを通知します。
- 共有違反は登録と同じ間隔でやり直し、それでも読めない場合や解析に失敗した場合は、読み込みエラーにします。
- 完了すると `FileReanalyzed` と `FilesChanged` を発行し、成功したアイテムの PreHash を予約します（FolderGroup を除く）。

### 3.7 完了の通知を受けるもの

| 通知（`FileNotifications`） | 受け取る側 |
| --- | --- |
| `FileRegistered` | `FolderRepository`（1 秒ごとに再読み込み）、`AlbumRepository`（10 秒ごとに再読み込み）、`MetadataKeyProvider` |
| `FilesChanged` | `FolderRepository`・`AlbumRepository`（0.5 秒ごとに再読み込み）、`MetadataKeyProvider` |
| `FileReanalyzed` / `ThumbnailRegenerated` / `CloudOnlyStatesChanged` | `MediaContentLibrary`（検索をやり直さず、読み込み済みのモデルを書き換える） |

---

## 4. ファイル状態更新

`MediaDeck.Core/Services/FileStatusUpdater/FileStatusUpdaterService.cs`

**目的**：DB に記録しているファイルの有無・サイズ・日時を、実際のファイルに合わせます。あわせて、ハッシュの再計算や再解析が必要なアイテムを見つけます。

1. **全件の読み込み**：全 `MediaItems` の基本情報を一括で読む
2. **状態の確認**（DB アクセスなし）：アイテムごとに実際のファイルを調べ、次の 3 つに振り分ける
   - 読み込みエラーのファイルで、サイズか更新日時が変わったものと、未読み込みのファイルで、ダウンロードされたもの → **再解析** へ（ここでは DB を書き換えない）
   - それ以外で、有無・サイズ・日時・クラウドにしかないかどうかが変わったもの → DB の更新へ
   - 正常なファイルで、PreHash が無いか、PreHash の計算後に更新されたか、サイズか更新日時が記録と違うもの → **PreHash** へ（FolderGroup を除く）
3. **DB の更新**：100 件ずつ、`IDatabaseWriteCoordinator` とトランザクションの中で更新する。読み込み後に名前が変わったアイテムを上書きしないよう、**`FilePath` が読み込み時と一致する行だけ** を更新する
4. **後続の予約**：PreHash と再解析を投入し、最後に FullHash の対象を調べる（`CheckAndEnqueueFullHashUpdatesAsync`。PreHash が処理中なら、そちらの完了時に任せる）

途中でキャンセルすると、それまでにコミットした分は残ります。

状態を読めないファイル（例外が出たもの）は、ログに残して飛ばします。記録は変えません。

---

## 5. メタデータ更新

`MediaDeck.Core/Services/MediaItemMetadataUpdater/MediaItemMetadataUpdaterService.cs`（Singleton）

**目的**：撮影日時・カメラ・再生時間などのメタデータだけを読み直します。サイズ・日時・位置情報もまとめて更新するのは再解析（3.6）です。

- 再実行ボタンは、正常に読み込めている全アイテムを投入します（読み込みエラーと未読み込みを除く）。
- 選んだアイテムの更新では、未読み込みのものは再解析し、サムネイルなども含めてまとめて読み込みます。
- 1 件ごとに、DB から読み込む → 種別の `IMediaItemOperator.UpdateMetadata` で読み直す（ロックの外）→ 保存する、の順に処理します。
- 種別ごとの内容：Image（Exif など・撮影情報）、Video（メタデータ・撮影情報・解像度・長さ・回転）、Pdf（ページ数）、Archive（画像の枚数）。それ以外は何もしません。
- 読めなかったファイルはログに残し、登録済みの内容を変えずに次へ進みます。1 件ごとの通知はしません。
- 保存後に `IMetadataKeyProvider.Invalidate()` を呼び、検索で使うメタデータのキー一覧を作り直させます。

---

## 6. ハッシュ作成（PreHash / FullHash）

`MediaDeck.Core/Services/FileHashUpdater/FileHashUpdaterService.cs`（Singleton、`IFileHashUpdaterService`）
ハッシュ計算：`MediaDeck.Common/Utilities/FileHashUtility.cs`

### 6.1 2 種類のハッシュ

| 種類 | 計算方法 | 用途 | 保存列 |
| --- | --- | --- | --- |
| PreHash | ファイル先頭 **1MB** の SHA-256 | 重複候補の検出、ファイル移動の追跡（差分計算） | `PreHash` / `PreHashUpdatedTime` |
| FullHash | ファイル全体の SHA-256 | 重複の確定 | `FullHash` / `FullHashUpdatedTime` |

**FullHash は PreHash が重複しているアイテムだけ計算** し、重複が解消したアイテムの FullHash は消します。大きなファイルを全件読まないための設計です。

対象は、存在し、正常に読み込めていて（読み込みエラーでも未読み込みでもない）、FolderGroup ではないアイテムだけです。

### 6.2 処理の流れ

```mermaid
sequenceDiagram
    participant Src as 登録・再解析・状態更新
    participant PH as PreHash レーン
    participant FH as FullHash レーン
    participant DB as SQLite

    Src->>PH: EnqueueHashUpdate(id)
    loop 処理待ちが無くなるまで
        PH->>PH: 先頭 1MB の SHA-256（ロックの外）
        PH->>DB: PreHash を保存（古くなった FullHash は消す）
    end
    PH->>DB: PreHash が重複していないアイテムの FullHash を消す
    PH->>FH: PreHash が重複し、FullHash が無いか古いものを投入
    loop 処理待ちが無くなるまで
        FH->>FH: ファイル全体の SHA-256（ロックの外）
        FH->>DB: FullHash を保存
    end
```

- PreHash は先頭だけのハッシュなので、値が変わらなくても中身が変わっていることがあります。そのため、PreHash の値が変わったときに加えて、FullHash の計算後にファイルが書き込まれていたときも FullHash を消します。
- `CheckAndEnqueueFullHashUpdatesAsync` は、PreHash が処理中・処理待ちのときは何もしません。処理待ちが無くなった時点で同じ確認が行われるためです。

### 6.3 利用先

- `DuplicateFileDetectorService`：FullHash、または PreHash とファイルサイズの組でまとめて、重複ファイルを検出します。
- `FileChangeReconciler`：見つかった未登録のファイルと、無くなったアイテムを PreHash とファイルサイズで照合し、**移動（Moved）** を判定します。

---

## 7. ファイル変更監視と差分計算

`MediaDeck.Core/Services/FileChangeMonitor/`

| クラス | 役割 |
| --- | --- |
| `FileSystemWatcherManager` | 管理対象フォルダーごとに `FileSystemWatcher` を作る。監視を始められない・途中で止まった場合は 30 秒ごとにやり直す |
| `FileChangeMonitorService`（Singleton） | フォルダー監視の開始・停止（`StartMonitoring` / `StopMonitoring`）と追加・削除への追従、変更の DB への反映（`ApplyDetectedChangesAsync` / `ApplyChangesAsync`）、破棄（`DiscardChanges`） |
| `FileChangeTracker`（Singleton） | イベントの蓄積、差分計算の予約、未処理の変更の一覧（`UnprocessedChanges`）の管理 |
| `FileChangeReconciler` | DB と実際のファイルを突き合わせて `Added` / `Deleted` / `Renamed` / `Moved` に分類 |

### 7.1 監視と差分計算（自動）

1. `FileSystemWatcher` のイベントで、変わったパスと名前変更の履歴を記録する
2. 最後のイベントから **500ms**（`StabilityDelay`）待ってから差分計算を始める。計算は常に 1 本だけ動く
3. `FileChangeReconciler.ReconcileAsync` が DB と実際のファイルを照合する
   - 名前変更の履歴をたどって `Renamed` / `Moved` を判定する
   - 未登録のファイルは **PreHash を計算** し、無くなったアイテムと一致すれば `Moved`、なければ `Added` にする（0 バイトのファイルは照合しない）
   - 登録フォルダーの設定で対象から外したサブフォルダーのファイルは `Added` にしない。登録済みのファイルがそこへ移された場合は、見失わないように `Moved` にする
   - 残った、無くなったアイテムは `Deleted` にする
   - 読み込みエラーのアイテムで、ファイルのサイズか更新日時が変わったものと、未読み込みのアイテムで、ダウンロードされたものは再解析へ回す
   - クラウドにしかないファイルはハッシュを計算せず、名前・サイズ・更新日時で照合する
4. 結果を `UnprocessedChanges` に反映し、「ファイルの同期確認」画面（`FileChangeSyncViewModel`）に表示する

**この段階では DB は変更しません**（再解析に回したものと、クラウドにしかないかどうかの記録を除く）。

追加として一覧に出ているファイルが書き込まれたときは、ハッシュを計算し直します。コピーに時間がかかり、ハッシュを計算できないまま追加とみなしたファイルも、移動元が消えたときに「移動」と判定するためです。

ドライブや共有フォルダが切断されているアイテムは、`Deleted` にしません。監視を再開したときは、そのフォルダーの中の未処理の変更を調べ直します（`ReevaluatePendingChanges`）。止まっていた間のほかの変化は調べません。

正常なファイルの **中身だけが変わった** 場合は、未処理の変更には出ません。サイズ・日時・ハッシュは、次のファイル状態更新で反映されます。

### 7.2 反映

「反映」を押すと `FileChangeMonitorService.ApplyDetectedChangesAsync` を呼びます。アプリの中でファイルの名前を変えたり移動したりしたとき（`FileRelocator`）は `ApplyChangesAsync` を呼び、同じ処理で DB に反映します。

1. `Added` 以外を **1 トランザクション** で DB に反映する
   1. 削除を先に確定する（移動先のパスが一意制約に当たるのを避けるため）
   2. 移動・名前変更を反映する（入れ替えや玉突きは一時的なパスを経由する）
   3. `IsUnderFolderGroup` を計算し直す
2. DB から削除したアイテムのサムネイルを消し、タグの使用回数を減らす
3. `Added` は **通常のファイル → ディレクトリの順** に `FileRegistrar` へ投入する（以降は 3 章の流れ）
4. 反映した変更を未処理の一覧から除き、DB を変えた場合は `FilesChanged` を発行する

開いている一覧は、検索し直すまで古いままです（名前・場所と「見つからないファイル」の表示）。選択とスクロールの位置を勝手に戻さないよう、自動では検索し直しません。その代わり、登録済みのアイテムの場所を変えたか削除した場合は、`ApplyDetectedChangesAsync` が検索し直すボタンの付いた通知を出します（`NotificationAction.SearchAgain`）。ボタンを押すと、通知を出したウィンドウの読み込み済みのタブすべてで検索し直します。アプリの中での移動・名前変更は、操作したタブで自動的に検索し直すため、通知を出しません。

「無視」は `DiscardChanges` で一覧から除くだけです。

### 7.3 エラー処理

| 状況 | 動作 |
| --- | --- |
| ファイルが使用中などで読めない | 最大 5 回やり直し、だめならハッシュ無しで `Added` にする |
| 差分計算の途中で DB が更新された | 最大 3 回まで計算し直す |
| 差分計算で想定外の例外が起きた | 変更の記録を戻し、間隔を延ばしながら（最長 1 分）やり直す |
| 監視のバッファがあふれた | 警告を通知する（`FileChangeMonitor_BufferOverflow_*`） |
| 移動先がほかのアイテムとして登録されている | その変更だけを一覧に残してほかを反映し、エラーを通知する。アプリの中での移動・名前変更（`isAtomic`）では、全体を失敗とする |
| 反映に失敗した | トランザクションを戻し、エラーを通知する（`FileChangeMonitor_ApplyError_*`） |

---

## 8. サムネイル一括再生成（ユーザー操作）

画面：`MediaDeck.ViewModels/Thumbnails/BulkThumbnailRegenerationViewModel.cs`
処理：`MediaDeck.Core/Services/ThumbnailRegeneration/ThumbnailRegenerationService.cs`
種別ごとの設定：`MediaDeck.MediaItemTypes/*/ViewModels/*BulkThumbnailConfigViewModel.cs`（基底 `BulkThumbnailConfigViewModelBase`）
種別ごとの生成：`MediaDeck.MediaItemTypes/*/Models/*ThumbnailRegenerator.cs`（基底 `ThumbnailRegeneratorBase`）

- 実行すると、アイテムの ID と設定値を `ThumbnailRegenerationBatch`（まとまり）にして投入します。**ウィンドウを閉じても処理は続きます**。
- **FolderGroup は最後に処理** します（配下のアイテムのサムネイルを使うため）。
- 1 件ごとに、DB から読み直す → `IThumbnailRegenerator.RegenerateAsync`（種別固有）→ `BaseThumbnailPickerModel.UpdateThumbnailAsync`（ファイルの書き出しと DB の更新）→ `FileNotifications.ThumbnailRegenerated` で表示中のモデルへ反映、の順に処理します。
- 別の画像ファイルを指定したサムネイルを「現在のサムネイルと同じ方法」で作り直すときは、残しておいた元の画像（`thumbnail-sources`）から作ります。この処理は `ThumbnailRegeneratorBase` が種別によらず共通に行います。元の画像が残っていないものはスキップします。
- 次のものはスキップします：Unknown、削除済み、読み込みエラー（対象に含める設定にした場合を除く）、クラウドにしかないもの（ダウンロードする設定の場合を除く）、画像のないアーカイブや空のフォルダー、同じ方法で作り直せないもの。
- 失敗したアイテムはエラーを記録して次へ進みます。最後まで終わると、成功・スキップ・失敗の件数を通知します（キャンセル時は通知しません）。

ウィンドウを開き直す仕組みやキャンセルの範囲は、[background-worker.md の「サムネイル一括再生成の設計」](background-worker.md#サムネイル一括再生成の設計) を参照してください。

個別のサムネイル差し替え（サムネイル選択画面）も、同じ `BaseThumbnailPickerModel.UpdateThumbnailAsync` を使います。

---

## 9. タスク間の順序・依存関係まとめ

| 依存関係 | 保証のされ方 |
| --- | --- |
| ファイル登録・再解析 → PreHash 作成 | DB へのコミット後に `EnqueueHashUpdate` |
| PreHash 作成 → FullHash 作成 | PreHash の処理待ちが無くなった時点で、PreHash が重複したものを FullHash へ投入 |
| ファイル状態更新 → PreHash / 再解析 / FullHash | 状態の DB 反映後に投入 |
| 配下のファイルの登録 → FolderGroup の登録 | スキャン時・反映時とも、**投入順**（ファイル → ディレクトリ）と並行数 1 で担保 |
| 配下のアイテムのサムネイル再生成 → FolderGroup の再生成 | `ThumbnailRegenerationBatch` で FolderGroup を最後に並べ替え |
| 登録・メタデータ更新・サムネイル再生成と、ハッシュ・状態更新 | `BackgroundWorkPriorityGate` で後者が待つ |
| DB 書き込み全般 | `IDatabaseWriteCoordinator` で直列化（起動時のマイグレーションは対象外） |
| 状態更新と名前変更の競合 | 状態更新は、読み込み時と `FilePath` が一致する行だけを更新 |
| 登録の重複 | 処理待ちの重複排除 ＋ 事前の確認 ＋ 書き込みロックの中での再確認 |

---

## 10. 知っておくとよい挙動

1. **FolderGroup は登録順に依存する**：サムネイルは、登録した時点で DB にある配下のアイテムから取ります。配下のファイルがまだ登録されていないか、サムネイルを作れなかった場合は、サムネイル無しで登録されます。元になるファイルができたあとにスキャンすると作ります。
2. **大量の登録中はハッシュと状態更新が進まない**：登録などが途切れるまで待つためです。終われば自動で再開します。
3. **開いている一覧に、登録されたファイルは自動では加わらない**：`MediaContentLibrary` は `FileRegistered` を受け取りません。検索や再読み込みをすると表示されます。
4. **終了時に残った処理は引き継がない**：登録は再スキャンで、ハッシュは次回起動時のファイル状態更新で補われます。再解析・メタデータ更新・サムネイル一括再生成は、操作し直す必要があります。

---

## 11. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| ワーカーの共通基盤 | `MediaDeck.Core/Services/BackgroundWorkers/*` |
| タスクの一覧 | `MediaDeck.Core/Models/Tools/BackgroundTasksModel.cs`、`BackgroundTaskStatusItemModel.cs` |
| タスクの表示 | `MediaDeck.ViewModels/Panes/StatusPanes/BackgroundTasksViewModel.cs`、`BackgroundTaskStatusItemViewModel.cs` |
| 起動・終了 | `MediaDeck/App.xaml.cs`、`MediaDeck.Core/Services/Shutdown/GracefulShutdownService.cs` |
| ファイル登録・再解析 | `MediaDeck.Core/Models/Files/FileRegistrar.cs`、`FileReanalyzer.cs`、`ExternalDropRegistrar.cs`、`FileReadProblemReporter.cs`、`MediaDeck.Core/Models/FolderManager/FolderManagerModel.cs` |
| 種別ごとの登録・サムネイル・メタデータ | `MediaDeck.MediaItemTypes/{Image,Video,Pdf,Archive,FolderGroup,Unknown}/Models/*MediaItemOperator.cs`、`MediaDeck.MediaItemTypes/Base/Models/BaseMediaItemOperator.cs` |
| 画像の読み込みとサムネイル生成 | `MediaDeck.MediaItemTypes/Base/Models/ImageFileReader.cs`、`RawImageFile.cs`、`ThumbnailImageUtility.cs` |
| サムネイル差し替え・一括再生成 | `MediaDeck.MediaItemTypes/Base/Models/BaseThumbnailPickerModel.cs`、`ThumbnailRegeneratorBase.cs`、`MediaDeck.MediaItemTypes/Base/ViewModels/BulkThumbnailConfigViewModelBase.cs`、`MediaDeck.Core/Services/ThumbnailRegeneration/*`、`MediaDeck.ViewModels/Thumbnails/BulkThumbnailRegenerationViewModel.cs` |
| ファイル状態更新 | `MediaDeck.Core/Services/FileStatusUpdater/FileStatusUpdaterService.cs` |
| メタデータ更新 | `MediaDeck.Core/Services/MediaItemMetadataUpdater/MediaItemMetadataUpdaterService.cs` |
| ハッシュ | `MediaDeck.Core/Services/FileHashUpdater/FileHashUpdaterService.cs`、`MediaDeck.Common/Utilities/FileHashUtility.cs` |
| ファイル変更監視 | `MediaDeck.Core/Services/FileChangeMonitor/*` |
| DB 書き込みの直列化 | `MediaDeck.Core/Services/Database/DatabaseWriteCoordinator.cs` |
| 通知 | `MediaDeck.Core/Models/NotificationDispatcher/FileNotifications.cs` |
