# メディア種別拡張（MediaDeck.MediaItemTypes / .UI）

本ドキュメントは、画像・動画・PDF・アーカイブ・フォルダグループ・不明の 6 種別を扱う `MediaDeck.MediaItemTypes` および `MediaDeck.MediaItemTypes.UI` のアーキテクチャ、種別ごとの固有仕様、そして拡張手順をまとめたものです。

> 記載内容は `develop` ブランチ（コミット `508f803f` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. 全体構成とコア契約

### 1.1 列挙型

- `MediaType`（`MediaDeck.Composition/Enum/MediaType.cs`）: `Image = 0`, `Video = 1`, `Pdf = 2`, `Archive = 3`, `FolderGroup = 4`, `Unknown = 99`
- `FileHealthStatus`（`MediaDeck.Composition/Enum/FileHealthStatus.cs`）: `Normal = 0`, `ReadError = 1`, `NotRead = 2`（クラウドにしかないため中身を読んでいない。[cloud-only-files.md](cloud-only-files.md)）
- `ExecutionType`（`MediaDeck.Composition/Enum/ExecutionType.cs`）: 実行プログラムの設定が、外部プログラム（`External`）か、MediaDeck の中で開くこと（`Internal`）かの区別（3.3 節）

### 1.2 主要インターフェース（`MediaDeck.Composition/Interfaces/MediaItemTypes/`）

| インターフェース | 役割 |
| --- | --- |
| `IMediaItemTypeProvider` | パス判定（`IsTargetPath`）、ディスク状態取得（`GetPathStatus`）、DB 関連テーブルの `Include`（`IncludeTables`）、実行（`ExecuteAsync`, `CanPassStartPosition`） |
| `IMediaItemFactory` / `IMediaItemFactoryOf<TViewModel>` | `Operator`・`Model`・`ViewModel`・`ThumbnailPickerViewModel`・`BulkThumbnailConfigViewModel`・実行設定の生成と DB レコード反映 |
| `IMediaItemTypeService`（実装: `MediaDeck.Core/Services/MediaItemTypeService.cs`） | 全 `Provider` と `Factory` を束ね、パス/種別解決（未対応は `Unknown` フォールバック）と `IncludeTables` 連結を一元提供 |
| `IMediaItemModel` | 1 アイテムのメモリ表現（`Changed`, パス/サムネイル/`ThumbnailRevision`, 位置/タグ/メタデータ/撮影情報, `ExecuteFileAsync` 等） |
| `IMediaItemOperator` | 新規登録、エラーフォールバック登録、中身を読まない登録、再解析、読み込みエラー・ダウンロード失敗の記録、メタデータ更新、使用回数/説明更新 |
| `IThumbnailRegenerator` | UI 非依存のサムネイル再生成（`ThumbnailRegenerationService` から呼ばれる） |
| `IExecutionProgramObjectModel` | 外部プログラムと「MediaDeck 内で開く」の設定（`[GenerateJsonConfigDto]`、3.3 節） |
| `IMediaItemViewModel` / `IThumbnailPickerViewModel` / `IBulkThumbnailConfigViewModel` | View 側で束ねる ViewModel 契約 |
| `IExecutionProgramConfigViewModel` | 外部プログラムの追加・編集ダイアログの ViewModel 契約。入力は下書きとして持ち、`Save` を呼ぶまで設定を変えない |

---

## 2. DI 登録・ライフタイム・プラットフォーム分離

### 2.1 `[Inject]` 登録パターン（AutoDiAttributes）

`MediaDeck/App.xaml.cs` が各プロジェクトの `DIRegistration.AddGeneratedServices` を呼び出します。

- `*MediaItemTypeProvider`: `[Inject(Singleton)]` および `[Inject(Singleton, typeof(IMediaItemTypeProvider))]`
- `*MediaItemFactory`: `[Inject(Scoped, typeof(IMediaItemFactory))]` および `[Inject(Scoped, typeof(IMediaItemFactoryOf<*MediaItemViewModel>))]`
- `*ThumbnailRegenerator`: `[Inject(Singleton, typeof(IThumbnailRegenerator))]`（`Unknown` には実装なし）
- `*MediaItemOperator`, `*ThumbnailPickerViewModel`, `*BulkThumbnailConfigViewModel`, `*ExecutionProgramObjectModel`, `*ExecutionProgramConfigViewModel`, `BaseThumbnailPickerModel`, `FolderGroupThumbnailPickerModel`, `ArchivePageReader`: `[Inject(Transient)]`

### 2.2 メモリリーク対策: `UntrackedInstance<T>`

`*MediaItemModel` と `*MediaItemViewModel` には **`[Inject]` を付けず**、`UntrackedInstance<T>.Create(IServiceProvider)`（`ActivatorUtilities.CreateFactory<T>` ベース）で生成します。DI コンテナのタブ用 `IServiceScope` が大量の `IDisposable` モデル/VM を保持し続けるリークを防ぐためです（全 6 種別を `MediaItemInstanceLifetimeTests` で検証）。

### 2.3 Windows / WinRT 依存の反転

`MediaDeck.MediaItemTypes` を Windows 非依存に保って Linux CI でテストできるようにするため、以下のプラットフォーム依存実装は `MediaDeck.MediaItemTypes.UI` 側でインターフェース登録しています。

- `IPdfDocumentOperator` → `PdfDocumentOperator`（`Transient`、WinRT `Windows.Data.Pdf` を使用）
- `IMediaEngineService` → `FlyleafEngineService`（`Singleton`、FlyleafLib の遅延ロードと終了時解放）

