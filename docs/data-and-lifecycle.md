# データ配置・永続化・バックアップ/復元・起動と終了

本ドキュメントは、MediaDeck のデータディレクトリ構成と `--base` 解決、設定/状態ストアの安全な永続化、SQLite データベースのマイグレーション・バックアップ・予約型復元、およびアプリの起動・終了・OS シャットダウンの流れをまとめたものです。

> 記載内容は `develop` ブランチ（コミット `508f803f` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. データディレクトリ構造とパス解決

- **基底ディレクトリ（`FilePathConstants.BaseDirectory`）**: 既定は `%APPDATA%\MediaDeck`。
- **コマンドライン上書き（`RuntimeArgumentsParser.Parse`）**: `--base <path>`, `--base=<path>`, `/base:<path>`（大文字小文字不問、`Path.GetFullPath` で正規化）。
- **Velopack 更新時の消失防止（`VelopackInstallLocation.KeepOutOfAppDirectory`）**: Unpackaged 版で `{ルート}\Update.exe` が存在し、`--base` が実行フォルダ `{ルート}\current` 配下を指している場合、更新で `current` が丸ごと置換されてデータが消えるのを防ぐため、同じ相対パスのまま基準のフォルダーを自動変換します。基準は、ポータブル版（`{ルート}\.portable` がある）では `{ルート}`、インストーラー版では既定の保存先（`FilePathConstants.DefaultBaseDirectory`）です。インストーラー版は上書きインストールとアンインストールで `{ルート}` の中身もすべて消えるため、`{ルート}` 配下を指している場合も同じように変換します。
- **保存先を移動したとき（`ThumbnailFolderRelocationService`）**: サムネイルと一時フォルダの既定値は絶対パスで設定に保存されるため、保存先の移動やドライブ文字の変化で、元の場所を指したままになります。両方が同じフォルダの `thumbs` と `temp` を指している場合（利用者が指定したフォルダではない場合）は、起動処理の最初に、サムネイルが残っている場所を調べて使う場所を決めます。一時フォルダは、常に今の保存先に合わせます。

  | 前の保存先のサムネイル | 今の保存先のサムネイル | 動作 |
  | --- | --- | --- |
  | ない | ある | 今の保存先に合わせて、通知する |
  | ない | ない | 今の保存先に合わせて、作り直しが必要なことを通知する |
  | ある | どちらでも | `ThumbnailFolderDialog` をスプラッシュ画面に表示して、どちらを使うかを選んでもらう |

  前の保存先のものを使い続けることを選ぶと、`PathConfigModel.KeepsPreviousThumbnails` に残し、そのサムネイルが見つかる間は、保存先がまた変わっても確認しません。
- **保存先を使えないとき**: フォルダーを作れない場合は、`BaseDirectoryUnavailableException` の内容をメッセージで表示して終了します。
- **再起動時の引数引き継ぎ**: `Program.StartupArguments` は `FilterRestartArguments` で `--veloapp-*` / `--squirrel-*` 引数を除外し、`--base` 指定時は `ReplaceBaseDirectory` で先頭に絶対パス `--base <absPath>` を付け直します。

