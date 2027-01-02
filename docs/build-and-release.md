# ビルド構成・CI・配布・自動更新・開発ツール

本ドキュメントは、MediaDeck のビルド構成（Packaged / Unpackaged）、CI ワークフロー、Store 版・ポータブル版・インストーラー版のリリースおよび自動更新、FFmpeg の固定バージョン管理、ならびに `tools/` 配下の開発・撮影ツールの仕組みをまとめたものです。

> 記載内容は `develop` ブランチ（コミット `508f803f` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. ビルド構成とプロジェクト設定

### 1.1 共通 MSBuild 設定

- **`Directory.Build.props`**:
  - `Deterministic=true`, `LangVersion=preview`, `Nullable=enable`, `AnalysisLevel=preview`, `EnableWindowsTargeting=true`
  - バージョン: `<Version>2.0.0</Version>`, `<AssemblyVersion>2.0.0.0</AssemblyVersion>`, `<FileVersion>2.0.0.0</FileVersion>`
  - `<WarningsAsErrors>$(WarningsAsErrors);MD0001</WarningsAsErrors>`: 独自 Roslyn アナライザー `lib/MediaDeck.Analyzers` の `AddTo` 漏れ警告（`MD0001`）をエラー化（アナライザー自身と `*.Tests` を除く全プロジェクトへ自動参照）。
  - `<PackageLicenseExpression>GPL-3.0-only</PackageLicenseExpression>`（外部サブモジュール `lib/AutoDiAttributes`, `lib/GenJsonConfig` は除外）。
- **`Directory.Build.targets`**:
  - 主要 NuGet パッケージのバージョンを `PackageReference Update` で一元管理（例: `Microsoft.WindowsAppSDK`, `Microsoft.EntityFrameworkCore.Sqlite`, `Velopack`, `FlyleafLib.Controls.WinUI`, `FFMpegCore`, `Magick.NET-Q16-AnyCPU`, `R3`, `Serilog`）。
  - 外部サブモジュールに `<SonarQubeExclude>true</SonarQubeExclude>` を付与。
- **`MediaDeck.slnx`**:
  - 16 プロジェクト、BuildType 4 種（`Debug`, `Debug-Unpackaged`, `Release`, `Release-Unpackaged`）、Platform 3 種（`x64`, `ARM64`, `x86`）。ただし `MediaDeck.csproj` の `<Platforms>` は `x64;ARM64`、`<RuntimeIdentifiers>` は `win-x64;win-arm64` です。
  - 下位プロジェクトは `Debug-Unpackaged` → `Debug`、`Release-Unpackaged` → `Release` にマップされます（`MediaDeck.Core.Tests`, `MediaDeck.Analyzers.Tests`, `MediaDeck.Analyzers` は `Release-Unpackaged` でも `Debug`）。
- **`.config/dotnet-tools.json`**: ローカルツールとして `dotnet-sonarscanner` のバージョンを固定（SonarQube の運用は [sonarqube.md](sonarqube.md) を参照）。

### 1.2 アプリ本体（`MediaDeck/MediaDeck.csproj`）の 4 構成

- ターゲット: `net11.0-windows10.0.26100.0`（最小 OS `10.0.17763.0`）、`UseWinUI=true`, `PublishTrimmed=False`, `AllowUnsafeBlocks=true`。
- プラットフォーム未指定または `AnyCPU` の場合は `x64` を既定にします。
- `DISABLE_XAML_GENERATED_MAIN` + `<DisableWinUISdkGeneratedMain>true</DisableWinUISdkGeneratedMain>` により `MediaDeck/Program.cs` の `Main` をエントリポイントにします。
- FFMpegCore の .NET 10+ 互換のため、`System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault=true` と `EnableSourceGenReflectionFallback=true` を設定しています。

| 構成 | `Packaged` | `WindowsPackageType` | `WindowsAppSDKSelfContained` | 追加定数 | `Velopack` 参照 | `PublishReadyToRun` | 使用マニフェスト |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `Debug` | `true` | MSIX | `true` | （`DEBUG`） | あり（設計時/restore 維持） | `False` | `Package.Dev.appxmanifest` |
| `Release` | `true` | MSIX / Store | `true` | — | **除外** | `False` | `Package.appxmanifest` |
| `Debug-Unpackaged` | `false` | `None` | `true` | `DEBUG;UNPACKAGED` | あり | `False` | — |
| `Release-Unpackaged` | `false` | `None` | `true` | `UNPACKAGED` | あり | `True` | — |

