# バックグラウンドタスクの仕組み

本ドキュメントは、MediaDeck が UI スレッドとは別に実行しているバックグラウンド処理（ファイル登録・ファイル状態更新・メタデータ更新・サムネイル作成・ハッシュ作成・ファイル変更監視など）の現状の動作を整理したものです。
各タスクの **起動契機（トリガー）**、**キュー/スケジューリング**、**並行性**、**タスク間の順序・依存関係**、**エラー処理**、**主要クラス** をまとめています。

> 記載内容は `develop` ブランチ（コミット `b10d9cb` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. 全体像

### 1.1 タスク一覧

| タスク | 主クラス | 起動契機 | 実行レーン（直列化単位） | ステータスバー表示 |
| --- | --- | --- | --- | --- |
| ファイル登録 | `FileRegistrar` | フォルダースキャン / ファイル変更の「反映」 | 登録キュー（`RegistrationQueue`） | ×（フォルダー単位の残件数のみ） |
| サムネイル作成（登録時） | 各 `*MediaItemOperator.RegisterMediaItemAsync` | ファイル登録の一部として実行 | 登録キューと同じ | × |
| ファイル状態更新 | `FileStatusUpdaterService` | アプリ起動時 / 手動再実行 | `BackgroundTasksModel.Actions` | ○ |
| メタデータ更新 | `MediaItemMetadataUpdaterService` | 右クリックメニュー等から ID 指定 / 手動再実行（全件） | `BackgroundTasksModel.Actions` | ○ |
| PreHash（部分ハッシュ）作成 | `FileHashUpdaterService` | 登録完了時 / ファイル状態更新 / 手動再実行（全件） | PreHash キュー（`HashUpdateQueue`） | ○ |
| FullHash（完全ハッシュ）作成 | `FileHashUpdaterService` | PreHash キュー消化後 / ファイル状態更新 / 手動再実行 | FullHash キュー（`FullHashUpdateQueue`） | ○ |
| ファイル変更監視・差分計算 | `FileChangeMonitorService` / `FileChangeTracker` / `FileChangeReconciler` | `FileSystemWatcher` のイベント | デバウンス + `SemaphoreSlim(1,1)` | ×（未処理変更一覧に表示） |
| サムネイル一括再生成 | `ThumbnailRegenerationService` | ユーザー操作（一括再生成ウィンドウ） | 専用の `BackgroundWorker` | ○（ウィンドウ内にも進捗表示。一覧から開き直せる） |

### 1.2 タスク間の関係図

```mermaid
flowchart TD
    subgraph Trigger[起動契機]
        Startup[アプリ起動<br/>App.InitializeAsync]
        ScanUI[フォルダー管理画面<br/>スキャン]
        Watcher[FileSystemWatcher]
        ApplyUI[ファイル変更同期画面<br/>反映]
        MetaUI[メタデータ更新メニュー]
        ReRun[ステータスバー<br/>再実行/キャンセル]
    end

    subgraph BTM[BackgroundTasksModel.Actions<br/>直列実行]
        FSU[FileStatusUpdaterService<br/>UpdateFileInfo]
        MU[MediaItemMetadataUpdaterService<br/>UpdateMetadataAsync]
    end

    subgraph Reg[FileRegistrar<br/>RegistrationQueue]
        RF[RegisterFilesAsync]
        OP[IMediaItemOperator<br/>RegisterMediaItemAsync<br/>＋サムネイル作成]
    end

    subgraph Hash[FileHashUpdaterService]
        PH[PreHash キュー<br/>UpdateHashAsync]
        FH[FullHash キュー<br/>UpdateFullHashAsync]
    end

    subgraph FCM[ファイル変更監視]
        TR[FileChangeTracker<br/>デバウンス→Reconcile]
        UC[UnprocessedChanges]
        AP[FileChangeMonitorService<br/>ApplyChangesAsync]
    end

    Startup -->|Start| FSU
    ReRun --> FSU
    ReRun --> MU
    ReRun -->|全件 PreHash / FullHash| Hash
    MetaUI -->|EnqueueMetadataUpdate| MU

    ScanUI -->|ScanFolderAsync| RF
    RF --> OP
    OP -->|EnqueueHashUpdate| PH
    OP -->|FileNotifications.FileRegistered| UIRefresh[Repository の再読込]

    FSU -->|DB 状態更新後 EnqueueHashUpdate| PH
    FSU -->|CheckAndEnqueueFullHashUpdatesAsync| FH
    PH -->|キュー消化後: 重複 PreHash を抽出| FH

    Watcher --> TR --> UC
    ApplyUI --> AP
    UC -.-> AP
    AP -->|Added を EnqueueRange| RF
    AP -->|FileNotifications.FilesChanged| UIRefresh
```

