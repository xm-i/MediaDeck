# MediaDeck AI Assistant Rules (AGENTS.md)

このファイルは、AIアシスタント（Agent）が MediaDeck プロジェクトでコードを読み書きする際の**基本ルールとコンテキスト**を定義するものです。AIアシスタントはこのファイルの内容を優先して遵守します。

## 1. プロジェクトの概要と方針
- **プロジェクトの目的**: Windows向けのメディア管理アプリケーション（画像、動画、PDF、アーカイブファイルなどを一元管理）。
- **コミュニケーション**: AIアシスタントとのチャットおよびすべての回答（実装プラン `implementation_plan.md` 等を含む）は**「日本語」**で行うこと。
- **Git操作の制限 (重要)**: ユーザーからの明示的な指示がない限り、リポジトリの状態や履歴を変更するGit操作（`git add`, `git commit`, `git push`, `git pull`, `git checkout`, `git switch`, `git reset`, `git revert`, `git rebase`, `git merge`, `git stash`, ブランチ・タグの作成/削除/変更、および GitKraken MCP 等の Git 関連ツールによる変更操作など）を勝手に行わないこと。
  - **参照系操作の許可**: `git status`, `git diff`, `git log`, `git show`, `git blame`, 一覧確認のみの `git branch` / `git tag` などの読み取り専用の参照操作（および対応する読み取り専用ツール）は、事前の許可なく実行してよい。
  - **明示的指示がある場合**: ユーザーが明示的に指示した場合は、指示された範囲のGit操作に限り実行してよい。
  - **クラウドのセッション**: Claude Code の Web 版など、作業用のブランチが割り当てられたクラウドのセッションでは、コンテナーが消えると変更が失われるため、頼まれた変更をそのブランチへコミットして push してよい。PR の作成・マージ、ほかのブランチへの push、履歴の書き換えには、明示的な指示が必要。
  - **PR のマージ**: マージを明示的に指示されたら、先にその PR のブランチを 1 コミットにまとめ、そのあと GitHub の「Create a merge commit」で取り込んで、マージコミットを残すこと。まとめるために必要な、そのブランチの履歴の書き換えと強制 push は、マージの指示に含まれる。「Squash and merge」と「Rebase and merge」は、マージコミットが残らないため使わない。
- **Issue と PR の書き方**: Issue や PR を作るとき、本文や題名を直すとき、調査の結果や決まった方針を書くときは、`.agents/skills/issue-and-pr/SKILL.md` を読み、そのひな形とルールに従うこと。Issue は問題の影響と案を見て方針を決められるように、PR はユーザーが動作を確かめられるように書く。
- **事前承認が必要な変更 (重要)**: 以下の変更を行う場合は、コードやプロジェクトファイルを編集する前に、**実施内容をユーザーへ提示し、明示的な実施承認を得てから**着手すること。
  - **DBマイグレーションが発生する変更**: スキーマ変更（テーブル・カラム・インデックス・制約の追加/変更/削除）およびマイグレーション処理の追加・変更。特に、変更内容（対象テーブル・カラム・インデックス・DDL 等）、既存 DB からの移行方針、データ保持・ロールバック上の注意点、影響範囲を提示して承認を得ること。
  - **保存する内容が変わる変更**: DB 以外も含め、アプリがファイルなどに保存して次回以降に読むものすべてが対象。設定（`MediaDeck.config`、`Stores/Config/`）、状態（`MediaDeck.states`、`Stores/State/`）、DB の既存の列に入れる値、サムネイル、Web ビューアのセッションなどで、項目の追加・削除・名前や型の変更、既定値・値の意味・保存する単位の変更、ファイルの形式・名前・場所の変更を行う場合。項目を 1 つ足すだけでも対象とする。保存する項目の名前・型・既定値・保存先、その項目が必要な理由と保存しない場合の代替、既存のファイルを読んだときの扱い（項目がない場合・古い値の移行）、古い版のアプリで開いた場合の影響を提示して承認を得ること。保存する内容が変わらない変更（読み書きの処理の整理など）は対象外。
  - **参照ライブラリの追加**: 新規 NuGet パッケージ、プロジェクト参照、外部バイナリ/DLL 等の参照追加。追加するライブラリ名（およびバージョン）、追加先のプロジェクト、追加理由・用途、既存ライブラリでの代替可否、ライセンスや配布サイズ・対応プラットフォーム（`win-x64` / `win-arm64`）への影響などを提示して承認を得ること。
  - **パフォーマンスに悪影響のある変更**: 処理が重くなる、またはその恐れがある変更。例: DB の問い合わせで行ごとにアプリ側（C#）の関数を呼ぶ・インデックスが使えなくなる・全件を読み込むようになる、ファイル I/O や画像・動画の処理が増える、UI スレッドでの処理が増える、メモリ使用量が大きく増える。変更内容、遅くなる処理と影響の大きさの見込み（可能なら計測結果）、代わりの方法を提示して承認を得ること。