- `Properties/PublishProfiles/{win-x64,win-arm64}.pubxml`: `SelfContained=true`, `PublishSingleFile=false`。
- Windows App Runtime は、どの構成でも同梱します（`WindowsAppSDKSelfContained=true`）。PC に入っているものを使うと、`Microsoft.WindowsAppSDK` を上げた版への自動更新のあと、必要な版のランタイムがない PC で起動できなくなるためです。その分、配布物は zip で約 30 MB、展開後で約 80 MB 大きくなります。
- `app.manifest`: Windows 10 互換、`dpiAwareness=PerMonitorV2`。

### 1.3 パッケージマニフェスト

| 項目 | `Package.appxmanifest`（本番・Store） | `Package.Dev.appxmanifest`（Debug Packaged） |
| --- | --- | --- |
| `Identity.Name` | `xmi.MediaDeck` | `xmi.MediaDeck.Dev` |
| `PhoneProductId` | ストア本番用 GUID | 開発用 GUID（ストア版との衝突回避） |
| `DisplayName` | `ms-resource:AppName` | `MediaDeck (Dev)` 固定 |

共通設定: `Resources` に 11 言語（`en-US`, `ja-JP`, `zh-CN`, `zh-TW`, `ko-KR`, `de-DE`, `es-ES`, `fr-FR`, `pt-BR`, `ru-RU`, `it-IT`）、`Capabilities` に `privateNetworkClientServer`（LAN 内 Web ビューア用）および `rescap:runFullTrust`。

### 1.4 FFmpeg バイナリとライセンス表記の同梱

- **FFmpeg**: `MediaDeck/Assets/.gitignore` で除外されているため、FFmpeg の実行ファイルと DLL 自体はリポジトリに含まれません。`MediaDeck.csproj` は `<None Update="Assets\...">` 相当の指定のためファイルが無くてもビルド自体は通りますが、`MediaDeck/Assets/` に配置した `ffmpeg.exe`, `ffprobe.exe`, `avcodec-*.dll`, `avdevice-*.dll`, `avfilter-*.dll`, `avformat-*.dll`, `avutil-*.dll`, `swresample-*.dll`, `swscale-*.dll` が `PreserveNewest` で出力へコピーされます。
- **ライセンス表記（`AddPackageNoticeFiles` ターゲット）**:
  - `LICENSE` → `Licenses/LICENSE.txt`、`THIRD-PARTY-NOTICES.md` → `Licenses/THIRD-PARTY-NOTICES.md`、`MediaDeck/Licenses/*.txt`（`FFmpeg-components.txt` 等）をコピーします。
  - ビルド時に NuGet キャッシュから `LICENSE*` と `*NOTICE*` を自動抽出し `Licenses/<PackageName>/` へコピーするため、各パッケージのライセンスファイル自体はリポジトリに置きません。

---

## 2. ローカル開発と検証

### 2.1 Windows でのビルド・テスト・フォーマット

```powershell
git clone --recursive https://github.com/xm-i/MediaDeck.git
# FFmpeg バイナリを配置（リポジトリには含まれないため、.github/workflows/release.yml の対象プラットフォーム win64 / winarm64 の ffmpeg_url を取得・ffmpeg_sha256 を検証して展開）
Expand-Archive ffmpeg.zip -DestinationPath ffmpeg_temp
$binDir = Get-ChildItem -Path ffmpeg_temp -Filter bin -Recurse | Select-Object -First 1
Copy-Item -Path "$($binDir.FullName)\*" -Destination "MediaDeck/Assets/" -Force

dotnet build MediaDeck.slnx -p:Platform=x64
dotnet test MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release
dotnet format MediaDeck.slnx --verify-no-changes --no-restore
```

※ FFmpeg バイナリを `MediaDeck/Assets/` に配置せず、アプリ設定で FFmpeg フォルダーも指定しない場合、ビルドは成功しても動画の解析・サムネイル作成・再生が失敗します。