### 1.3 並行性の基本方針

- タスクは **レーン（直列化単位）ごとに 1 本ずつ** 実行されます。レーン同士は並行に動きます。
  - `BackgroundTasksModel.Actions`（ファイル状態更新・メタデータ更新）
  - `FileRegistrar.RegistrationQueue`（ファイル登録＋サムネイル作成）
  - `FileHashUpdaterService.HashUpdateQueue`（PreHash）
  - `FileHashUpdaterService.FullHashUpdateQueue`（FullHash）
  - `FileChangeTracker`（差分計算。`_processLock` で 1 本に制限）
- 各キュー型レーンは R3 の共通パターンで実装されています。

  ```csharp
  queue.ObserveAdd()
      .ThrottleFirst(TimeSpan.FromSeconds(0.1))   // 連続投入時の起動回数を抑制
      .ObserveOnThreadPool()                      // スレッドプールで実行
      .SubscribeAwait(async (_, ct) => await DrainAsync(), AwaitOperation.Sequential, false)
  ```

  通知 1 件ごとに 1 件処理するのではなく、起動された処理が `while (queue.TryDequeue(...))` で **キューが空になるまで吸い出す** 方式です。`AwaitOperation.Sequential` により、同一レーンの処理が並行に走ることはありません。
- **SQLite への書き込みは `DatabaseWriteCoordinator`（`IDatabaseWriteCoordinator`）でアプリ全体として直列化** されます。内部は `AsyncLock` 1 本で、レーン間で並行に走っている処理も DB 書き込みの瞬間だけは 1 本ずつになります。読み取りはロックを取りません。
  - ただし後述のとおり、メタデータ更新とサムネイル差し替え（`BaseThumbnailPickerModel.UpdateThumbnailAsync`）はこのコーディネーターを経由していません（9 章「注意点」参照）。
- ファイル I/O・画像処理・ハッシュ計算などの重い処理は **ロックの外** で行い、DB 書き込みのみをロック内で行う構成になっています。

---

## 2. BackgroundTasksModel（タスク管理）

`MediaDeck.Core/Models/Tools/BackgroundTasksModel.cs`（Singleton）

- バックグラウンドタスクの **起動口** と、ステータスバーに表示する **タスク項目一覧（`TaskItems`）** を管理します。
- `Actions`（`Subject<Func<Task>>`）に投入された処理を、`Synchronize()` → `ObserveOnThreadPool()` → `SubscribeAwait(..., AwaitOperation.Sequential)` で **1 本ずつ順番に** 実行します。
- 各 `BackgroundTaskStatusItemModel` は以下を持ちます。
  - `DisplayName`（リソースキー `BackgroundTask_*`）
  - `CompletedCount` / `TargetCount`（各サービスの `ReactiveProperty<long>` をそのまま共有）
  - `ReRun`（再実行）/ `Cancel`（キャンセル）
- UI 側は `BackgroundTasksViewModel` / `BackgroundTaskStatusItemViewModel`（`MediaDeck.ViewModels/Panes/StatusPanes/`）がこれを表示します。
  - ステータスバーには、実行中のタスク名（複数あれば残りの件数も）と、実行中タスク全体の進捗率を表示します。
  - 一覧の各タスクは「実行中」「完了」「待機中」のいずれかです。件数は次の処理が始まるまで残るため、全件終わったタスクは「完了」、対象が無い（またはキャンセルされた）タスクは「待機中」になります。

| 項目 | ReRun の動作 | Cancel の動作 |
| --- | --- | --- |
| ファイル状態更新 (`BackgroundTask_UpdateFileStatus`) | 既存 CTS をキャンセルして新しい CTS を作り、`UpdateFileInfo` を `Actions` に投入 | CTS をキャンセルし、件数を 0 にリセット |
| PreHash 更新 (`BackgroundTask_UpdateFileHash`) | `EnqueueAllHashUpdatesAsync`（存在する全アイテムを PreHash キューへ）を `Actions` に投入 | `FileHashUpdaterService.CancelUpdate()`：CTS 差し替え＋キュークリア＋件数リセット |
| FullHash 更新 (`BackgroundTask_UpdateFullHash`) | `CheckAndEnqueueFullHashUpdatesAsync` を `Actions` に投入 | `CancelFullHashUpdate()`：同上 |
| メタデータ更新 (`BackgroundTask_UpdateMetadata`) | CTS を差し替え、全アイテム対象の `UpdateMetadataAsync` を `Actions` に投入 | CTS をキャンセルし、件数を 0 にリセット |