### 2.4 UI 解決機構（3 つの `DataTemplateSelector`）

専用の UI プロバイダーインターフェースはなく、`MediaDeck/Views/Resources/` の 3 つの `DataTemplateSelector` と `Resources.xaml` で `MediaType` ごとの XAML View を選択します。

1. `MediaItemDetailTemplateSelector`: 詳細ビューアと内部ビューア（共通部品の `MediaPreviewView` で表示。`*DetailViewerPreviewControlView`）
2. `MediaItemThumbnailPickerTemplateSelector`: サムネイル選択（`*ThumbnailPickerView`）
3. `BulkThumbnailConfigTemplateSelector`: 一括サムネイル生成設定（`*BulkThumbnailConfigView`）

グリッドのカードは種類ごとの View を持たず、`MediaDeck/Views/Controls/` の `MediaCardThumbnail`（サムネイルの四隅）と `MediaCardInfo`（サムネイルの下）が、設定で選ばれた項目（5.3 節）を並べます。種類ごとの違いは `MediaCardItemFormatter` が文字とグリフで表します。

プレビュー側の任意機能契約は `MediaDeck.MediaItemTypes.UI/Base/Views/` の `IDeferredDetailPreview`（遅延ロード昇格）、`ILinkableImagePreview`（並べて比較の拡大・移動連動）、`IPagedPreview`（ページ操作）、`ISeekablePreview`（シーク・コマ送り）、`IPlayablePreview`（再生・一時停止・音の有無）です。

---

## 3. 基底クラスと共通ヘルパー

### 3.1 `MediaDeck.MediaItemTypes/Base/`

- **`BaseMediaItemTypeProvider`**: `ScanConfig.TargetExtensions` による拡張子照合、`FileInfo` ベースの状態取得、`DefaultExecutionProgramObjectModel.BuildArguments` による起動。既定のプログラムがない場合と、`ExecutionType.Internal` のプログラムでは、`OpensInViewer` が真になり、起動せずに内部ビューア（`IInternalViewerLauncher`）で開きます。
- **`BaseMediaItemFactory<...>`**: DB レコードからモデルへの共通反映（`LargeThumbnailFilePath` 解決含む）。固有列は `ApplyMediaTypeSpecificProperties` をオーバーライドします。
- **`BaseMediaItemModel`**: `Initialize`, `Changed` 通知、`ExecuteFileAsync`（起動後に使用回数加算）。
- **`BaseMediaItemOperator` / `MediaItemAnalysisResult`**: 共通の DB 登録・重複/例外時の生成済みサムネイル削除・`Positions` 作成・`MediaCaptureInfoReader.ApplyTo`・`IFileHashUpdaterService.EnqueueHashUpdate`・祖先パス `IN` 照合による `GetIsUnderFolderGroup`・読み込みエラー登録（`RegisterFallbackErrorItemAsync`）・中身を読まない登録（`RegisterUnreadItemAsync`）・再解析（`ReanalyzeMediaItemAsync`: 成功時は登録済みのサムネイル・手動 GPS・`ThumbnailTime` 等を保持し、サムネイルが無い場合だけ作成）。
- **`BaseThumbnailPickerModel`**: `SafeFileUtility.WriteAllBytesAtomicAsync` で小/大サムネイルを原子的書き込み → モデル更新 → `IDatabaseWriteCoordinator` 経由で DB 更新 → 差し替えられた旧サムネイル削除。
- **`ThumbnailRegeneratorBase<TSettings>`**: 開始時にサムネイルサイズ設定をスナップショットします。現行維持の再生成（`settings == null`）では、Video / Pdf / Archive / FolderGroup の各 Regenerator は記録済みの再生位置・ページ・エントリ・アイテムがあれば手動で選んだサムネイルでも同じ位置から作り直します。記録がないときだけ `CanRecreateWithDefaultMethod`（未設定または自動生成のみ）で判定し、別画像を指定したサムネイルは作り直さないようにします（画像は常に元ファイルから作り直します）。
- **サムネイルの位置をランダムに選ぶ方法**: Video / Pdf / Archive / FolderGroup の個別（ピッカーの「ランダム」）と一括（「ファイルごとにランダム」）で使えます。選んだ位置は、手動で選んだときと同じ列（`ThumbnailTime` / `ThumbnailPage` / `ThumbnailEntry` / `ThumbnailItemPath`）に記録します。件数のあるものは `RandomEx.NextOtherIndex` / `NextOther`（`MediaDeck.Common/Extensions/`）で、ほかにあれば今と同じものを避けて選びます。
- **`BaseMediaItemViewModel`**: `ThumbnailFilePath`, `LargeThumbnailFilePath`, `BestThumbnailFilePath`, 不在/エラー/クラウドのみの表示、キャッシュバスター `?refresh={ticks}` 付き `RefreshThumbnail()`。
- **画像・サムネイル支援**:
  - `ThumbnailImageUtility`: Magick.NET で 1 回デコードから `AutoOrient()` → 大（拡大なし）→ 小の順に WebP（品質 85）を生成。CMYK は sRGB へ変換し（印刷用の大きなカラープロファイルは付けない）、透明な部分はそのまま残す（透明度の情報があっても実際には透明な部分がない画像からは取り除く）。Windows の「WebP 画像拡張機能」がなく WebP を表示できない PC では、透明な部分を白で塗った JPEG（品質 90）にする（`UseJpeg`）。どちらにするかは、起動時に `WebPDisplaySupport`（`MediaDeck/Services/`）が小さな WebP を実際に読み込んで決める。すでに作ったサムネイルは変換しない。
  - `ThumbnailFileName`（`MediaDeck.Composition/Utils/`）: サムネイルのファイル名の末尾を中身から決める。透明な部分があれば `-alpha.webp`、なければ `.webp`。画面は、この末尾だけで市松模様を敷くかどうかを判定する（一覧を表示するたびに画像の中身を調べないため）。JPEG（以前のバージョンや、WebP を表示できない PC で作ったもの）は `.jpg` で、作り直すまでそのまま使う。大小のファイル名は、フォルダーを除いて同じにする。
  - `ImageFileReader` / `RawImageFile`: RAW 26 拡張子を `MagickFormat.Dng` で `Ping` し、埋め込み `dng:thumbnail` が要求長辺の 95% 以上なら現像せず高速利用。富士フイルム斜め配列センサー補正や現像失敗時のプレビューフォールバックも内蔵。ファイルの先頭に形式の印がなく ImageMagick が判定できない `.ico` / `.cur` / `.tga` は、アーカイブの中の画像も含めて拡張子で読み、大きさの違う画像が入っているアイコンは最も大きいものを使います。
  - `ImageMagickResourceLimiter`（最大 65535px / メモリ 25% / ディスク 4 GiB）と `ImageMagickFormatRestriction`（SVG/MVG/PS/PDF/URL 等の危険形式を `Unregister`）。`App.xaml.cs` の起動初期化で適用します。
  - `DetailImageLoadPlanner`: 詳細画像の 3 段階読み込み（`Thumbnail` / `ViewportFitted` / `FullResolution`）。`.gif`/`.webp`/`.apng` はアニメ維持のため縮小デコードを無効化。