| ファイル / フォルダ | 用途 |
| --- | --- |
| `MediaDeck.config` | アプリ設定 JSON（`ConfigStore`） |
| `MediaDeck.states` | タブ・ウィンドウ状態 JSON（`StateStore`） |
| `pix.db`（＋`pix.db-wal`, `pix.db-shm`） | SQLite データベース本体と WAL ファイル |
| `pix.db.bak-v<ver>-<yyyyMMdd-HHmmss>[-manual\|-restore][-N]` | DB バックアップファイル |
| `pix.db.corrupted-<yyyyMMdd-HHmmss>[-N]`（＋`-wal`） | 壊れてバージョンも読み取れない DB を、復元で入れ替えるときに残したもの。バックアップの一覧には出ない |
| `pix.db.backup.tmp` / `pix.db.restore.tmp` / `pix.db.restore-request` | バックアップ作成・復元予約・入れ替え用の一時/予約ファイル |
| `MediaDeck.config.corrupted-*` / `MediaDeck.states.corrupted-*` | 破損検出時に退避した設定・状態ファイル |
| `thumbs/<size>/<xx>/<rest>.webp`・`thumbs/large/<size>/<xx>/<rest>.webp` | サムネイル画像（GUID 先頭 2 文字で 256 分割。`PathConfig.ThumbnailFolderPath` で変更可）。透明な部分がある画像は末尾を `-alpha.webp` にする。以前のバージョンや、WebP を表示できない PC で作ったものは `.jpg` で、作り直すまでそのまま使う。使われずに残ったものは、メンテナンス画面で削除する（下記） |
| `thumbnail-sources/<xx>/<rest>.<元の拡張子>` | サムネイルに指定された画像の、元のファイルのコピー（`MediaItems.ThumbnailSourceFileName`）。失うと作り直せないため、サムネイルとは別の、常に今の保存先にあるフォルダーに置く。別の方法のサムネイルに変えたときと、登録を削除したときに消す。DB のバックアップには入らない |
| `temp/` | 一時作業フォルダ（Web ビューアの変換キャッシュ等。`PathConfig.TemporaryFolderPath` で変更可） |
| `log/.log` | Serilog 月次ローリングログ（タブ区切り）。メモリ上にも `AppLogBuffer`（上限 2000、Information 以上）を保持し、共有時は `UserInformationMasker` でユーザー名をマスク |
| `web-viewer-sessions.json` | Web ビューアのログインセッション（SHA-256 ハッシュのみ。詳細は [web-viewer.md](web-viewer.md)） |

### 未使用のサムネイルの削除（`UnusedThumbnailService`）

使わなくなったサムネイルは、登録を削除したとき、作り直しで置き換えたとき、登録を DB に保存できなかったときに、その場で消します。v1.1.1 以前に残ったもの、消せなかったもの、DB に保存する前に失敗・終了したときのものは残ります。すべての場合をその場で消そうとはせず、メンテナンス画面の「サムネイル」タブでまとめて削除します。

- **対象**: アプリが付ける名前と場所のファイル（書きかけの `.tmp` を含む）のうち、`MediaItems` の `ThumbnailFileName` と `ThumbnailSize` / `LargeThumbnailSize` の組み合わせに無いもの。サイズを変える前の古いファイルも含みます。`thumbnail-sources` にある元の画像のうち、`ThumbnailSourceFileName` に無いものも対象です。
- **除外**: 更新日時が、アプリの起動より後のもの。登録の途中で、まだ DB に保存されていないことがあるためです。
- **負荷**: 調べるときと削除の直前に、`MediaItems` の全件から 4 列を読みます。調べるときは、サムネイルと元の画像のフォルダもすべてたどります。このため、タブを開いただけでは調べず、「調べる」を押したときだけ行います。
- **削除**: ごみ箱には入れません。直前に DB を読み直し、読めない場合は何も消しません。`PathConfigModel.KeepsPreviousThumbnails` のときは、前の保存先の DB が使っているものも未使用に見えるため、確認画面で警告します。

---

## 2. 設定・状態ストアの安全な永続化

対象: `ConfigStore` / `StateStore`（`MediaDeck.Store/`）、`StoreFileWriter`、`SafeFileUtility`、`StoreAutoSaveService`。