※ `MediaDeck.Core.Tests` 内の `RepositoryConsistencyTests.Licenses_CoverAllPackagesOfApp` は `MediaDeck/obj/project.assets.json` を読むため、単体テストだけを実行する場合も先に `dotnet restore MediaDeck/MediaDeck.csproj` が必要です。

### 2.2 Linux / コンテナー環境での検証

WinUI プロジェクト（`MediaDeck`, `MediaDeck.MediaItemTypes.UI`）は Linux ではビルドできません。.NET 11 が未導入の環境では `tools/setup-dotnet.sh` を先に実行します（Microsoft の Debian 12 パッケージから SHA-256 検証付きで `/usr/share/dotnet` へ展開し、サブモジュール初期化と `Release-Unpackaged` 向け復元まで行います）。

```bash
bash tools/setup-dotnet.sh
dotnet test MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release
dotnet format --verify-no-changes --no-restore
```

### 2.3 `RepositoryConsistencyTests` の自動検証項目

`MediaDeck.Core.Tests/Repository/` の `RepositoryConsistencyTests` が以下を CI で検証します（`.CodingRules.cs` は実装上のルール、`.DevelopmentFiles.cs` は開発用のファイル）。

- 11 言語 `.resw`（`MediaDeck/Strings`, `MediaDeck.MediaItemTypes.UI/Strings`）のキー・複数形サフィックス・プレースホルダー・改行数・`x:Uid` 配置・`ExecutionType` 表示名・言語設定導線の英語併記
- `WebViewerWebStrings` キーと `WebViewerLanguageNegotiator.SupportedLanguageTags` の一致
- `LanguageConfigPageViewModel.SupportedLanguages` と両マニフェスト `<Resources>`・言語フォルダの一致、および全タグが地域付きであること
- `Directory.Build.props`（`Version` / `AssemblyVersion` / `FileVersion`）と両マニフェストのバージョン一致
- `release.yml` と `release-store.yml` の FFmpeg URL 一致および `latest` 禁止
- `LICENSE` / `Directory.Build.props` / 11 言語 README / アプリ内表記の `GPL-3.0-only` 一致
- `MediaDeck/obj/project.assets.json` の全パッケージ（間接依存含む、`Microsoft.Windows.SDK.BuildTools*` 除く）が `MediaDeck.ViewModels/Help/licenses.json` に載っていること、`THIRD-PARTY-NOTICES.md` の `Shipped with the app` 表と一致すること、`FFmpeg-components.txt` のリリースタグが `release.yml` と一致すること
- 11 言語 README および 11 言語 CHANGELOG（v1.2.0 以降）の構造・切り替えリンク・現アプリ版のエントリ存在
- `Subscribe(async ...)` を使わないこと、`SubscribeAwait` に `AwaitOperation` を明示すること、XAML の `FontSize` に数値を直接書かないこと、余白が 4px 刻み（0 / 1 / 2 は可）であること。検査を始めた時点で残っていた違反は一覧に記録してあり、直したら一覧からも消す
- 手順書（`.agents/skills/`）と Claude Code 用の入り口（`.claude/skills/`）の対応、手順書のリンク先の存在、`.vscode/launch.json` のターゲットフレームワーク

### 2.4 まれに失敗するテストの調べ方

`tools/repeat-tests.sh` は、ビルド済みの `MediaDeck.Core.Tests` を繰り返し実行し、失敗したテストと回数をまとめます（Linux 用）。毎晩の `flaky-tests.yml` も、このスクリプトを使います。

```bash
dotnet build MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release
# 5 回、CPU を 1 つだけ使って、名前に FileRegistrar を含むテストを実行する
bash tools/repeat-tests.sh 5 0 'FullyQualifiedName~FileRegistrar'
```

---

## 3. CI ワークフロー一覧

`test.yml`・`format-check.yml`・`build-windows.yml` は、同一リポジトリ内 PR の二重実行を避けるため `if: github.event_name == 'push' || github.event.pull_request.head.repo.full_name != github.repository` を設定しています。