### 3.2 `MediaDeck.MediaItemTypes.UI/Base/`

- `UserControlBase<T>`: `ViewModel` 依存関係プロパティと `DataContext` の双方向同期。
- 共通コントロール: `ThumbnailImage`（表示物理 px で小/大サムネイル自動切替。枠への合わせ方は `ThumbnailConfigModel.FitMode` に従い、`DisableEnlargement` がオンなら画像と動画を元の大きさより拡大しない。カレンダーのマスは、ViewModel を持たないため別の `CalendarThumbnailImage` が表示し、同じ 2 つの設定に従う）、`ProgressiveThumbnailPreviewControl`（小→大への 2 レイヤー昇格）、`ThumbnailComparisonView`、`ThumbnailPreviewCard`、`ThumbnailPickerFooter`、`ThumbnailVisibleAreaOverlay`。
- **一覧で見える範囲の枠（`ThumbnailVisibleAreaOverlay`）**: `FitMode` が `Cover` のとき、「サムネイル選択」の現在・新しいサムネイルと動画プレビューに、一覧で実際に見える範囲の枠を重ね、切り取られる部分を暗くする。範囲の形は、ウィンドウを開いたときに、選んだファイルを一覧で表示していた枠の大きさ（`ThumbnailDisplayArea`）から `ThumbnailDisplaySelector.GetVisibleAspectRatio` で決める。グリッドの枠はウィンドウの幅で横長になり、リストと詳細の枠は正方形になるため、開いた場所によって形が変わる。
- **透明な画像の背景（`TransparencyBackground`）**: 透明な部分のある画像の下に、灰色の市松模様を敷く添付プロパティ。画像を囲む `Border` に `ThumbnailPath`（パスまたは URI）か `IsTransparent` を付けて使う。余白に模様が出ないよう、`Border` の大きさは画像に合わせる。色は、黒い線も白い線も見えるように、ライトとダークで同じにする。サムネイルを表示する場所を増やしたら、同じように付けること。

### 3.3 既定の開き方と外部プログラム（`ExecutionConfigModel`）

設定の「開き方と外部プログラム」ページ（`ExecutionConfigPage`）で、種別ごとに既定の開き方と外部プログラムを管理します。追加と編集は、全種別で共通の `ExecutionProgramDialog`（ViewModel は `DefaultExecutionProgramConfigViewModel`）で行います。

- **既定の決まり方**: `GetDefaultProgram` は、既定の印（`IsDefault`）のある設定、なければその種別の先頭の設定、1 件もなければ `null` を返します。`null` と `ExecutionType.Internal` は、どちらも MediaDeck の中で開きます。
- **「MediaDeck 内で開く」の設定**: 外部プログラムがあって既定の印がないと先頭の外部プログラムが既定になるため、MediaDeck を既定に保つには、`Internal` の設定に印を付けて残します。`ExecutionConfigModel` が、外部プログラムを登録したとき（`AddProgram`）、既定を MediaDeck に変えたとき（`SetDefaultProgram`）、既定の外部プログラムを削除して、ほかの外部プログラムが残っているとき（`RemoveProgram`）に、種別ごとに 1 件だけ用意します。画面では行に出さず、既定の開き方の選択肢として見せます。
- **「Windows の既定のアプリ」の設定**: 追加・編集ダイアログの「開くアプリ」で「Windows の既定のアプリ」を選ぶと、パスを空にした `External` の設定として保存し、Windows の関連付けで開きます。専用の項目は持たず、パスが空かどうかだけで区別します。以前の画面でパスを入れずに登録した設定も、同じものとして扱います。起動引数は渡せないため、位置を指定して開く操作には出しません。
- **引数の入力の手がかり（`ExecutionArgumentGuide`）**: 使えるプレースホルダー・代表的なアプリの引数・プレビューの見本を、種別ごとに返します。プレースホルダーを増やすときは、置き換える側の `ArgumentPlaceholderResolver` と、ここの両方を変えます。