### 起動

`App.InitializeAsync`（スプラッシュ画面中、`Splash_PreparingBackgroundTasks`）で `BackgroundTasksModel.Start()` が呼ばれ、**ファイル状態更新** が `Actions` に投入されます。DB マイグレーション・設定読み込み・タグ初期化の **後** に実行されます。

定期実行（タイマーによる再スキャン等）は現状ありません。

---

## 3. ファイル登録（＋登録時のサムネイル作成）

### 3.1 主要クラス

| クラス | 場所 | 役割 |
| --- | --- | --- |
| `FileRegistrar`（Singleton） | `MediaDeck.Core/Models/Files/FileRegistrar.cs` | 登録キュー管理・フォルダー走査・登録ループ |
| `FolderManagerModel` | `MediaDeck.Core/Models/FolderManager/FolderManagerModel.cs` | 管理対象フォルダー一覧とスキャン呼び出し |
| `IMediaItemOperator` 実装 | `MediaDeck.MediaItemTypes/*/Models/*MediaItemOperator.cs` | メディア種別ごとの登録処理（サムネイル・メタデータ取得・DB 追加） |
| `MediaItemTypeService` | `MediaDeck.Core/Services/MediaItemTypeService.cs` | パス → メディア種別の判定、Operator の生成 |

### 3.2 トリガー

1. **フォルダースキャン**（`FolderManagerViewModel.ScanCommand` → `FolderManagerModel.Scan()` / `ScanFolder()`）
   - `FileRegistrar.ScanFolderAsync(folder)` を **フォルダーごとに順番に** 呼びます（`AwaitOperation.Drop` なのでスキャン中の再押下は無視）。
   - `Task.Run` 内で `Directory.EnumerateFiles`（再帰・アクセス不可は無視）し、`IsTargetPath` で対象拡張子に絞ります。
   - `folder.IsGroupingRoot` の場合は **直下のディレクトリ** もフォルダーグループ候補として追加します。ファイル → ディレクトリの順でリストに入るため、フォルダーグループは配下ファイルより後に登録されます。
   - 見つかったパスを `_fileToFolderMap` に記録し、`EnqueueRange` で一括投入します。`folder.TotalCount` / `RemainingCount` / `IsScanning` がフォルダー単位の進捗になります。
2. **ファイル変更の反映**（`FileChangeMonitorService.ApplyChangesAsync`）
   - `Added` の変更を `EnqueueRange` します。このときも **通常ファイル → ディレクトリ（フォルダーグループ）** の順に並べ替えます（6 章参照）。

※ アプリ起動時の自動スキャンはありません（起動時に走るのはファイル状態更新のみ）。

### 3.3 処理の流れ

`RegisterFilesAsync()` がキューを空になるまで処理します。

1. `TryDequeue`（`_queueLock` で保護）でパスを取り出す
2. `MediaItemTypeService.GetMediaItemFactory(path)` で種別を判定。`Unknown` はスキップ
3. 対応する `IMediaItemOperator.RegisterMediaItemAsync(path)` を実行
4. 戻り値が非 null（新規登録された）なら `FileNotifications.FileRegistered.OnNext(item)` を発行
5. `finally` で該当フォルダーの `RemainingCount` を減算し、0 以下で `IsScanning = false`

各 Operator の `RegisterMediaItemAsync` は概ね共通の構成です（`Image` / `Video` / `Pdf` / `Archive`）。

1. **事前重複チェック**：同じ `FilePath` が DB にあれば `null` を返して終了（読み取りのみ）
2. **サムネイル作成**（ロック外）
   - `IFilePathService.GetThumbnailRelativeFilePath()` で保存先を決め、小サムネイルを書き出す
   - Video / Archive / Pdf は設定 `ThumbnailConfig.CreateLargeThumbnail` が有効なら大サムネイルも作成
   - 失敗しても例外は握りつぶしてログ出力し、`ThumbnailFileName = null` で登録を続行