| ファイル | トリガー | 環境 | 主な内容 |
| --- | --- | --- | --- |
| `.github/workflows/test.yml` | push / PR | `ubuntu-latest` | `MediaDeck.csproj` を `Release-Unpackaged/x64` で復元後、全 `*Tests.csproj`（`MediaDeck.Core.Tests`, `lib/MediaDeck.Analyzers.Tests`）を Release で実行。動画を変換するテストのために、配布版と同じ版の FFmpeg を入れる（`tools/setup-ffmpeg.sh`） |
| `.github/workflows/format-check.yml` | push / PR | `ubuntu-latest` | `dotnet restore -p:EnableWindowsTargeting=true` → `dotnet format --verify-no-changes --no-restore` |
| `.github/workflows/flaky-tests.yml` | 毎晩（日本時間 3:23）、手動 | `ubuntu-latest` | まれに失敗するテストを見つけるため、標準・日本語の環境・CPU 1 つの 3 条件で `MediaDeck.Core.Tests` を 5 回ずつ実行（`tools/repeat-tests.sh`）。FFmpeg は `test.yml` と同じ。失敗したテストと回数を Summary に出す |
| `.github/workflows/build-windows.yml` | push / PR | `windows-latest` | `Debug-Unpackaged/x64` で `-warnaserror:MD0001` ビルドし、番号の付いたコンパイラ・アナライザーの警告（`CS` / `CA` / `MD` / `WMC` など）が 1 件でもあれば失敗させる（NuGet の `NU` とリソースの `PRI263` は対象外）。出力 `Licenses/` の必須 6 ファイル（`LICENSE.txt`, `THIRD-PARTY-NOTICES.md`, `FFmpeg-components.txt`, `Magick.NET-Q16-AnyCPU/Notice.txt`, `Microsoft.WindowsAppSDK/NOTICE.txt`, `Microsoft.Windows.AI.MachineLearning/ThirdPartyNotices.txt`）の存在を検証 |
| `.github/workflows/release.yml` | タグ `v*` | `windows-latest` + `ubuntu-latest` | ポータブル版とインストーラー（`Release-Unpackaged`, `win-x64` / `win-arm64`）を Velopack `1.2.161` でパックし、GitHub へ**ドラフトリリース**作成＋本文をダウンロードリンク・英語・各言語 CHANGELOG リンクへ置換 |
| `.github/workflows/winget.yml` | リリースの公開、手動 | `windows-latest` | `tools/build-winget-manifests.py` で登録ファイルを作り、winget の公式リポジトリへ PR を提出（[winget.md](winget.md)） |
| `.github/workflows/installer.yml` | インストーラーの作り方やデータの保存先に関わる変更 PR、手動 | `windows-latest` | `win-x64` のインストーラーを作り、`tools/installer/verify.ps1` でインストール・起動中の上書き・アンインストールとライブラリが残ること、Windows App Runtime が入っていない PC でも起動することを確認。登録ファイルの生成も確認 |
| `.github/workflows/release-store.yml` | タグ `v*` | `windows-latest` | `ilammy/msvc-dev-cmd`（シンボル用 `mspdbcmf.exe`）後に `Release` で `*.msixupload` を生成して Artifact 化 |
| `.github/workflows/screenshots.yml` | 手動 | `windows-latest` | `release.yml` と同じ FFmpeg を取得して `Release-Unpackaged` ビルドし、`tools/screenshots/take.ps1` でライト/ダーク撮影。Artifact 添付と Base64 ログ出力 |
| `Jenkinsfile` | GitHub Webhook / 手動 | Windows エージェント | `dotnet-sonarscanner` による SonarQube 解析・テスト・カバレッジ・Quality Gate 待機（[sonarqube.md](sonarqube.md)） |

---

## 4. リリースと自動更新

バージョンアップとタグ作成のチェックリストは [../.agents/skills/version-bump/SKILL.md](../.agents/skills/version-bump/SKILL.md) および `AGENTS.md` を参照してください。

### 4.1 ポータブル版とインストーラー版（`release.yml` / Velopack）