代表的なアプリの引数は、次の説明に合わせています。足すときは、そのアプリの説明で確かめてから、この表にも書きます。

| アプリ | 引数 | 確かめた場所 |
| --- | --- | --- |
| VLC | `--start-time={seconds} {path}` | VideoLAN Wiki の VLC command-line help |
| mpv | `--start={seconds} {path}` | mpv のマニュアルの `--start` |
| MPC-HC | `{path} /start {ms}` | 以前の設定画面のヘルプから引き継いだもの（公式の説明では未確認） |
| SumatraPDF | `-page {page} {path}` | 公式サイトの Command-line arguments（ZIP・RAR・7z の画像も、本として開ける） |
| Adobe Acrobat | `/A "page={page}" {path}` | Adobe の Parameters for Opening PDF Files |
| PDF-XChange Editor | `/A "page={page}" {path}` | 公式ヘルプの Command Line Options |
| IrfanView | `{path} /fs` | 付属の i_options.txt |
| BandiView | `-fullscreen {path}` | 公式ヘルプのコマンドライン |

---

## 4. 全 6 メディア種別の比較と固有仕様

共通のサムネイル既定値（`ThumbnailConfigModel`）: 小 `300px`、大作成 `true`、大上限 `1920px`。

| 種別 | `MediaType` | 既定拡張子数 | DB 詳細テーブル | 主な解析/描画ライブラリ | 大サムネイル |
| --- | --- | --- | --- | --- | --- |
| `Image` | `0` | 20 | `ImageFiles`（現行は行未生成） | `MetadataExtractor`, `Magick.NET` | 作らない（元画像を使用） |
| `Video` | `1` | 16 | `VideoFiles` | `FFMpegCore`, `FlyleafLib` | 作成する |
| `Pdf` | `2` | 1（`.pdf`） | `PdfFiles` | WinRT `Windows.Data.Pdf` | 作成する |
| `Archive` | `3` | 3（`.zip`/`.7z`/`.rar`） | `ArchiveFiles` | `ZipArchive`, `SharpCompress` | 作成する |
| `FolderGroup` | `4` | なし（`Directory.Exists`） | `FolderGroupFiles` | 配下アイテムのサムネイルをコピー | 配下からコピー（なければ大小とも生成） |
| `Unknown` | `99` | 対象外 | なし | — | なし |

### 4.1 `Image`

- 既定拡張子（`ScanConfigModel`）: `.jpg`, `.jpeg`, `.png`, `.gif`, `.bmp`, `.tiff`, `.tif`, `.heif`, `.heic`, `.webp`, `.psd` ＋ RAW 9 種（`.arw`, `.cr2`, `.cr3`, `.dng`, `.nef`, `.orf`, `.pef`, `.raf`, `.rw2`）。`RawImageFile.RawExtensions` 自体は 26 種を認識するため、設定で拡張子を追加すれば RAW として扱えます。
- `ImageMetadataFactory` で形式別（JPEG, TIFF/RAW, CR3, RAF, HEIF/AVIF, PNG, BMP, GIF, ICO, PCX, PSD, Netpbm, RIFF, WebP）に抽出し、サイズ不明時のみ `ImageFileReader.ReadSize`（ImageMagick）で補完します。EXIF の向きを反映した表示サイズと位置情報は、JPEG・TIFF・HEIF/AVIF・PNG・WebP で共通の `ExifImageBase` が読みます。PNG のテキストチャンク（`tEXt` / `zTXt` / `iTXt`）は、`PNG-tEXt/parameters` のようにチャンクの種類とキーごとの項目に分けて登録します（以前の版で登録したファイルでは、メタデータを更新するまで `PNG-tEXt/Textual Data` にまとまったままです）。`tEXt` と `zTXt` の値は、UTF-8 として正しければ UTF-8、そうでなければ規格どおり Latin-1 として読みます。`ImageFiles` テーブルは定義済みですが現行 `ImageMediaItemOperator` は行を生成しません。
- サムネイル生成・サイズ取得・メタデータ取得の**すべて**が失敗した場合のみ登録失敗とします。
- ピッカーは元ファイルからの再生成のみ（別画像指定は非対応）。詳細ビューアは 3 段階読み込みと `ILinkableImagePreview`（`ImageComparisonView` での 2～4 枚並べて比較）に対応します。

### 4.2 `Video`