3. **メタデータ取得**（Image: `ImageMetadataFactory`、Video: `FFProbe.AnalyseAsync`、等）と位置情報の算出
4. **DB 追加**（`DatabaseWriteCoordinator.ExecuteAsync` 内・トランザクション）
   - ロック内で **再度重複チェック**（並行登録との競合対策）
   - `IsUnderFolderGroup` を計算、位置情報があれば `Positions` を追加
   - `MediaItems` に追加・コミット
5. 登録成功時に **`IFileHashUpdaterService.EnqueueHashUpdate(id)` で PreHash 作成を予約**

メディア種別ごとの差分：

| 種別 | サムネイル生成元 | 備考 |
| --- | --- | --- |
| Image | 元画像（Magick.NET）。ファイルを `MemoryStream` に読み込んでから生成 | 小サムネイルのみ作成 |
| Video | FFmpeg で動画長の 1/5 地点のフレーム | `PrimaryVideoStream` が無いとサムネイル無しで登録 |
| Archive | Zip 内の先頭画像 | |
| Pdf | 1 ページ目 | |
| FolderGroup | **配下で最初にサムネイルを持つアイテムのサムネイルをコピー** | 配下アイテム登録後に処理される必要がある。登録時に配下アイテムの `IsUnderFolderGroup` を `true` に更新。**ハッシュ作成は予約しない** |
| Unknown | — | 登録不可（`NotSupportedException`） |

### 3.4 登録完了の通知

`FileNotifications.FileRegistered` は `FolderRepository` / `AlbumRepository` などが購読しており、`ThrottleLast(10秒)` でまとめて再読み込みします。大量登録中に UI 側のツリーが更新されるのは最大 10 秒遅れになります。

### 3.5 エラー処理

- 1 ファイルの失敗はログ（`Error while registering file`）を出して次のファイルへ進みます。キュー全体は止まりません。
- サムネイル作成失敗は登録失敗にはせず、サムネイル無しで登録されます。
- `ScanFolderAsync` の列挙失敗はログ出力後に再スローされ、`IsScanning` は `false` に戻ります。

---

## 4. ファイル状態更新 / メタデータ更新

### 4.1 ファイル状態更新（`FileStatusUpdaterService.UpdateFileInfo`）

`MediaDeck.Core/Services/FileStatusUpdater/FileStatusUpdaterService.cs`

**目的**：DB に記録されているファイルの存在有無・サイズ・各種日時を、実ファイルの状態に合わせる。あわせてハッシュ再計算が必要なアイテムを洗い出す。

**トリガー**：アプリ起動時（`BackgroundTasksModel.Start()`）、ステータスバーからの再実行。

**処理フェーズ**

1. **全件読み込み**：全 `MediaItems` の基本情報を `AsNoTracking` で一括取得。`TargetCount` = 件数
2. **状態チェック（DB アクセスなし）**：各アイテムについて `IMediaItemTypeProvider.GetPathStatus(path)` でディスク状態を取得
   - 存在有無・サイズ・作成/更新/アクセス日時が変わっていれば更新リストへ
   - `存在する && FolderGroup でない && (PreHashUpdatedTime が null || PreHashUpdatedTime < 更新日時)` なら PreHash 再計算リストへ
   - 1 件ごとに `CompletedCount++`
3. **DB 更新**：100 件ずつのチャンクで `DatabaseWriteCoordinator` + トランザクション内で `ExecuteUpdateAsync`
   - **`FilePath` が読み込み時と一致する行だけ更新**（スキャン中にファイル変更監視でリネームされたアイテムを上書きしないため）
   - 消失（`IsExists = false`）も同様に現在のパスを確認してから更新
4. **ハッシュ予約**：PreHash 再計算リストを `EnqueueHashUpdate`
5. **FullHash チェック**：`CheckAndEnqueueFullHashUpdatesAsync`（PreHash キューが空の場合のみ、重複 PreHash の FullHash を予約）

**キャンセル**：各フェーズでトークンを確認し、キャンセル時はその時点で終了します（それまでにコミットしたチャンクは残ります）。

### 4.2 メタデータ更新（`MediaItemMetadataUpdaterService`）

`MediaDeck.Core/Services/MediaItemMetadataUpdater/MediaItemMetadataUpdaterService.cs`（Singleton）

**目的**：Exif・動画情報など、登録時に取得したメタデータを再取得して DB を更新する。

**トリガー**