## 2. 技術スタック
- **言語・フレームワーク**: C#, .NET 11, WinUI 3 (Windows App SDK)
- **アーキテクチャ**: MVVMパターン
- **データベース**: SQLite (Entity Framework Core)
- **主要なライブラリ**: Magick.NET, MetadataExtractor, FFMpegCore, FlyleafLib（PDF はライブラリを使わず、Windows 標準の `Windows.Data.Pdf` で描画する）
- **リアクティブ・状態管理**: R3
- **設定ファイル管理**: GenJsonConfig
- **ロギング**: Serilog

## 3. コーディング規約とアーキテクチャルール
### プロジェクト構成とファイル定義
ソリューションは以下のマルチプロジェクト構成（16プロジェクト）で責務が分離されています。コードの配置や参照時は各プロジェクトの責務を厳守してください。

#### アプリケーション本体
- **`MediaDeck/`** (メインアプリケーション / WinUI 3):
  - View (XAML) とそのコードビハインド、UI固有のライフサイクル管理、ウィンドウ制御サービス（`WindowManager`, `WindowService` 等）、UIダイアログ（`Views/Dialogs/` の `ContentDialog`）を配置。
- **`MediaDeck.ViewModels/`** (ViewModel層):
  - アプリケーション全体の ViewModel（`MainWindowViewModel`, `TabViewModel`, セレクター各種, ペイン・ダイアログ ViewModel 等）。View と Model の調停を R3 でリアクティブに行う。
- **`MediaDeck.Core/`** (ドメインモデル・ビジネスロジック・サービス):
  - ファイル、フォルダ、タグ、検索条件、ソート条件などのコアモデル、リポジトリ、ドメインサービス（`FileRegistrar`, `FileChangeMonitorService` 等）を集約。
- **`MediaDeck.MediaItemTypes/`** (メディア種別コア拡張):
  - 画像 (`Image`)、動画 (`Video`)、PDF (`Pdf`)、アーカイブ (`Archive`)、フォルダグループ (`FolderGroup`)、不明 (`Unknown`) などのメディア種別ごとのプロバイダー（`IMediaItemTypeProvider`）、オペレーター（`IMediaItemOperator`）、ドメインモデル。
- **`MediaDeck.MediaItemTypes.UI/`** (メディア種別 UI 拡張 / WinUI 3):
  - 各メディア種別に対応する View / ViewModel（Viewer、サムネイルピッカー、一括サムネイル生成設定コントロール等）。
- **`MediaDeck.Composition/`** (共通契約・DI・システム共通設定・DB層):
  - アプリケーション全体の共通インターフェース（`Interfaces/`）、DI登録設定、定数（`Constants/`）、状態モデル・設定モデル（`Stores/State/`, `Stores/Config/`）。
  - データベース層（EF Core の `MediaDeckDbContext`、マイグレーション、エンティティ `Tables/`）もここに集約して管理する。
- **`MediaDeck.Store/`** (永続化ストア):
  - 設定（Config）や状態（State）のファイル永続化処理（`ConfigStore`, `StateStore`）、JSON シリアライザー。
- **`MediaDeck.Common/`** (共通基盤):
  - プロジェクト横断で使用される基底クラス（`DisposableBase` 等）とその基底インターフェース（`IDisposableBase`, `IModelBase`, `IViewModelBase`, `IServiceBase`）、共通ヘルパー、拡張メソッド。
  - 他の MediaDeck プロジェクトを参照しない最下層のプロジェクト。`Composition` 以上のプロジェクトから参照される側であり、`Composition`（DB 層を含む）への参照を追加しないこと。