- 既定拡張子: `.avi`, `.mp4`, `.m4a`, `.mov`, `.qt`, `.m2ts`, `.ts`, `.mpeg`, `.mpg`, `.mkv`, `.wmv`, `.asf`, `.flv`, `.f4v`, `.webm`, `.ogm`。
- `FFMpegCore`（`FFProbe` 1 分・`FFMpeg.Snapshot` 2 分タイムアウト）で解析し、既定サムネイル位置は動画長の 20%（`VideoFiles.ThumbnailTime` に保存）。
- サムネイルのフレームは、`VideoMetadataFormatter.GetCaptureTimes` の順（求めた位置 → 映像の終わりの 0.5 秒前 → 先頭）に、取り出せるまで試します。1 コマだけの動画、曲のジャケット画像（`.m4a`）、映像が音声より短い動画では、求めた位置より後ろにフレームがないためです。`ThumbnailTime` には実際に取り出せた位置を保存します。
- 記録した画素を横に伸ばして表示する動画（1440x1080 を 16:9 で表示する録画番組など）のサムネイルは、伸ばした縦横比で作ります（`GetCaptureSize`）。`MediaItems` の幅と高さは、記録された画素数のままです。
- 撮影日時は、iPhone などが記録する `com.apple.quicktime.creationdate`（撮影した場所の時刻）を優先し、なければ `creation_time`（UTC）をローカル時刻に直して使います。
- 再生エンジンは `FlyleafLib.Controls.WinUI`（`FlyleafEngineService` で初回再生まで遅延ロード、60 秒アイドルで解放）。プレイヤーは動画を切り替えても使い回すため、`VideoPlayerControl` が動画を開くたびに再生速度・ループ・拡大率・表示位置を既定に戻します。
- 映像をクリックすると、再生と一時停止が切り替わります（`VideoDetailViewerPreviewControlView`）。あわせて、右ペインのプレビュー以外では Flyleaf の部品がフォーカスを受け取り、割り当てのあるキーをアプリより先に処理します。アプリの操作とぶつからないように、キー割り当ては `VideoPlayerControl.AllowedKeyBindingActions`（再生 / 一時停止・ミュート・音量・先頭と最後への移動・再生速度）だけを残します。
- 動画を開けなかったときは `VideoPlayerControl.OpenFailed` で知らせ、詳細ビューアがアプリ内の通知を出します。
- プレイヤーは一時停止や再生終了のあとも動画を開いたままにし、FFmpeg は削除の共有を許可せずにファイルを開くため、その間は Windows でファイルの名前の変更や移動ができません。`VideoPlayerControl` は動画を開いている間だけ `IOpenFileReleaseService` に登録し、`FileRelocator`（名前の変更・移動）と `FileRecycler`（ごみ箱へ移動）が、ファイルを動かす前に閉じさせます。閉じたあとは、同じ位置から再生できる待機状態に戻ります。解析などで短い間だけ動画を開く ffprobe と ffmpeg とぶつかったときは、`FileRelocator` が 3 秒ほど試し直します。
- **レジューム再生（`VideoResumePositionService` / `VideoResumePolicy`）**: `UiConfigModel.ResumeVideoPlayback` 有効時、動画長 5 分以上・位置 10 秒以上・残り 5% 超の条件でメモリ即時保持＋30 秒間隔または停止/切替/終了時に `VideoFiles.ResumeTime` へ保存します（Web ビューアとも共有）。
- **再生が終わったあとの動き（`UiConfigModel.VideoEndAction`）**: 詳細ビューアと内部ビューアで、動画を最後まで再生したあとの動きを選べます（何もしない・閉じる・1 ファイルをループ・検索結果をループ）。
  - 「1 ファイルをループ」は、`VideoDetailViewerPreviewControlView` が動画を表示するたびに、プレイヤーのループを最初からオンにします。ほかの動きは、`VideoPlayerControl.PlaybackEnded` → `IPlayablePreview.PlaybackEnded` → `MediaPreviewView` の順に伝わり、次に行うことを `MediaPreviewViewModel.HandleVideoEnded` が決めます。
  - ループ再生がオンの動画と A-B リピート中は `PlaybackEnded` が発生せず、スライドショー中は何もしません。シークバーを押している間は、離すまで待ちます。
  - 「検索結果をループ」は、読み込み済みの一覧（`Library.Files`）の次の動画へ移ります。一覧にないファイル（閲覧履歴から開いたものなど）では何もしません。移った先を続けて 3 本開けなければ止めます（`MaxConsecutiveOpenFailures`）。
  - メニューやダイアログを開いている間と、詳細ペインに入力している間は、操作や入力の続きが次のファイルに効かないよう、何もしません（`MediaPreviewView.IsOperatingOnFile`）。
- **ホバープレビュー（`VideoHoverPreviewController` / `VideoHoverPreviewPolicy`）**: グリッドごとにプレビュー専用 `VideoPlayerControl` を 1 つ使い回し、サムネイルの枠（画像の周りの余白を含む）にカーソルを載せて 500ms でミュート・ループ再生を開始し、左右移動でスクラブ（4 DIP 閾値・150ms 間隔）します。映像はサムネイルと同じ合わせ方（`ThumbnailConfigModel.FitMode` と `DisableEnlargement`）で重ね、引き伸ばすかどうかが変わったときだけプレイヤーを作り直します。サムネイルの下の項目（`MediaCardInfo`）はツールチップを出す場所のため、載せても再生しません。
- 一括再生成は「秒指定」「% 指定」（既定 20%）「ファイルごとにランダム」。ランダムは動画の全体から選び、最初と最後も外しません（カメラで撮った動画を想定し、真っ黒な場面は避けません）。
- サムネイル選択のプレイヤーは、入力欄の時刻やランダムに選んだ位置に正確に合わせます（`VideoPlayerControl.IsSeekAccurate`）。シークバーの操作とほかの画面では、すぐに表示できる手前のキーフレームに合わせます。

### 4.3 `Pdf`