- 一覧の右クリック等 → `MediaContentLibraryViewModel.UpdateMetadata(items)` → `BackgroundTasksModel.EnqueueMetadataUpdate(ids)`
- ステータスバーからの再実行（全アイテム対象）

**処理**

- 件数管理：前回分が未完了（`CompletedCount < TargetCount`）なら `TargetCount` に加算、完了済みなら新規に設定し直します。
- ID ごとに DbContext を作り、`IncludeTables` で関連テーブルを含めて読み込み → 種別の `IMediaItemOperator.UpdateMetadata(item)` → `SaveChangesAsync`。
- 種別ごとの実装：Image（Exif 等）、Video（FFProbe：メタデータ・解像度・長さ・回転）、Pdf（ページ数）、Archive（エントリ情報）。その他は何もしない。

**エラー処理**：1 件ごとに `try/catch`。失敗はログ出力して次へ。`OperationCanceledException` で終了。`finally` で `CompletedCount++`。

**順序**：`BackgroundTasksModel.Actions` 上で実行されるため、起動時のファイル状態更新が終わるまでメタデータ更新は開始されません（逆も同様）。

---

## 5. ハッシュ作成（PreHash / FullHash）

`MediaDeck.Core/Services/FileHashUpdater/FileHashUpdaterService.cs`（Singleton、`IFileHashUpdaterService`）
ハッシュ計算：`MediaDeck.Common/Utilities/FileHashUtility.cs`

### 5.1 2 種類のハッシュ

| 種類 | 計算方法 | 用途 | 保存列 |
| --- | --- | --- | --- |
| PreHash | ファイル先頭 **1MB** の SHA-256 | 高速な重複候補検出、ファイル移動の追跡（差分計算） | `PreHash` / `PreHashUpdatedTime` |
| FullHash | ファイル全体の SHA-256 | 重複の確定判定（重複ファイル検出ツール） | `FullHash` / `FullHashUpdatedTime` |

**FullHash は PreHash が重複しているアイテムにのみ計算** し、重複が解消されたアイテムの FullHash はクリアします。大容量ファイルを全件フルスキャンしないための設計です。

### 5.2 トリガー

| 呼び出し元 | 内容 |
| --- | --- |
| 各 Operator の登録成功時 | `EnqueueHashUpdate(id)`（FolderGroup 以外） |
| `FileStatusUpdaterService` | 更新日時が PreHash 計算時より新しいものを `EnqueueHashUpdate`、最後に `CheckAndEnqueueFullHashUpdatesAsync` |
| ステータスバー再実行（PreHash） | `EnqueueAllHashUpdatesAsync`：存在する全アイテム（FolderGroup 除く） |
| ステータスバー再実行（FullHash） | `CheckAndEnqueueFullHashUpdatesAsync` |

### 5.3 処理の流れ

```mermaid
sequenceDiagram
    participant Src as 登録 / 状態更新
    participant PQ as PreHash キュー
    participant FQ as FullHash キュー
    participant DB as SQLite (WriteCoordinator)

    Src->>PQ: EnqueueHashUpdate(id)
    loop キューが空になるまで
        PQ->>PQ: TryDequeue
        PQ->>PQ: 先頭1MBの SHA-256（ロック外）
        PQ->>DB: PreHash / PreHashUpdatedTime を保存
    end
    PQ->>DB: 重複していない PreHash の FullHash をクリア
    PQ->>FQ: 重複 PreHash のうち FullHash 未計算/古いものを投入
    loop キューが空になるまで
        FQ->>FQ: ファイル全体の SHA-256（ロック外）
        FQ->>DB: FullHash / FullHashUpdatedTime を保存
    end
```

**PreHash レーン（`UpdateHashAsync`）**

1. キューから ID を取り出し、DB からパスを取得。存在しない / FolderGroup ならスキップ
2. `FileHashUtility.ComputeFileHash`（ロック外）
3. `DatabaseWriteCoordinator` 内で `PreHash`・`PreHashUpdatedTime = DateTime.Now` を保存
4. キューが空になったら：
   - `ClearFullHashForNonDuplicatePreHashAsync`：PreHash が重複していないアイテムの FullHash をクリア
   - `EnqueueFullHashUpdatesForDuplicatePreHashAsync`：PreHash が 2 件以上重複し、かつ `FullHash == null` または `PreHashUpdatedTime > FullHashUpdatedTime` のアイテムを FullHash キューへ