- **`MediaDeck.WebViewer/`** (LAN 内 Web ビューア):
  - スマートフォン・タブレットのブラウザからライブラリを閲覧する、アプリのプロセス内で動く HTTP サーバー（ASP.NET Core Minimal API / Kestrel）。アクセス制御（トークン・PIN）、HTTPS 用の証明書（自己署名の作成・ファイルからの読み込み）、一覧・サムネイル・画像変換・ファイル配信の API、埋め込みリソースの画面（`wwwroot/`）を配置。
  - `Core` / `Composition` / `MediaItemTypes` を参照し、アプリ本体からは `IWebViewerService`（`Composition`）経由で利用する。画面の文言も `MediaDeck/Strings/` の `.resw`（`WebViewerWeb_` プレフィックス）で管理する。
- **`MediaDeck.Core.Tests/`** (ユニットテスト):
  - `MediaDeck.Core` を対象とした xUnit 単体テスト。

#### 自社製基盤ライブラリ・Source Generator (`lib/` 配下)
- **`lib/AutoDiAttributes/`**: `[Inject]` 属性による DI（依存性の注入）登録自動化 Source Generator。
- **`lib/GenJsonConfig/`**: `ReactiveProperty` や `ObservableList` に対応した JSON DTO / シリアライザー自動生成 Source Generator。
- **`lib/MediaDeck.Analyzers/`**: R3 の `AddTo(this.CompositeDisposable)` 漏れを静的解析で検出するカスタム Roslyn アナライザー（`RequireAddToAnalyzer` など）。単体テストは `lib/MediaDeck.Analyzers.Tests/`。

### 実装上のルール
- **コメント規約**: コメントは必ず「日本語」で記述すること。また、新規作成・編集したクラス、メソッド、プロパティには必ずXMLドキュメンテーションコメント（`/// <summary>...`）を付与すること。
- **MVVMパターンの遵守**: View (XAML) と ViewModel の分離を徹底する。コードビハインド（.xaml.cs）への記述は最小限にし、純粋なUI制御（アニメーションなど）のみに留める。
- **R3の使用 (非常に重要)**: 非同期処理、データバインディング、コマンドの実装には `R3` （Rxの代替）を活用する。`[ObservableProperty]` や `[RelayCommand]` といった CommunityToolkit のジェネレーターは使用せず、`ReactiveProperty` や `ReactiveCommand` 等でリアクティブに設計する。また、購読の解除漏れを防ぐため、`AddTo(this.CompositeDisposable)` を徹底すること。これにより、親オブジェクトの `Dispose` 時に全ての購読も破棄されるように設計する。
- **非同期購読には `SubscribeAwait` を使うこと**: `Subscribe(async _ => ...)` のような `async void` 相当の書き方は禁止。非同期処理が伴う購読は必ず `SubscribeAwait` を使用し、`AwaitOperation` を明示的に指定すること。
- **Disposeルール (重要)**:
  - すべてのViewModel、Model、Serviceは `DisposableBase` を継承する基底クラス（`ViewModelBase` / `ModelBase` / `ServiceBase`）を継承すること。
  - `IDisposable` を返す全てのメソッド呼び出し（`Subscribe`, `SubscribeAwait`, `new ReactiveProperty<T>()` 等）は、必ず `.AddTo(this.CompositeDisposable)` すること。
  - `Dispose(bool)` のオーバーライドで独自リソースを解放する場合は、必ず `base.Dispose(disposing)` を呼ぶこと。
- **設定管理**: アプリケーション設定は `GenJsonConfig` を利用して管理・永続化を行う。設定・状態など、保存する内容を変える場合は、**事前に実施内容をユーザーへ提示して実施承認を得る**こと（「事前承認が必要な変更」を参照）。
- **TabState拡張時の必須更新 (重要)**: `TabStateModel` / `SearchStateModel` / `ViewerStateModel` に新しい状態プロパティを追加した場合、必ず次の2箇所も同時に更新すること。
  - `TabStateModel.ApplyDefaultState`: `AppState.DefaultTabState` から新規 `tabState` へ初期値をコピーする処理を追加する（※新規タブ作成時に `MainWindowViewModel.AddTab` や `WindowManager` から本メソッドが呼ばれます）。
  - `TabViewModel.SubscribeDefaultTabStateSync`: タブ側変更を `AppState.DefaultTabState` へ反映する購読処理を追加する。