- 外部 PDF ライブラリは使わず、WinRT **`Windows.Data.Pdf`** を使用します。
- 解析とサムネイルの作成（`PdfDocumentOperator`）は、削除・名前の変更を妨げない共有モードで開いた `FileStream` を渡し、終わったらすぐに閉じます。`PdfDocument.LoadFromFileAsync` はメモリーが回収されるまでファイルを開いたままにするため使いません。
- 既定サムネイルは 1 ページ目（`PdfFiles.ThumbnailPage`、1 始まり）。`Metadata` に `PageCount` を保存します。一括再生成のランダムだけは、今のファイルのページ数を知るために、PDF を 1 回余分に開きます。
- 詳細ビューア（`PdfDetailViewerPreviewControlView`）は `PdfPageSession` で最大 3 ページキャッシュ、長辺上限 4096、15 秒アイドルで文書ハンドルを解放します。ホイール・`PageUp`/`PageDown`・`ShowPage`・進行方向優先先読みに対応します。描画できないページでは、前のページの絵を消して「このページを表示できません」と表示します。
- **最後のページからさらに進もうとしたとき（`PastEndTracker` / `PagedEndOverlay`。`Archive` と共通）**: 詳細ビューアと内部ビューアでは、`MediaPreviewView` が表示中のページを覆い、次のファイルを開くか閉じるかを選べるようにします。選んだことは保存しません。
  - プレビューの `IPagedPreview.PastEnd`（`PastEndTracker`）が「最後のページの先」にいるかどうかを持ち、`MediaPreviewView` は変わるたびに表示を出し入れします。`IsEnabled` を `true` にしたビューアだけで働くため、右ペインのプレビューは最後のページで止まります。スライドショー中は出しません。
  - ホイールを回し続けたり `PageDown` を押し続けたりして最後のページに着いたときは、そこで止まります。ホイールは 0.3 秒の間が空いたとき、キーは押し直したときに、新しい操作とみなします。
  - 次のファイルは、読み込み済みの一覧（`Library.Files`）で次にある PDF・アーカイブです（`MediaPreviewViewModel.GetNextPagedFile`）。ほかの種類と、なくなったファイル、読み込めなかったファイルは飛ばし、先頭へは戻りません。一覧にないファイル（閲覧履歴から開いたものなど）では「次のファイルを開く」を出しません。
  - 閉じられるビューア（`MediaPreviewView.IsClosable`。内部ビューア）では「閉じる」を、閉じられない詳細ビューアでは、全画面表示のときだけ「全画面表示を終える」を出します。
  - 1 ページだけのファイルでは、全画面表示のときを除き、ホイールをページをめくる操作には使いません。内部ビューアでは前後のファイルへ移り、詳細ビューアでは何もしません。

### 4.4 `Archive`

- `.zip` は `System.IO.Compression.ZipArchive`、それ以外（`.7z`, `.rar` 等）は `SharpCompress` を使用します。ZIP 爆弾対策として 1 エントリ最大 **1 GiB**（`ArchiveEntryReadLimitStream`）。
- 文字コードの印がない ZIP のエントリ名は、`ZipEntryNameEncoding` で UTF-8 として正しければ UTF-8、それ以外は Windows の言語の文字コード（日本語なら Shift_JIS）で読みます。macOS が入れる付加情報（`__MACOSX/` と `._` で始まるファイル）は、すべての形式で除きます。
- エントリ順は `ArchiveEntryNameComparer` による自然順ソート。画像エントリは `IMediaItemTypeService.IsTargetPath(fileName, MediaType.Image)` で判定します。
- `ArchiveFiles.ThumbnailEntry` は番号ではなく**エントリ名**で保存します。外部実行時に `StartPosition` がエントリ名で渡された場合は、自然順の 1 始まりページ番号へ変換して `{page}` に渡します。
- 詳細ビューアは `ArchivePageReader` / `ArchivePageCache`（LRU 最大 7 ページ・64 MiB）と 15 秒アイドル解放を使用します。`.7z` や `.rar` は開いている間に名前の変更や移動ができないため、動画のプレイヤーと同じく `IOpenFileReleaseService` に登録し、ファイルを動かす前にリーダーを閉じます。Windows が標準で読めない形式のページ（HEIC・PSD・TGA など）は、読めなかったときにだけ `DisplayableJpegConverter` で JPEG に変換して表示し、キャッシュも変換後の内容に置き換えます。透明度の情報を持つページには市松模様を敷きます。ページごとのサムネイルはないため、`ImageFileReader.HasAlphaChannel` でページの内容から判定します。JPEG に変換したページは、透明な部分が白くなります。読めないページでは、PDF と同じく「このページを表示できません」と表示し、1 ページ目が壊れていてもほかのページへめくれます。
- **ページの情報（`PreviewPageInfoView` / `PreviewPageInfoViewModel`）**: 詳細ビューアと内部ビューアでアーカイブを表示している間は、右上の「ページの情報」で、表示中のページのファイル名・解像度・ファイルサイズ・メタデータを画像の右に出せます。全画面表示では出しません。
  - 出している間だけ読み取ります。プレビューが `IPageInfoPreview.CurrentPage` で表示中のページ（`IPreviewPage`）を知らせ、`MediaPreviewView` が ViewModel に渡します。ページをめくると前の読み取りを取り消し、DB には保存しません。出しているかどうかも保存せず、起動したときは閉じています。
  - 内容は `ArchivePageSession.ReadPageInfoAsync` が、キャッシュにある元の画像から読み取ります。JPEG に変換したページと、キャッシュにないページでは、アーカイブから読み直します。アイドル解放などで閉じてあったリーダーは、読み終えたらすぐに閉じ直します。
  - メタデータの一覧（`MetadataItemsView`）は詳細ペインと共通で、値のコピーと全文の表示ができます。アーカイブ内のファイルは検索の対象ではないため、検索ボタンは出しません。

### 4.5 `FolderGroup`