- **読み込み時のリトライ**: 既存ファイルに対して `SafeFileUtility.ReadAllTextWithRetry` が `IOException` / `UnauthorizedAccessException` を最大 **10 回 × 200ms**（約 2 秒）リトライします。
- **読込不能時のフェイルセーフ**: リトライ後も読めない場合は `StoreFileUnreadableException` を送出し、`App.LoadStoreOrExit<T>()` が `StartupErrorReporter.Show`（Win32 `MessageBoxW`）で通知して **`Environment.Exit(1)`** します（既定値で上書きしてデータを失うことを防止）。
- **破損時の自動隔離**: JSON パース等で破損している場合は `SafeFileUtility.BackupCorruptedFile` で `.corrupted-yyyyMMdd-HHmmss[-N]` へ `CopyAtomic` 退避し、永続エラー通知を出して既定値で起動します。退避に失敗した場合は `_isCorruptedFileBackupPending = true` を立て、以後の保存直前（`ensureWritable`）に再退避を試み、失敗する限り上書き保存を阻止します。
- **原子的書き込み（`StoreFileWriter` + `SafeFileUtility.WriteAllTextAtomic`）**:
  - 同一ディレクトリの一時ファイル `<file>.<Guid:N>.tmp` へ UTF-8（BOM なし）で書き込み → `Flush(flushToDisk: true)` → `SafeFileUtility.MoveWithRetry(..., overwrite: true)` で置換します。
  - ウイルス対策ソフトなどが一瞬でも保存先を開いていると置換できないため、`MoveWithRetry` が **50ms 間隔で最大 20 回**（約 1 秒）試します。移動元がない・移動先が読み取り専用など、待っても成功しない場合はすぐに失敗させます。DB のバックアップと復元、名前の変更・移動を取り消すときの移動でも使います。
  - `_writeLock` と単調増加スナップショット番号により、明示保存（`Save`）とバックグラウンド自動保存（`AutoSaveAsync`）の間で古い内容が新しい内容を上書きしないよう保護します。
- **定期自動保存（`StoreAutoSaveService`）**: ウィンドウ復元完了後に開始し、**5 秒**間隔（`SaveInterval`）で UI スレッド上からスナップショットを取り、`_savedJson` と差分がある場合のみバックグラウンド保存します。終了処理の最初に停止します。

---

## 3. SQLite DB 管理（マイグレーション・書き込み直列化・バックアップ/復元）

### 3.1 初期化とマイグレーション

詳細なスキーマ変更手順は [../.agents/skills/db-migration/SKILL.md](../.agents/skills/db-migration/SKILL.md) を参照してください。

- `DatabaseMigrationRegistry`: `InitialVersion = 1`, `DbVersionRecordId = 1`, `LatestVersion = 20`（`Migration002`～`Migration020`）。
- 新規 DB（または 0 バイト）は `EnsureCreatedAsync` で最新スキーマを一括作成し、`DbVersions` に `LatestVersion` を登録します。
- 既存 DB が `currentVersion > LatestVersion` の場合は `DatabaseVersionTooNewException` を送出して起動を中止します（ダウングレード破損防止）。
- 未適用マイグレーションがある場合は、適用前に **`DatabaseBackupKind.BeforeUpdate`** のバックアップを `VACUUM INTO` で作成します（失敗時はマイグレーション中止）。
- 各ステップは 1 トランザクションで適用し、最後に `PRAGMA journal_mode=WAL;` を試みます（WAL 不可のドライブでは警告ログのみで継続）。

### 3.2 書き込み直列化（`DatabaseWriteCoordinator`）

アプリ全体の SQLite 書き込みを `AsyncLock` 1 本で直列化します。**ロックは再入不可**のため、重い I/O や画像処理はロックの外で行います。終了時は `StopAsync()` が新規書き込みを `OperationCanceledException` で拒否し、受付済み書き込みの完了を待機します。

### 3.3 バックアップ（`DatabaseBackupService` / `DatabaseBackupStorage`）

- 命名規約: `<dbName>.bak-v<version>-<yyyyMMdd-HHmmss>[-(manual|restore)][-<N>]`
  - `BeforeUpdate`: マーカーなし（マイグレーション前の自動作成）
  - `Manual`: `-manual`（メンテナンス画面から手動作成）
  - `BeforeRestore`: `-restore`（復元前の既存 DB 退避）