- **DBスキーマ変更時の必須更新 (重要)**: 既存 DB には `EnsureCreatedAsync()` が適用されないため、`MediaDeckDbContext` や `MediaDeck.Composition/Tables/` でスキーマ（テーブル・カラム・インデックス・制約等）を変更する場合は、**事前に実施内容をユーザーへ提示して実施承認を得た上で**、必ず `MediaDeck.Composition/Database/Migrations/` に `IDatabaseMigration` 実装を追加し、`DatabaseMigrationRegistry` の `LatestVersion` と `Migrations` を更新すること。仕組みと詳細手順は `.agents/skills/db-migration/SKILL.md` を参照すること。
- **FFmpeg と Flyleaf のバージョン整合性管理 (重要)**:
  - `FlyleafLib` は依存する `Flyleaf.FFmpeg.ABI` が要求する FFmpeg バージョン（DLL のメジャー番号および内部構造体レイアウト）に依存するため、`.github/workflows/release.yml` および `.github/workflows/release-store.yml` の FFmpeg ダウンロードに `latest` タグや動的解決を使用しないこと。
  - `FFmpeg-Builds/FFmpeg-Builds` のリリースは月中の日次ビルド（`autobuild-YYYY-MM-DD-...`）が直近約 14 日で自動削除される一方、**毎月末のビルド**は長期保持される。必ず `Flyleaf.FFmpeg.ABI` のバージョンと一致する**月末ビルドの固定 URL**（`gpl-shared` の `win64` / `winarm64`）を指定すること。GPL 版を使うのは、Web ビューアの動画の変換で libx264 を使うため（MediaDeck は GPL-3.0 のため組み合わせて配布できる）。`lgpl-shared` に戻す場合は、`THIRD-PARTY-NOTICES.md` と `MediaDeck.ViewModels/Help/licenses.json` の FFmpeg のライセンスもあわせて戻すこと。
  - `FlyleafLib` / `Flyleaf.FFmpeg.ABI` の NuGet パッケージを更新する際は、対応する FFmpeg バージョンを確認し、上記 2 ワークフローの `ffmpeg_url` と `ffmpeg_sha256`（配布元の `checksums.sha256` の値）、テスト用の `tools/setup-ffmpeg.sh` の SHA256（`linux64-gpl` の値）、ローカルの `MediaDeck/Assets/` 内 FFmpeg バイナリをあわせて更新すること。
  - FFmpeg の版を変えたら `python tools/update-ffmpeg-notices.py` を実行し、同梱するライセンス表記（`MediaDeck/Licenses/FFmpeg-components.txt`）を作り直すこと。
  - ワークフローでのダウンロードには `curl.exe -fL` と終了コード確認を行い、404 等の取得失敗を確実に検知すること。
- **ライセンス表記の更新 (重要)**: パッケージや外部バイナリを追加・削除した場合は、間接的に入るものも含めて、次の 2 箇所を同時に更新すること。一覧にないパッケージと、2 箇所の食い違いは `RepositoryConsistencyTests` で検出される。
  - `MediaDeck.ViewModels/Help/licenses.json`: ライセンス情報画面の一覧。`Packages` に対象のパッケージ ID を、`LicenseText` に使っている版のパッケージまたはリポジトリにある著作権表示とライセンス文をそのまま書く（記憶や雛形から書かない）。
  - `THIRD-PARTY-NOTICES.md`: GPL-3.0 と両立するライセンスかどうかも確認して書く。
  - パッケージに付いているライセンス・表記のファイルは、ビルド時に `MediaDeck.csproj` の `AddPackageNoticeFiles` が出力の `Licenses` フォルダーへコピーするため、リポジトリには置かない。