**FullHash レーン（`UpdateFullHashAsync`）**

1. キューから ID を取り出し、DB からパスを取得。存在しなければスキップ
2. `FileHashUtility.ComputeFullFileHash`（ロック外）
3. `DatabaseWriteCoordinator` 内で `FullHash`・`FullHashUpdatedTime` を保存

### 5.4 キャンセル・エラー処理

- PreHash / FullHash それぞれ独立した CTS を持ちます。`CancelUpdate()` / `CancelFullHashUpdate()` は CTS を差し替え、キューをクリアし、件数を 0 に戻します。
- 1 件ごとの例外はログ出力（`Error while updating PreHash/FullHash ...`）して次へ。`finally` で完了件数を加算します。
- 件数（`TargetCount` / `FullHashTargetCount`）は投入のたびに加算されるのみで、キャンセル以外ではリセットされません。

### 5.5 ハッシュの利用先

- `DuplicateFileDetectorService`：PreHash または FullHash でグルーピングして重複ファイルを検出
- `FileChangeReconciler`：未登録ファイルの PreHash と消失 DB レコードの PreHash を照合し、**移動（Moved）** を判定

---

## 6. ファイル変更監視と差分計算

`MediaDeck.Core/Services/FileChangeMonitor/`

| クラス | 役割 |
| --- | --- |
| `FileSystemWatcherManager` | 管理対象フォルダーごとに `FileSystemWatcher` を作成し、Created / Deleted / Renamed / Changed / Error をコールバック |
| `FileChangeMonitorService`（Singleton） | Watcher の生成・フォルダー追加/削除への追従、変更の DB 反映（`ApplyChangesAsync`）、破棄（`DiscardChanges`） |
| `FileChangeTracker`（Singleton） | イベントの蓄積、デバウンス、差分計算のスケジューリング、未処理変更一覧（`UnprocessedChanges`）の管理 |
| `FileChangeReconciler` | DB と実ファイルを突き合わせて `Added` / `Deleted` / `Renamed` / `Moved` に分類 |

### 6.1 監視と差分計算（自動）

1. `FileSystemWatcher` のイベントで `FileChangeTracker.OnCreated/OnDeleted/OnRenamed/OnChanged` が呼ばれ、ダーティパス・リネーム履歴を `_lock` 内で記録
2. `ScheduleReconcile()`：**`StabilityDelay`（500ms）のデバウンス**。新しいイベントが来るたびにタイマーをリセット
3. タイマー満了で `ProcessPendingChangesCoreAsync` を実行。`_processLock`（`SemaphoreSlim(1,1)`）で差分計算は常に 1 本
4. `FileChangeReconciler.ReconcileAsync` が DB と実ファイルを照合
   - リネーム履歴を再生して `Renamed` / `Moved` を判定
   - 未登録ファイルは **PreHash を計算** し、消失した DB レコードと一致すれば `Moved`、なければ `Added`
   - 残った消失レコードは `Deleted`
   - ファイルがロック中などで読めない場合は `RetryPaths` として再試行（最大 `MaxFileReadRetryCount = 5` 回、上限到達時はハッシュ無しで `Added`）
5. 結果を `UnprocessedChanges` に反映。計算中に DB が別処理で更新された場合は世代番号で検出し、最大 `MaxDbGenerationRetryCount = 3` 回まで再計算

**この段階では DB は変更されません。** 結果はファイル変更同期画面（`FileChangeSyncViewModel`）に「未処理の変更」として表示されます。

### 6.2 反映（ユーザー操作）

ファイル変更同期画面の「すべて反映」/「反映」→ `FileChangeMonitorService.ApplyChangesAsync(items, deleteFromDb: false)`

1. `Added` 以外（Deleted / Renamed / Moved）を **1 トランザクション** で DB に反映（`DatabaseWriteCoordinator` 内）
   1. 削除を先に確定（移動先パスのユニーク制約衝突を避けるため）
   2. 移動・リネーム（スワップや玉突きは一時パスを経由）
   3. `IsUnderFolderGroup` の再計算
2. `Added` は **通常ファイル → ディレクトリの順** に `FileRegistrar.EnqueueRange`（以降は 3 章の登録フローへ）
3. `Tracker.NotifyChangesApplied` で未処理一覧から除去し、必要なら再計算をスケジュール
4. DB を変更した場合は `FileNotifications.FilesChanged` を発行（Repository が `ThrottleLast(500ms)` で再読み込み）