1. タグが `^v(\d+\.\d+\.\d+)$` に一致し（プレリリース不可）、`Directory.Build.props` の `<Version>` と完全一致することを検証します。
2. 固定月末ビルドの FFmpeg（`gpl-shared`）を `curl.exe -fL` で取得・SHA-256 検証し、`MediaDeck/Assets/` へ配置します。
3. `dotnet publish -c Release-Unpackaged -r <runtime> -p:Platform=<platform> -o publish/` を実行します。
4. `python tools/build-release-notes.py package <tag> RELEASE_NOTE.md` で英・日併記の更新パッケージ用ノートを生成します（v2.0.0 以前のアプリが日本語更新内容をパッケージから読むため）。
5. `vpk download github` で既存リリースを取得して差分生成に備え、`tools/installer/pack.ps1`（`vpk pack`）でポータブル版の zip・インストーラー（`MediaDeck-<runtime>-Setup.exe`）・更新パッケージを作ります。
6. `release` ジョブが `win-x64` / `win-arm64` を `--merge` で**ドラフトリリース**としてアップロードし、`python3 tools/build-release-notes.py github <tag> RELEASE_BODY.md` と `gh release edit` で本文をダウンロードリンク（インストーラーとポータブル版の x64 / ARM64）＋英語＋各言語 CHANGELOG リンクに置換します。ダウンロードリンクは公開後の URL のため、ドラフトの間は開けません。
7. 資産とリリースノートを確認した後、リリース画面で手動 Publish すると既存利用者へ自動更新が届き、`winget.yml` が winget の公式リポジトリへ登録の PR を出します（[winget.md](winget.md)）。

### 4.2 Microsoft Store 版（`release-store.yml`）

- `Directory.Build.props` と `MediaDeck/Package.appxmanifest`（`X.Y.Z.0`）の両方の一致を検証します。
- `UapAppxPackageBuildMode=StoreUpload`, `GenerateAppxPackageOnBuild=true`, `AppxPackageSigningEnabled=false`, `AppxBundle=Never` で `*.msixupload` を生成し、Artifact `MediaDeck-Store-<runtime>` として出力します（Partner Center への提出は手動）。

### 4.3 FFmpeg 固定バージョン管理

- `FlyleafLib` は `Flyleaf.FFmpeg.ABI` が要求する FFmpeg バージョン・構造体レイアウトに依存するため、`release.yml` / `release-store.yml` では `latest` を使わず、`FFmpeg-Builds` の長期保持される**月末ビルド**（`gpl-shared`、Web ビューアの `libx264` 用）の固定 URL と SHA-256 を指定します。
- FFmpeg の版を更新したときは、`release.yml` / `release-store.yml` とローカルの `MediaDeck/Assets/` を揃え、`python tools/update-ffmpeg-notices.py`（Python 3.12+ と `cargo` が必要）を実行して `MediaDeck/Licenses/FFmpeg-components.txt` を再生成します。
- 動画を変換するテストも、同じ版で動かします。`tools/setup-ffmpeg.sh` が、`release.yml` の URL から同じビルドの Linux 版を取得します。版を更新したときは、このスクリプトの SHA-256 も書き換えます。GitHub Actions に FFmpeg がないときは、これらのテストは失敗します。手元にないときは、何も確かめずに成功になります。

### 4.4 アプリ内更新の仕組み

- **共通層（`MediaDeck.Core/Services/Update/`）**:
  - `AppUpdateCheckScheduler`: `EnvironmentConfig.CheckForUpdatesOnStartup` 有効時、起動時に 1 回、以降 **6 時間**（`CheckInterval`）ごとに確認し、未スキップかつ未通知の新版が見つかれば 1 回だけ通知します。
  - `AppUpdateService`: 状態（`Idle`, `Downloading`, `Applying`, `RestartPending`, `Failed`）、進捗（0～100）、失敗理由（`Network`, `RateLimited`, `InstallLocationNotWritable`, `DiskFull`, `Unknown`）を管理します。HTTP タイムアウトは 15 秒。リンク URL は `ResolveSafeHtmlUrl` / `ResolveSafeDownloadUrl` で検証します。
  - `ReleaseNotesLocalizer`: リリース本文から英語・日本語を抽出し、他言語は `raw.githubusercontent.com/xm-i/MediaDeck/<tag>/docs/changelog/CHANGELOG.<lang>.md` を最大 5 秒で取得（失敗時は英語へフォールバック）します。