- 拡張子ではなく `Directory.Exists(path)` で判定し、`FolderModel.IsGroupingRoot == true` の直下サブディレクトリが対象になります。
- `FolderGroupFiles.ThumbnailItemPath` は移動・改名に耐えるようルートからの相対パスで保存します。ランダムに選ぶときは、サムネイルのないアイテムを除きます。
- サムネイルは `FolderGroupThumbnailSource` が用意します。代表のアイテムのサムネイルが大小ともそろっていればコピーし、大きいサムネイルのコピー元がない場合（代表が画像のときや、設定のサイズを変えたあと）は、大小とも作ります。
- ハッシュ更新・移動/リネーム・ごみ箱移動・`GET_FILE_EXTENSION`・Web ビューアからは除外されます。
- **順序依存と `IsUnderFolderGroup`**:
  - 登録キューは並行数 1 で「配下ファイル → 直下ディレクトリ」の投入順に依存します（[background-tasks.md](background-tasks.md)）。
  - 一括サムネイル再生成は `ThumbnailRegenerationBatch` で `FolderGroup` を最後に並べ替えます。
  - 配下登録時の `GetIsUnderFolderGroup`、`FolderGroup` 登録時の配下一括更新、削除時の `FilesManager.RemoveFilesAsync` 再計算で `IsUnderFolderGroup` を維持します。
- 実行設定は `FolderGroupExecutionProgramObjectModel`（`[JsonConfigDerivedType("folder_group")]`）で、既定のプログラムがない場合と `ExecutionType.Internal` の場合は MediaDeck 内でフォルダ検索として開きます。

### 4.6 `Unknown`

- `IsTargetPath` は常に `false` でスキャン対象外です。未知の拡張子や未対応 enum 値に対する安全弁として使われます。
- `IThumbnailRegenerator` 実装はなく、ピッカーでの別画像ファイル指定のみ可能です。フィルター/スキャン/実行設定の選択肢からは除外されます。

### 4.7 `FileHealthStatus.ReadError` の共通フロー

- 登録・再解析時の共有違反は `FileRegistrar` が `500ms → 1000ms → 2000ms` でリトライし、なお失敗した例外（ファイル不在を除く）を `ReadError`・`ErrorMessage` 付きで登録して `IFileReadProblemReporter` で通知します。
- UI では不在オーバーレイ優先でエラーオーバーレイを表示し、`ResolveLargeThumbnailUri` は `null` を返します。ハッシュ更新・ホバープレビューからは除外され、一括再生成は `IncludeReadErrorItems` がオンのときだけ再試行します。

---

## 5. 拡張手順チェックリスト

### 5.1 既存の `MediaType` に拡張子を追加する場合

1. `MediaDeck.Composition/Stores/Config/Model/ScanConfigModel.cs` の既定 `extensions` 配列に追加（※新規インストール時の既定値。既存設定へは自動追加されません）。
2. 種別ごとの対応確認:
   - `Image`: `RawImageFile.RawExtensions`、`ImageMetadataFactory`、`DetailImageLoadPlan.AnimatedImageExtensions`、`ImageMagickFormatRestriction.DisabledFormatNames`
   - `Video`: 同梱 FFmpeg（`FFMpegCore`）と `FlyleafLib` の対応
   - `Archive`: `ArchiveFileReader.Open`（`ZipArchive` / `SharpCompress`）の対応
3. `MediaDeck.WebViewer/Media/MediaContentTypes.cs`（`BrowserImageExtensions`, `BrowserVideoExtensions`, MIME マッピング, `IsSafeInlineContentType`）。
4. `MediaDeck.Core.Tests` にテストを追加。
5. 11 言語 README（`README.md` / `docs/readme/README.*.md`）を更新。

### 5.2 新しい `MediaType` を追加する場合

1. **`MediaDeck.Composition`**: `Enum/MediaType.cs`、`Enum/CustomPropertyMediaTypes.cs`（使っていない次のビット）、`ScanConfigModel.cs`（拡張子ベースの場合）。詳細テーブルが必要なら事前承認を得た上で [../.agents/skills/db-migration/SKILL.md](../.agents/skills/db-migration/SKILL.md) に従いエンティティ・`MediaDeckDbContext`・マイグレーションを追加。必要なら `IMediaItemModel`・`MediaCaptureInfoReader`・`ThumbnailRegenerationSettings` を更新。
2. **`MediaDeck.MediaItemTypes`**: `<NewType>` 配下に `TypeProvider`・`Factory`（Model/VM は `UntrackedInstance<T>.Create`）・`MediaItemModel`（`[Inject]` なし）・`MediaItemOperator`・`ThumbnailRegenerator`・`MediaItemViewModel`（`[Inject]` なし）・`ThumbnailPickerViewModel`・`BulkThumbnailConfigViewModel` を追加し、`Base/` の反映箇所（`BaseMediaItemFactory`, `BaseMediaItemOperator`, `BaseThumbnailPickerModel`, `BaseThumbnailPickerViewModel`, `DefaultExecutionProgramConfigViewModel`）を更新。
3. **`MediaDeck.MediaItemTypes.UI`**: `*DetailViewerPreviewControlView`・`*ThumbnailPickerView`・`*BulkThumbnailConfigView`。WinRT/UI 依存はここに実装・登録。
4. **`MediaDeck.Store`**: 固有 `IExecutionProgramObjectModel` 派生型を追加した場合は `ConfigJsonSerializerContext.cs` に `[JsonSerializable]` を追記。
5. **`MediaDeck.Core`**: `MediaItemListQuery.cs`、`FilterItemDisplayHelper.cs`、`MediaTypeFilterItemObject.cs`、`MediaCardItemFormatter.cs`（種類のグリフ）、`CustomPropertyMediaTypeHelper.cs`、必要に応じ `FileChangeReconciler.cs` / `FileChangeTracker.cs`。
6. **`MediaDeck.ViewModels`**: `MediaTypeFilterCreatorViewModel.cs`、`ScanConfigPageViewModel.cs`、`PropertiesDetailViewModel.cs`、`BulkThumbnailConfigSectionViewModel.cs`、`ThumbnailPickerSelectorViewModel.cs`、`ViewerPaneViewModelBase.cs`。
7. **`MediaDeck`**: 3 つの `DataTemplateSelector`、`Resources.xaml`、`DetailPreviewHostHelper.cs`（`SupportsDeferredPreview`）。
8. **`MediaDeck.WebViewer`**: `MediaContentTypes.cs`、`WebViewerEndpoints.cs`、`WebViewerService.cs`、`wwwroot/index.html`、`wwwroot/app.js`。
9. **11 言語 `.resw`**: `MediaDeck/Strings/*`（`Group_MediaType_*`, `FilterCreator_MediaType_*`, `FilterItem_MediaType_*`, `WebViewerWeb_Type*` 等）および `MediaDeck.MediaItemTypes.UI/Strings/*`。
10. **テスト**: `MediaDeck.Core.Tests/MediaItemTypes/MediaItemInstanceLifetimeTests.cs` への追加と、Operator / Regenerator / Picker / BulkConfig の単体テスト追加。