「無視」は `DiscardChanges` → `Tracker.RemoveItems` で一覧から除くだけです。

### 6.3 エラー処理

- `InternalBufferOverflowException`（Watcher のバッファ溢れ）は警告通知（`FileChangeMonitor_BufferOverflow_*`）を表示。
- 反映時の例外はログ出力＋エラー通知（`FileChangeMonitor_ApplyError_*`）。トランザクションはロールバックされます。
- 差分計算中の例外はログ出力（`Error while reconciling file changes`）。デバウンスによるキャンセルや破棄との競合は無視します。

---

## 7. サムネイル一括再生成（ユーザー操作）

画面：`MediaDeck.ViewModels/Thumbnails/BulkThumbnailRegenerationViewModel.cs`
処理：`MediaDeck.Core/Services/ThumbnailRegeneration/ThumbnailRegenerationService.cs`
種別ごとの設定：`MediaDeck.MediaItemTypes/*/ViewModels/*BulkThumbnailConfigViewModel.cs`（基底 `BulkThumbnailConfigViewModelBase`）
種別ごとの生成：`MediaDeck.MediaItemTypes/*/Models/*ThumbnailRegenerator.cs`（基底 `ThumbnailRegeneratorBase`）

- `ExecuteCommand` で、アイテムの ID と設定値を `ThumbnailRegenerationBatch`（まとまり）にして `ThumbnailRegenerationService` へ投入します。**ウィンドウを閉じても処理は続きます**。
- 対象アイテムを **1 件ずつ順番に** 処理します。実行中に別の対象で実行した場合は、後ろに並びます（ウィンドウには待機中と表示）。
- **FolderGroup は最後に処理** します（配下アイテムのサムネイルを参照するため）。
- 各アイテム：DB から読み直す → `IThumbnailRegenerator.RegenerateAsync`（種別固有）→ `BaseThumbnailPickerModel.UpdateThumbnailAsync`（ファイル書き出し＋ DB 更新）→ `FileNotifications.ThumbnailRegenerated` で表示中のモデルへ反映。
- 状態：`Pending` / `Processing` / `Completed` / `Failed` / `Skipped`（Unknown、読み込みエラー、削除済み、画像のないアーカイブや空のフォルダ、同じ方法で作り直せないもの）。全体は `Waiting` / `Running` / `Completed` / `CompletedWithErrors` / `Canceled`。
- キャンセル：生成処理（ffmpeg など）まで伝わり、処理中アイテムは `Pending` に戻ります。ウィンドウのキャンセルは自分が投入した分だけ、ステータスバーのキャンセルはすべてを止めます。
- 失敗：アイテムを `Failed` にしてエラーメッセージを保持し、次のアイテムへ進みます。
- 完了：成功・スキップ・失敗の件数をアプリ内通知で知らせます（キャンセル時は通知しません）。
- 閉じたあとの確認：ステータスバーのバックグラウンドタスク一覧から、処理中（なければ最後に終わった）の実行をウィンドウで開き直せます。アイテムごとの状態・エラーと、実行したときの設定が戻ります。
- アプリを終了すると残りは破棄し、次回起動時に再開しません。

仕組みの詳細は `docs/background-worker.md` の「サムネイル一括再生成の設計」を参照してください。

個別のサムネイル差し替え（サムネイルピッカー）も同じ `BaseThumbnailPickerModel.UpdateThumbnailAsync` を使います。

---

## 8. タスク間の順序・依存関係まとめ

| 依存関係 | 保証のされ方 |
| --- | --- |
| ファイル登録 → PreHash 作成 | Operator が DB コミット後に `EnqueueHashUpdate` |
| PreHash 作成 → FullHash 作成 | PreHash キューが空になった時点で重複 PreHash を抽出して FullHash キューへ |
| ファイル状態更新 → PreHash / FullHash | 状態の DB 反映後にハッシュ予約。PreHash キューが空なら直接 FullHash チェック |
| 配下ファイルの登録 → FolderGroup の登録 | スキャン時・変更反映時ともに **キュー投入順**（ファイル → ディレクトリ）で担保。登録キューは直列なので順序どおりに処理される |
| 配下アイテムのサムネイル再生成 → FolderGroup の再生成 | `ThumbnailRegenerationBatch` で FolderGroup を最後に並べ替え |
| ファイル状態更新 ⇔ メタデータ更新 | 同じ `Actions` レーンで直列 |
| DB 書き込み全般 | `DatabaseWriteCoordinator` による直列化（例外は 9 章参照） |
| 状態更新とリネーム反映の競合 | 状態更新は「読み込み時と `FilePath` が一致する行のみ」更新 |
| 登録の重複 | 事前チェック＋書き込みロック内での再チェック |