- **チャネル別インストーラー**:
  - **Unpackaged + Velopack**（`VelopackUpdatePackageInstaller`, `#if UNPACKAGED`）: `UpdateManager.IsInstalled == true` のとき自動更新有効。確認タイムアウト 30 秒。ダウンロード前に `VelopackInstallLocation.EnsureWritable` で書き込み権限を確認します。適用時は `App.ShutdownForUpdate` でクリーンアップ（VACUUM 省略）を済ませた後に `WaitExitThenApplyUpdates` を呼びます。次回起動時は `UpdateLaunchStatus.Resolve` で `UpdatePendingRestart` と `Program.RestartedVersionText` から成功/未適用を判定します。
  - **Unpackaged 非 Velopack（手動展開等）**: GitHub Releases API の最新安定版を確認し、手動ダウンロードへ案内します。
  - **Packaged + Store 署名**（`StoreUpdatePackageInstaller`, `#if !UNPACKAGED`）: `PackageSignatureKind.Store` のときのみ有効（Dev/サイドロードは `NotSupported`）。`StoreContext` のサイレント更新を試し、未完了時は UI スレッドで対話型へフォールバックします。適用前に `App.SaveStateForPendingExit()` と Win32 `RegisterApplicationRestart` を呼びます。

---

## 5. 自動スクリーンショット撮影（`tools/screenshots/`）

見た目の崩れを確かめるため、`screenshots.yml` を手動で実行すると、アプリを起動して画面の画像を撮影します。

- **撮る範囲**: 実行するときの `scenes`（画面の名前）と `themes`（`light` / `dark`）で、変えた画面だけを撮れます。`themes` を `contrast` にすると、Windows のハイコントラスト（黒）で撮ります（画面の指定が必要です）。指定しなければ、すべての画面を両方のテーマで撮ります。どちらを使うかは [AGENTS.md](../AGENTS.md) の「画面の変更の確認」に従います。
  - 画面の名前は、画像のファイル名から `light-` / `dark-` と `.png` を除いたものです。コンマで区切って並べるほか、`main-calendar-*` のようにまとめても指定できます。関連する画像をまとめて撮る手順の名前（`main-tooltip` や `config` など）なら、その手順の画像をすべて撮ります。
  - 名前が間違っていると、ビルドの前に失敗し、使える名前の一覧をログに出します。
  - 短くなるのは撮影の時間だけです。ビルドと見本の取り込みは、毎回同じだけかかります。
- **FFmpeg の取得元**: 二重管理を避けるため、`screenshots.yml` は `release.yml` から `win64` の `ffmpeg_url` と `ffmpeg_sha256` を正規表現で読み取ります。
- **WebP の拡張機能**: サムネイル（WebP）の表示には、Windows 10 / 11 に入っている「WebP 画像拡張機能」を使います。CI の Windows Server には入っていないため、撮影の前に `winget` で Microsoft Store から入れます。拡張機能がない PC（LTSC や Windows Server など）では、サムネイルを JPEG で作ります。その画面を撮るには、実行するときの `webp` をオフにします（`gh api` では `-f "inputs[webp]=false"`）。
- **見本ライブラリの準備（`tools/screenshots/prepare.py`）**: 著作物を含めず、FFmpeg（`lavfi`）・純粋 ASCII の PDF・ZIP で画像 10（うち 1 つは背景が透明）・動画 2・重複コピー 1・PDF 1・ZIP 1（最後のページは背景が透明）を生成します。うち画像 3 の横には、評価とキーワードを書いた `.xmp` ファイルを置きます。サブコマンドは `media`（素材生成＋初回スキャン用設定）→ `wait`（`pix.db` のサムネイル生成完了を最大 120 秒待機）→ `seed`（登録日時固定・評価/お気に入り/タグ/別名/アルバム投入）→ `state <light|dark>`（テーマと 7 タブの `MediaDeck.states` 生成）。最後に使う `history` は「履歴」に多数のファイルを足し、`moved <light|dark>` はデータの保存先が変わった状態の設定を作ります。`programs <light|dark>` と `filters <light|dark>` は、`state` と同じ状態に、外部プログラムとフィルターの登録を加えます。`cloud <light|dark> [数]` は、クラウドのみのファイルを見る状態を作ります。ファイルの中身は、OneDrive と同じ Windows の仕組み（Cloud Files API）を使って `take.ps1` がなくします。ダウンロードに応じるアプリはないため、ダウンロードに失敗したときの表示も確かめられます。
- **撮影スクリプト（`tools/screenshots/take.ps1`）**: 画面解像度を `1920x1080` に変更しアニメーション・キャレット点滅を止めたうえで、UI Automation（`Strings/ja/Resources.resw` の文言と `AutomationId`）で各タブ・オーバーレイ・サブウィンドウ・設定全ページ・狭幅（`900x700`）を撮影します。連続 2 フレームの画素差が 800 未満になるまで最大 6 秒待機します。アプリは最初の画面を撮る直前に起動するため、撮る画面のないテーマや起動は飛ばします。
  - **注意**: 解像度や OS 設定を変更するため、**普段の開発用 PC では実行せず CI（`screenshots.yml`）上で実行**してください。