### 5.3 表示できる項目を追加する場合

詳細ペイン・グリッドのカード・ファイルのツールチップ・ステータスバーに表示する項目は、設定の「表示する項目」ページで利用者が選びます（`DisplayItemsConfigModel`）。利用者が変えるまで設定は `null` のままで、初期状態は `DisplayItemCatalog` が決めます。変えた場所には項目が自動では増えず、新しい項目は「追加できる項目」に出ます。カスタムプロパティは、詳細ペインでは 1 つの項目（`CustomProperties`）にまとめて出し、カード・ツールチップ・ステータスバーではプロパティごとの項目（`CustomProperty:<ID>`。`DisplayItemIds.CreateCustomPropertyItemId`）として選びます。値は、カード・ツールチップ・ステータスバーのどれかに出す設定のときだけ一覧と一緒に読み込みます（[検索・ソートの設計](search-and-query.md)の 2.4 節）。項目ごとの設定をあとから足せるように、項目は ID だけの文字列ではなく、ID を持つクラス（`DisplayItemEntry`、位置も持つ `OverlayItemPlacement`）の配列で保存します。詳細ペインのお気に入りは、いつも評価の横に出すため、単独の項目にはしていません。

ツールチップの項目（`ToolTipItems`）は、グリッド・リスト・詳細・地図で共通です。1 つのファイルを表す部品に `MediaItemToolTip.MediaItem`（添付プロパティ）を付けると出ます。文字列はマウスカーソルが乗ったときに `MediaItemToolTipProvider` が作るため、一覧に並ぶファイルの分を前もって作りません。カレンダーのマスのように、件数だけを持ち 1 つのファイルに決まらない部品には付けません。

ステータスバーの項目（`StatusBarItems`）は、1 件だけ選択しているときに `SelectedFileInfoViewModel` が文字列にし、`StatusBarItemsPanel` が件数の右に 1 行で並べます。対象は詳細ペインと同じファイル（画像を並べて比較している間は、対象にしている画像）です。複数選択時は、設定にかかわらず件数と合計サイズを出します。個別ファイルの変更は購読せず、一括再解析などのまとまりが終わったときに作り直します。幅が足りないときは、ファイル名などの長さが変わる項目（`MediaCardItemFormatter.IsVariableLength`）を長いものから縮め、それでも入らない項目は右から隠します（計算は `ShrinkableRowLayout`）。

1. `DisplayItemIds.cs` に ID を追加します。ID は設定ファイルに保存されるため、あとから変えません。
2. `DisplayItemCatalog.cs` に、表示できる場所・初期状態・名前・アイコンを追加します。
3. 詳細ペインに出す場合は `FilePropertyListBuilder.cs`（1 件の値と、複数選択時の要約）、カード・ツールチップ・ステータスバーに出す場合は `MediaCardItemFormatter.cs` で値を文字にします。これらの値は一覧の読み込み（`MediaItemListQuery`）で取得済みのものだけを使い、ファイルごとにデータベースを読みません。
4. カードの高さは一覧全体で同じため、`MediaCardInfo` は値のないファイルでも行の高さを保ちます。どのファイルにも必ず値がある項目は、`MediaCardItemFormatter.AlwaysHasText` に加えます。

---

## 6. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| 契約・Enum・設定 | `MediaDeck.Composition/Enum/MediaType.cs`、`MediaDeck.Composition/Interfaces/MediaItemTypes/*`、`MediaDeck.Composition/Stores/Config/Model/ScanConfigModel.cs` |
| 種別解決サービス | `MediaDeck.Core/Services/MediaItemTypeService.cs` |
| 共通基底（コア） | `MediaDeck.MediaItemTypes/Base/*` |
| 各種別（コア） | `MediaDeck.MediaItemTypes/{Image,Video,Pdf,Archive,FolderGroup,Unknown}/*` |
| 共通基底・各種別（UI） | `MediaDeck.MediaItemTypes.UI/Base/*`、`MediaDeck.MediaItemTypes.UI/{Image,Video,Pdf,Archive,FolderGroup,Unknown}/*` |
| セレクター・リソース | `MediaDeck/Views/Resources/Resources.xaml`、`MediaDeck/Views/Resources/*TemplateSelector.cs` |
| テスト | `MediaDeck.Core.Tests/MediaItemTypes/*` |