- `VACUUM INTO` で `pix.db.backup.tmp` へ整合性のあるオンラインコピーを作成し、完了後に `File.Move` で正式名にします。手動作成は `SemaphoreSlim(1,1)` で直列化し、削除はごみ箱移動（`IRecycleBinService`）です。
- 手動の作成・復元・削除は、メンテナンス画面（`MaintenanceWindow`）の「バックアップ」タブで行います。メンテナンス画面は手入れの種類ごとにタブを分けており、種類を増やす場合は `MaintenanceTab` に値を足し、`MaintenanceWindow.xaml` の `Case` と `Maintenance_Tab_<名前>` の文言（全言語）を追加します。ほかの画面から特定のタブを開くときは `MaintenanceWindowViewModel.SelectTab` を使います。

### 3.4 予約型復元とクラッシュリカバリ（`DatabaseRestoreService`）

```mermaid
sequenceDiagram
    participant UI as メンテナンス画面
    participant App as App / Startup
    participant RS as DatabaseRestoreService
    participant Mig as DatabaseMigrationService

    UI->>RS: CheckAsync (ReadOnly / quick_check(1))
    RS-->>UI: Restorable / TooNew / Unreadable
    UI->>RS: Reserve (pix.db.restore-request へファイル名のみ保存)
    UI->>App: RequestRestart()
    Note over App: 次回起動時（DB を開く前）
    App->>RS: InitializeDatabaseAsync()
    RS->>RS: pix.db.backup.tmp を掃除
    RS->>RS: FinishInterruptedReplacement (中断復元があれば完了)
    RS->>RS: restore.tmp へコピー・版検証・restore-request 先消し
    RS->>RS: 現 DB を journal_mode=DELETE で単一化し BeforeRestore へ退避（読み取れなければ corrupted へ）
    RS->>RS: restore.tmp を pix.db へ移動
    RS->>Mig: InitializeAsync()
    alt マイグレーション失敗
        Mig-->>RS: 例外
        RS->>RS: Undo (BeforeRestore を pix.db へ戻し再初期化)
    end
    App->>App: ReportRestoreResult()
```

- 復元予約ファイル（`pix.db.restore-request`）にはパストラバーサル防止のため**ファイル名のみ**を記録します。
- 入れ替え前に `pix.db.restore-request` を削除することで、クラッシュ時の無限復元ループを防ぎます。
- 予約を消してから既存 DB を退避するまでの間にクラッシュした場合（`pix.db` と `pix.db.restore.tmp` が存在・予約なし）は、`DiscardInterruptedReservation` が一時ファイルを消し、復元の失敗として知らせます。
- 今の DB が壊れていてバージョンを読み取れない場合も、復元を続けます。DB は `-wal` と一緒に `pix.db.corrupted-*` として残します（`KeepUnreadableDatabase`）。使用中で開けないだけの場合は、壊れているとはみなさず、復元を取り消します。判定は `DatabaseCorruption` にまとめています。
- 既存 DB 退避直後にクラッシュした場合（`pix.db` 不在・予約なし・`pix.db.restore.tmp` 存在）は、次回起動時の `FinishInterruptedReplacement` が自動で入れ替えを完了します。

### 3.5 壊れて起動できないとき（`DatabaseRecoveryGuide`）

復元の操作はメンテナンス画面にあり、起動できないと使えません。DB の破損（SQLite のエラーコード 11 と 26）で起動に失敗したときは、起動の失敗のメッセージに、DB のフォルダと、手でバックアップに戻す手順を表示します（Issue #533）。

- 案内するのは、中身を調べて復元できると分かったもののうち、最も新しいバックアップです（`DatabaseRestoreService.CheckAsync`）。
- 復元できるバックアップがなければ、そのことと、空の DB で始める方法を表示します。

---

## 4. 起動シーケンス

1. **`Program.Main`**（`MediaDeck/Program.cs`）:
   1. （`#if UNPACKAGED`）`VelopackApp.Build().SetAutoApplyOnStartup(false).OnRestarted(...).SetArgs(args).Run()`（自動適用による稼働中プロセス強制終了を防ぐため無効化）。
   2. `RuntimeArgumentsParser` で引数を整理し、`--base`（Unpackaged では `KeepOutOfAppDirectory` 適用後）を反映。
   3. `XamlCheckProcessRequirements()`。
   4. `AppLifeCycleManager.TrySetAsMainInstance()`（単一インスタンス制御キー `"MediaDeck-SingleInstance-Key"`）。既存インスタンスがあればアクティベーションを転送し、転送前に終了した場合は最大 5 回再試行。
   5. `Application.Start` で `DispatcherQueueSynchronizationContext` を設定して `new App()`。