- **リフレクションの禁止 (重要)**: 型のメンバーを名前で探して読み書き・呼び出しする実装（`GetField` / `GetMethod` / `Activator.CreateInstance` など）を新しく加えないこと。AOT コンパイルで気付かないうちに動かなくなり、非公開のメンバーに触れるとライブラリの更新でも壊れるため。ほかに方法がない場合は、実装する前にユーザーへ伝えて判断を仰ぐこと。`MediaDeckDbContext` の `HasDbFunction` に渡すメソッドの取得、アセンブリのバージョンや埋め込みリソースの取得、テストコードは対象外とする。
- **ロギング**: プロジェクト全体のログ出力には `Serilog` を使用する。
- **DIとサービス管理**: `AutoDiAttributes` などを活用してDIの自動登録を行い、コンポーネント間は疎結合に保つ。
- **R3/ObservableCollectionsのバインディング (非常に重要)**: `ObservableList<T>` や `ObservableDictionary<K, V>` はそのままでは WinUI 3 の UI にバインドできません。ViewModel では `.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)` を使用して、UI スレッドへの同期を伴う `INotifyCollectionChangedSynchronizedViewList<T>` 等に変換して公開してください。
- **コーディングスタイル**: プロジェクトルートの `.editorconfig` に定義されているルールを遵守すること。コードを記述・修正する際は必ずこれらのルールに従うこと。
- **x:Bind を優先すること**: XAML のデータバインディングでは `{Binding}` ではなく `{x:Bind}` を使用すること。型安全性とパフォーマンスの観点から `{x:Bind}` を優先し、`{Binding}` への安易な変更は禁止する。
- **サイズと余白の統一**: XAML の `FontSize` に数値を直接書かず、`Views/Resources/Styles/Sizes.xaml` のトークン（文字は `CaptionFontSize` / `BodyFontSize` などの Fluent 書体ランプ、アイコンは `IconSizeXSmall` 〜 `IconSizeHero`）を `StaticResource` で参照すること。文字サイズは 12 未満にしない。`Margin` / `Padding` / `Spacing` / `RowSpacing` / `ColumnSpacing` は 4px 刻みの値を使い、細かい調整にだけ 0 / 1 / 2 を使ってよい。角丸 (`CornerRadius`) は、コントロールには `ControlCornerRadius`（4）、カードやパネルには `OverlayCornerRadius`（8）を `StaticResource` で参照し、ピル型（バッジ・チップ）だけ高さの半分の値を直接書くこと。ウィンドウの中身の下地は `WorkspaceBackgroundBrush` にし、その上の一覧・編集欄・カードは `PaneSurfaceStyle`（`Border`）で囲むこと。メイン画面だけは囲まず、ビューアの面を `ViewerCanvasBrush`、左右のペインの面を `ContentSurfaceBrush` にして、境目は 1px の線（動かせる境目は `PaneSplitterStyle` / `PaneEdgeSplitterStyle`）で区切ること。
- **ボタンの見た目の統一**: アイコンだけのボタンには `IconButtonStyle`（切り替えボタンは `IconToggleButtonStyle`）、主な操作のボタンには `PrimaryButtonStyle` を指定し、文字のあるほかのボタンには何も指定しないこと。枠線・背景・余白・高さは `Views/Resources/Styles/Controls.xaml` でまとめて決めているため、ボタンごとに書かないこと。アイコンだけの部品には、名称だけのツールチップを付け、カーソルを乗せたらすぐに出すこと。添えてよいのはショートカットキーだけで、使い方などの説明は入れない。`IconButtonStyle` などのスタイルを使わない部品には、`helpers:QuickToolTip.IsEnabled="True"` を直接付ける。
- **国際化 (i18n) の遵守 (重要)**:
  - UI上の文字列（ラベル、ツールチップ、プレースホルダー等）は、直接ハードコードせず、必ずリソースファイル（`.resw`）に定義すること。
  - 対応言語は日本語 (`ja`)、英語 (`en`)、簡体字中国語 (`zh-Hans`)、繁体字中国語 (`zh-Hant`)、韓国語 (`ko`)、ドイツ語 (`de`)、スペイン語 (`es`)、フランス語 (`fr`)、ポルトガル語（ブラジル） (`pt-BR`)、ロシア語 (`ru`)、イタリア語 (`it`)。キーを追加・変更・削除した場合は、日本語リソースを正として他のすべての言語の `Resources.resw` も同時に更新すること（`MediaDeck` と `MediaDeck.MediaItemTypes.UI` の両方）。キー・プレースホルダー・改行数の食い違いは `RepositoryConsistencyTests` で検出される。手順と運用方針は `docs/localization.md` を参照すること。
  - README も同じ 11 言語で用意している（英語は `README.md`、他の言語は `docs/readme/README.<言語>.md`。日本語版が正）。内容を変える場合は、すべての言語を同時に更新すること。
  - XAML要素のローカライズには `x:Uid` を使用すること。リソースキーは `Uid名.プロパティ名` （例: `MyButton.Content`, `MyControl.ToolTipService.ToolTip`）の形式で定義する。
  - **Windowクラスの注意点**: WinUI 3の `Window` 要素は `x:Uid` による `Title` プロパティの設定をネイティブにサポートしていない（ビルドエラーの原因となる）。ウィンドウタイトルをローカライズする場合は、コードビハインドで `IStringProvider` を使用して `this.Title` に直接代入すること。
  - ViewModelやビジネスロジック内で文字列が必要な場合は、`IStringProvider` をコンストラクタで注入して使用すること。
  - リソースキーは、機能や領域が判別しやすいプレフィックスを付けること（例: `TagManager_`, `Config_`, `StatusBar_`）。