---

## 9. 注意点（既知の挙動と改善候補）

コードを読んだうえで気になった点です。いずれも現時点で不具合として確認したものではありません。

1. **`DatabaseWriteCoordinator` を経由しない書き込みがある**
   - `MediaItemMetadataUpdaterService` の `SaveChangesAsync`
   - `BaseThumbnailPickerModel.UpdateThumbnailAsync`（サムネイル差し替え・一括再生成）
   - 他レーンの書き込みと重なると SQLite の `database is locked` が起きる可能性があります。
2. **`ThrottleFirst(0.1秒)` による起動漏れの可能性**
   - キュー型レーンは「最初の通知で起動し、0.1 秒間の後続通知は捨てる」動作です。ドレインループが 0.1 秒以内に終わり、その直後（同じ 0.1 秒の窓内）に投入された項目は、次の投入があるまで処理されない可能性があります（`FileRegistrar` / PreHash / FullHash 共通）。
3. **FolderGroup の登録順依存**
   - FolderGroup のサムネイルは「登録時点で DB にある配下アイテム」から取るため、配下アイテムがまだ未登録だとサムネイル無しで登録されます。投入順で担保していますが、フォルダーグループ配下の大量ファイルが登録に失敗した場合などは影響を受けます。
4. **定期実行がない**
   - ファイル状態更新は起動時と手動再実行のみです。アプリ起動中の変更は `FileSystemWatcher` 側でのみ検出されます。
5. **件数表示の累積**
   - PreHash / FullHash の `TargetCount` / `CompletedCount` は加算のみで、完了後もリセットされません（キャンセル時のみリセット）。

---

## 10. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| タスク管理 | `MediaDeck.Core/Models/Tools/BackgroundTasksModel.cs`、`BackgroundTaskStatusItemModel.cs` |
| タスク表示 | `MediaDeck.ViewModels/Panes/StatusPanes/BackgroundTasksViewModel.cs`、`BackgroundTaskStatusItemViewModel.cs` |
| 起動 | `MediaDeck/App.xaml.cs`（`InitializeAsync`） |
| ファイル登録 | `MediaDeck.Core/Models/Files/FileRegistrar.cs`、`MediaDeck.Core/Models/FolderManager/FolderManagerModel.cs` |
| 種別ごとの登録・サムネイル・メタデータ | `MediaDeck.MediaItemTypes/{Image,Video,Pdf,Archive,FolderGroup,Unknown}/Models/*MediaItemOperator.cs`、`MediaDeck.MediaItemTypes/Base/Models/BaseMediaItemOperator.cs` |
| サムネイル生成ユーティリティ | `MediaDeck.MediaItemTypes/Base/Models/ThumbnailImageUtility.cs` |
| サムネイル差し替え・一括再生成 | `MediaDeck.MediaItemTypes/Base/Models/BaseThumbnailPickerModel.cs`、`MediaDeck.MediaItemTypes/Base/Models/ThumbnailRegeneratorBase.cs`、`MediaDeck.MediaItemTypes/Base/ViewModels/BulkThumbnailConfigViewModelBase.cs`、`MediaDeck.Core/Services/ThumbnailRegeneration/*`、`MediaDeck.ViewModels/Thumbnails/BulkThumbnailRegenerationViewModel.cs` |
| ファイル状態更新 | `MediaDeck.Core/Services/FileStatusUpdater/FileStatusUpdaterService.cs` |
| メタデータ更新 | `MediaDeck.Core/Services/MediaItemMetadataUpdater/MediaItemMetadataUpdaterService.cs` |
| ハッシュ | `MediaDeck.Core/Services/FileHashUpdater/FileHashUpdaterService.cs`、`MediaDeck.Common/Utilities/FileHashUtility.cs` |
| ファイル変更監視 | `MediaDeck.Core/Services/FileChangeMonitor/*` |
| DB 書き込み直列化 | `MediaDeck.Core/Services/Database/DatabaseWriteCoordinator.cs` |
| 通知 | `MediaDeck.Core/Models/NotificationDispatcher/FileNotifications.cs` |