2. **`App()` コンストラクタ**（`MediaDeck/App.xaml.cs`）:
   1. `BaseDirectory` 作成 → `BuildConfigureServices()`（Serilog・各プロジェクトの `AddGeneratedServices`・`AddDbContextFactory<MediaDeckDbContext>`・UI スレッドで `IUiDispatcher` 事前解決）。
   2. 未処理例外ハンドラ登録（キャンセルや終了時 `ObjectDisposedException` は Debug ログのみ）。
   3. `ConfigStore` 読み込み（失敗時は終了）。
   4. UI 初期化前の言語適用（Packaged / Unpackaged で `PrimaryLanguageOverride` を切り分け、Unpackaged は `ProcessUILanguageUtility.TrySet` も実行、設定された日付の形式と週の始まりを含めて `AppCultureResolver.Apply`）。
   5. `StateStore` 読み込み（エラーを適用済み言語で出せるよう言語適用後）。
   6. `InitializeComponent()`, `DispatcherShutdownMode = OnExplicitShutdown`, `AppDomain.ProcessExit` へ最終クリーンアップ登録。
3. **`App.OnLaunched`**:
   1. `SplashScreenWindow` を表示し、`ThumbnailFolderRelocationService.ResolveAsync` でサムネイルの場所を決めたあと（必要な場合だけ利用者に確認）、`InitializeAsync` を `Task.Run` で実行:
      - OpenStreetMap 用 `User-Agent` 設定、Shift_JIS エンコーディング登録
      - `DatabaseRestoreService.InitializeDatabaseAsync()`（復元→マイグレーション→WAL）
      - 一時フォルダ作成、`ConfigureFFMpeg()`
      - `ImageMagickResourceLimiter.Apply()` / `ImageMagickFormatRestriction.Apply()`
      - `ITagsManager.InitializeAsync()`、`BackgroundTasksModel.Start()`、`FileChangeMonitorService.StartMonitoring()`
   2. `WindowManager.RestoreWindows()`（最低 1 ウィンドウ 1 タブ保証・`SessionEndingHook.Attach`）。登録フォルダ 0 件なら `FolderManagerWindow` を自動表示。
   3. 起動失敗時は `StartupErrorReporter.Show` で例外種別ごとのメッセージとログフォルダを表示して終了（DB の破損では、バックアップから戻す手順を案内する。3.5）。
   4. スプラッシュを閉じた後、`StoreAutoSaveService.Start()` → 前回更新結果通知 → 復元結果通知 → サムネイルの場所の変更の通知 → `StartStartupFolderScan()` → `AppUpdateCheckScheduler.Start()` → `IWebViewerService.Initialize()`。

- **2 回目起動のリダイレクト**: 通常稼働中は新ウィンドウを開きます。終了処理中（`IsShuttingDown`）に受けた場合は `_isRelaunchRequested = true` として終了完了後に `AppInstance.Restart` します。

---

## 5. 終了・再起動・OS シャットダウン