- **コード変更後の自己レビューと修正 (重要)**: コードの作成・変更を行った際は、作業を完了する前に必ず変更差分（`git diff` 等）と周辺コードを自己レビューし、問題や改善点が見つかった場合は必要な修正・テスト追加まで実施すること。自己レビューでは以下の観点を確認する。
  - **正確性・競合・エッジケース**: 要件漏れ、境界値・例外系、並行処理や非同期実行による競合状態（Race Condition）、DB と実状態・UI 状態の不整合リスク、リソース解放漏れ（`Dispose` / `AddTo`）がないか。
  - **パフォーマンス・安全性**: 不要な全件クエリや過剰なファイル I/O、例外時のロールバックやエラー通知の考慮漏れがないか。
  - **可読性・保守性・規約準拠**: 責務が肥大化したクラス/メソッドや重複ロジックが残っていないか（単一責務の小さなメソッドや共通ヘルパーへ整理されているか）、日本語コメント・XML ドキュメントコメント・i18n 等の本ファイル内ルールを満たしているか。
  - **テストの網羅性**: 変更仕様および重要な境界条件・競合シナリオがテストで検証されているか。
- **作業完了前の検証 (重要)**: 作業を終了する前に、必ず `dotnet build`、`dotnet test`、および `dotnet format` を実行し、ビルドエラー、テスト失敗、フォーマット違反がすべて解消されていることを確認すること。
  - **.NET 11 がない環境（クラウドのコンテナーなど）**: 先に `bash tools/setup-dotnet.sh` を実行する。.NET SDK の配置、サブモジュールの取得、パッケージの復元までを行う（1 分ほど）。.NET の通常の配布元に接続できない環境でも使える。
  - **Linux での検証**: WinUI のプロジェクト（`MediaDeck` と `MediaDeck.MediaItemTypes.UI`）は Linux ではビルドできない。次の 2 つを push 前に実行し、アプリ本体のビルドは push 後に CI（`build-windows.yml`）の結果で確認する。
    - `dotnet test MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release`
    - `dotnet format --verify-no-changes --no-restore`
  - **警告を残さない**: CI の `build-windows.yml` は、C# と XAML のコンパイラ・アナライザーの警告（`CS` / `CA` / `MD` / `WMC` など）が 1 件でもあると失敗する。
  - **ルールの自動検査**: `SubscribeAwait` の `AwaitOperation`、XAML の文字サイズと余白、手順書のリンクなどは `RepositoryConsistencyTests` が検証する。違反が見つかったら、検査に例外を加えて通さず、コードを直すこと。
  - **Claude Code のフック**: `.claude/settings.json` により、編集した `.cs` の空白と改行は自動で直る。命名や using などは直らないため、`dotnet format` の実行は必要。
- **画面の変更の確認**: CI の `screenshots.yml` は、アプリを起動して画面の画像を撮る。PR では自動で動かないため、AI アシスタントが見た目の崩れを心配したときにだけ実行すること（例: 配置・サイズ・色・テーマの変更、共通スタイルの変更、文言が長くなる変更）。画面を変えるたびに実行する必要はない。
  - **撮る範囲**: **変えた画面だけ**を指定する（数画面なら 6 分ほど）。直してから撮り直すときも同じ。すべての画面（約 200 枚、15 分ほど）を撮るのは、共通のスタイル・テーマの色・共通の部品・メインウィンドウの枠など、影響する画面を挙げきれない変更のときだけにする。色に関わらない変更なら、テーマも片方だけでよい。
  - **実行**: 確かめたい変更を push したあと、`gh api -X POST repos/xm-i/MediaDeck/actions/workflows/screenshots.yml/dispatches -f ref=<ブランチ名> -f "inputs[scenes]=main-tags,tag-manager" -f "inputs[themes]=light"` を実行する。`inputs` を付けなければ、すべての画面を両方のテーマで撮る。画面の名前は、`tools/screenshots/take.ps1` の手順（`Step`）か画像（`Save-Picture`）の名前で、`main-calendar-*` のようにまとめても指定できる。
  - **確認**: 終わったら `python tools/screenshots/fetch.py <PR の番号 | ブランチ名>` で画像を取り出す。一部だけの撮影では、その範囲も表示される。撮っていない画面まで確かめたとは書かないこと。表示されるコミットが確かめたいものであることを確認し、画像を**実際に開いて見て**、崩れ・重なり・文字切れ・色のずれがないことを確かめる。見たい画面が撮影の対象になければ、`tools/screenshots/take.ps1` に足す。