- **撮る手順の選択（`tools/screenshots/scenes.ps1`）**: `take.ps1` の構文を読んで手順と画像の名前を集め、指定された名前から、実行する手順を決めます。前の画面の続きから撮る手順では、先に済ませておく手順も実行し、その画像は残しません。選んでいるファイルなど、すべて撮ったときと違う状態で写る部分もあります。
- **画像の取得（`tools/screenshots/fetch.py`）**: `python tools/screenshots/fetch.py <PR番号 | ブランチ名> [保存先]` で、ジョブログの `SCREENSHOT ...` 行を結合・検証・Base64 デコードして PNG を取り出せます（要 Python 3.12+、ログイン済み `gh`）。一部だけの撮影では、その範囲も表示します。
- **新しい画面を追加したとき**: `tools/screenshots/take.ps1` に撮影手順を追加し、必要であれば `prepare.py` の `TABS` や見本データも拡張します。名前を登録する必要はありません。グリッドのタブでファイルを選んだ画面から始められず、ほかの手順の続きから撮る場合だけ、`scenes.ps1` の `$after` に前の手順を足します。

---

## 6. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| 共通 MSBuild / ソリューション | `Directory.Build.props`、`Directory.Build.targets`、`MediaDeck.slnx` |
| アプリ本体・マニフェスト | `MediaDeck/MediaDeck.csproj`、`MediaDeck/app.manifest`、`MediaDeck/Package.appxmanifest`、`MediaDeck/Package.Dev.appxmanifest`、`MediaDeck/Properties/PublishProfiles/*` |
| CI / リリースワークフロー | `.github/workflows/{test,format-check,build-windows,flaky-tests,release,winget,installer,release-store,screenshots}.yml`、`Jenkinsfile` |
| AI アシスタント向けの設定 | `AGENTS.md`、`.agents/skills/`（手順書）、`.claude/skills/`（Claude Code 用の入り口）、`.claude/settings.json`（フックと、マイグレーション・`.csproj` の編集前の確認）、`.claude/hooks/format-csharp.sh` |
| 整合性テスト・ライセンス | `MediaDeck.Core.Tests/Repository/RepositoryConsistencyTests*.cs`、`MediaDeck.ViewModels/Help/licenses.json`、`THIRD-PARTY-NOTICES.md`、`MediaDeck/Licenses/FFmpeg-components.txt` |
| 更新機構 | `MediaDeck.Core/Services/Update/*`、`MediaDeck/Services/VelopackUpdatePackageInstaller.cs`、`MediaDeck/Services/StoreUpdatePackageInstaller.cs` |
| 開発・リリース用ツール | `tools/setup-dotnet.sh`、`tools/setup-ffmpeg.sh`、`tools/repeat-tests.sh`、`tools/build-release-notes.py`、`tools/build-winget-manifests.py`、`tools/installer/{pack.ps1,verify.ps1}`、`tools/update-ffmpeg-notices.py`、`tools/screenshots/{prepare.py,scenes.ps1,take.ps1,fetch.py}` |