終了経路は `App.RequestShutdown()`（通常）、`App.RequestRestart()`（復元再起動）、`App.ShutdownForUpdate(launchUpdater)`（Velopack 更新）の 3 つで、すべて `BeginShutdown` → `UpdateShutdownSequence.RunAsync` に集約されます（[background-worker.md](background-worker.md#アプリ終了時の停止) も参照）。

| 定数（`App.xaml.cs`） | 値 | 用途 |
| --- | --- | --- |
| `ShutdownProgressDelay` | `700ms` | 「終了処理中」ウィンドウを表示するまでの猶予 |
| `WorkerStopTimeout` | `6 秒` | 全バックグラウンド対象並列停止の上限 |
| `DatabaseStopTimeout` | `2 秒` | `DatabaseWriteCoordinator.StopAsync` の上限 |
| `DatabaseOptimizeTimeout` | `30 秒` | 終了時 `PRAGMA optimize` / `VACUUM` の上限 |
| `SessionEndingStopTimeout` | `2 秒` | OS シャットダウン時の停止上限 |
| `ShutdownWatchdogMargin` | `7 秒` | 各段階上限を超過した際の強制終了猶予 |

### 5.1 終了シーケンスの 3 フェーズ

1. **Phase 1（クリーンアップ）**: `StoreAutoSaveService.Stop()` → 監視タイマー開始（初期 15 秒）→ サブウィンドウを閉じてメインウィンドウ入力無効化 → 入力したままの説明文などの保存を開始（`ITabScopeFactory.SavePendingEdits()`。DB の書き込みを締め切ると保存できないため）→ `GracefulShutdownService.StopAsync(6s, 2s)`：
   - 並列停止対象（10 件）: `FileChangeMonitor`, `UpdateCheckScheduler`, `WebViewer`, `VideoResumePosition`, `FileStatusUpdaterService`, `FileRegistrar.Worker`, `MetadataUpdater.Worker`, `ThumbnailRegenerationService.Worker`, `PreHashWorker`, `FullHashWorker`
   - 残存子プロセス終了: `ChildProcessUtility.KillChildren(["ffprobe", "ffmpeg"])`（親 PID と開始時刻で自プロセス子のみに限定）
   - `IMediaViewHistoryService.FlushAsync()`（ファイルを開いた履歴の保存待ち。Web ビューアから最後に届いた分も残すため、並列停止のあとに待つ）→ `DatabaseWriteCoordinator.StopAsync()`（合わせて 2 秒）
   - ストア保存・メディアエンジン停止後（起動に失敗した場合は、新しいバージョンの設定を消さないようストアを保存しない）、通常終了かつ正常停止時のみ `DatabaseMaintenance.OptimizeOnShutdown`（`PRAGMA optimize;`＋空きページ比率 `>= 0.25` なら `VACUUM;`）を最大 30 秒実行。その後 `SqliteConnection.ClearAllPools()`。
2. **Phase 2（引き継ぎ）**: 更新時は `launchUpdater()`（`WaitExitThenApplyUpdates`）、通常時は単一インスタンスキー解除後に必要なら `AppInstance.Restart`。
3. **Phase 3（終了）**: 全処理が正常停止していれば `_rootServiceProvider.Dispose()` し、`this.Exit()`。

### 5.2 OS シャットダウン / サインアウト（`SessionEndingHook`）

各メインウィンドウへ `SetWindowSubclass` で `WM_ENDSESSION (0x0016)` をフックし、`StoreAutoSaveService.Stop()` → `StopBackgroundWorkAsync(2s, 1s)`（最大 3.5 秒待機）→ ストア保存 → SQLite プール解放 → `Exit()` を同期的に行います。

---

## 6. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| エントリ・起動・終了 | `MediaDeck/Program.cs`、`MediaDeck/App.xaml.cs`、`MediaDeck.Composition/Startup/*`、`MediaDeck.Core/Services/Shutdown/*`、`MediaDeck/Services/SessionEndingHook.cs`、`MediaDeck/Services/StartupErrorReporter.cs` |
| 設定・状態ストア | `MediaDeck.Store/*`、`MediaDeck.Core/Services/AutoSave/*`、`MediaDeck.Common/Utilities/SafeFileUtility.cs` |
| DB 管理・バックアップ/復元 | `MediaDeck.Core/Services/Database/*`、`MediaDeck.Composition/Database/Migrations/*` |
| ログ | `MediaDeck.Core/Services/Logging/*` |
| テスト | `MediaDeck.Core.Tests/Services/Database/*`、`MediaDeck.Core.Tests/Services/Shutdown/*`、`MediaDeck.Core.Tests/Stores/*` |