- **実物のファイルでの確認**: 写真・RAW・動画・PDF などの実物で動作を確かめるときや、サンプルを追加するときは、開発用 PC のサンプルライブラリ（`C:\Users\admin\MediaDeckSample`）を使うこと。構成と追加の手順は `.agents/skills/sample-library/SKILL.md` を参照すること。

## 4. CHANGELOG とバージョンアップ
- 新バージョンのリリース準備（バージョン番号・CHANGELOG の更新）は、`.agents/skills/version-bump/SKILL.md` を読み、その手順とルールに従うこと。手順はこのファイルに書き写さず、手順書だけを直すこと。
- CHANGELOG は**一般ユーザー向け**に、11 言語すべて（英語は `CHANGELOG.md`、他の言語は `docs/changelog/CHANGELOG.<言語>.md`。日本語版が正）を同じ変更で更新する。書くのはバージョンアップのときで、機能の変更ごとには書かない。

## 5. 開発者向けドキュメント（docs/）
- `docs/background-tasks.md`: バックグラウンド処理ごとの起動契機・流れ・依存関係
- `docs/background-worker.md`: `BackgroundWorker<TItem>` 共通基盤・優先度制御・アプリ終了時の停止
- `docs/cloud-only-files.md`: 中身がクラウドにしかないファイル（OneDrive など）を、いつダウンロードし、いつしないか
- `docs/web-viewer.md`: LAN 内 Web ビューア（アクセス制御・HTTPS 証明書・HTTP API・HLS 変換・フロントエンド）
- `docs/build-and-release.md`: ビルド構成・CI ワークフロー・配布・自動更新・FFmpeg 管理・自動スクリーンショット撮影
- `docs/winget.md`: winget での配布（仕組み・決めごと・トークンの準備・失敗したときの対応）
- `docs/media-item-types.md`: メディア種別拡張（全 6 種別の仕様・DI/UI 解決・拡張チェックリスト）
- `docs/search-and-query.md`: 検索条件（`prop.` / `meta.`）・クエリ実行・SQLite 制約・プリセット設定
- `docs/data-and-lifecycle.md`: データ配置・ストア永続化・DB バックアップ/予約型復元・起動と終了
- `docs/localization.md`: 多言語対応（11 言語）の運用方針・用語集・翻訳ルール
- `docs/sonarqube.md`: SonarQube / Jenkins 連携と Connected Mode 設定
- `docs/known-issues.md`: 直さないと決めた既知の問題の一覧（影響・原因・直さない理由）
- `docs/window-memory-leak.md`: 閉じたサブウィンドウがメモリに残る既知の問題（Issue #385）
- `.agents/skills/`: DB マイグレーション（`db-migration`）、ユニットテスト（`unit-test`）、バージョンアップ（`version-bump`）、サンプルライブラリ（`sample-library`）、Issue と PR の書き方（`issue-and-pr`）の手順書。`.claude/skills/` は Claude Code がこれらを見つけるための入り口で、手順は書かない。手順書を追加・改名したり、`name` や `description` を変えたりした場合は、入り口も同じ変更で直すこと（`RepositoryConsistencyTests` で検出される）

もし「定型的なビルド手順」「特定のテストの実行手順」「新規機能追加時の雛形作成手順」などをAIに自動で行わせたい場合は、プロジェクトルートに `.agents/workflows/` というディレクトリを作成し、その中に手順を書いたマークダウンファイル（例：`build_step.md`）を配置することができます。