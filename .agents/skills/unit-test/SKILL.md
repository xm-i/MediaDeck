---
name: unit-test
description: >-
  MediaDeck.Core.Tests へのユニットテストの新規作成・追加・修正を行う際に使用する。
  xUnit / Shouldly / Moq の標準パターン、プロジェクト共通のテストヘルパー、
  および Linux CI 環境（ubuntu-latest）で失敗しないためのクロスプラットフォーム規約を定義する。
---

# ユニットテスト作成ガイドライン

MediaDeck プロジェクトで [MediaDeck.Core.Tests](file:///MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj) にユニットテストを作成・更新する際の手順書です。

## 1. テスト環境と構成

- **ターゲット・フレームワーク**: `net11.0`（OS 非依存ライブラリ）
- **使用ライブラリ**: `xUnit`、`Shouldly`、`Moq`
- **テスト対象プロジェクト**: `MediaDeck.Core`、`MediaDeck.MediaItemTypes`、`MediaDeck.Store`、`MediaDeck.ViewModels`（および `MediaDeck.Composition` / `MediaDeck.Common`）
- **ディレクトリ配置規約**: テスト対象プロジェクトと対応するフォルダ構成で配置する
  - 例: `MediaDeck.ViewModels/Thumbnails/BulkThumbnailRegenerationViewModel.cs` → [BulkThumbnailRegenerationViewModelTests.cs](file:///MediaDeck.Core.Tests/ViewModels/BulkThumbnailRegenerationViewModelTests.cs)
  - 例: `MediaDeck.Core/Services/...` → `MediaDeck.Core.Tests/Services/...`
- **CI 実行環境**: [test.yml](file:///.github/workflows/test.yml) および [format-check.yml](file:///.github/workflows/format-check.yml) は **`ubuntu-latest`（Linux）** 上で実行される。Windows 固有の前提をコードに持ち込まないこと。

## 2. クロスプラットフォーム（Linux CI）の必須ルール

1. **Windows 固定のパス・区切り文字をハードコードしない**
   - `\` や `C:\...` を使うと Linux 上で `Path.GetFileName` / `Path.GetDirectoryName` 等が正しく動作せずテスト失敗する。
   - 必ず `Path.Combine(...)`、`Path.DirectorySeparatorChar`、`Path.GetTempPath()` を使用してパスと期待値を組み立てる。
   ```csharp
   // 良い例
   var dir = Path.Combine("photos", "2026");
   var filePath = Path.Combine(dir, "sample.jpg");
   var folderPath = Path.Combine("albums", "vacation") + Path.DirectorySeparatorChar;
   ```
2. **ファイルシステムの大文字小文字を厳密に一致させる**
   - Linux ファイルシステムは case-sensitive のため、テストで作成するファイル名と参照するファイル名の大文字小文字を必ず一致させる。
3. **改行コード比較は `Environment.NewLine` 等を意識する**
   - 複数行テキストの結合・比較で `\r\n` をハードコードせず、`Environment.NewLine` または行分割で検証する。
4. **OS 固有の UI / Win32 / 外部プロセス依存を直接呼ばない**
   - `IFilePickerService`、`IWindowService`、`IClipboardService` 等の UI 依存や外部コマンドは `Moq` 等で差し替える。

## 3. プロジェクト共通テストヘルパーと標準パターン

新規テストを書く際は、既存の共通スタブ・ヘルパーを優先して再利用してください。

- **[StubStringProvider.cs](file:///MediaDeck.Core.Tests/StubStringProvider.cs)** (`IStringProvider` スタブ)
  - `GetString(key)` は `key` をそのまま返し、`GetString(key, args)` は `string.Format(key, args)` を返す仕様（プレースホルダーがないキーではキー文字列がそのまま返る点に注意）。
- **[StubAppPathProvider.cs](file:///MediaDeck.Core.Tests/StubAppPathProvider.cs)** (`IAppPathProvider` スタブ)
  - テストごとに一意の一時ディレクトリを生成する。`Dispose()` で必ず `Cleanup()` を呼び出すこと。
- **[SqliteTestDbFactory.cs](file:///MediaDeck.Core.Tests/SqliteTestDbFactory.cs)** (`IDbContextFactory<MediaDeckDbContext>`)
  - 名前付き共有インメモリ SQLite（`Mode=Memory;Cache=Shared`）と `EnsureCreated()` 済み DB を提供する。使用後は必ず `Dispose()` する。
- **[TestFileModel.cs](file:///MediaDeck.Core.Tests/Models/Files/Sort/TestFileModel.cs)** (`IMediaItemModel` スタブ)
  - DB エンティティ `MediaItem` を継承したテスト用モデル。
- **ViewModel / `ObservableList` テストの `SynchronizationContext`**
  - `SynchronizationContextCollectionEventDispatcher.Current` を使う ViewModel をテストする際は、テストクラスで `InlineSynchronizationContext` を設定し、`IDisposable.Dispose()` で元の `SynchronizationContext` へ必ず復元する（他テストへの波及防止）。
- **アプリ全体の通知（`FileNotifications` と `AlbumNotifications`）を使うテスト**
  - 静的な通知のため、同時に動くほかのテストにも届き、同じ ID のファイルの内容や、同じ名前のアルバムを指す検索条件を書き換える。直接、または `FileRegistrar` / `MediaContentLibrary` / `FolderRepository` / `AlbumRepository` などを通して通知を送る・受け取るテストクラスには `[Collection(FileNotificationsCollection.Name)]` を付け、1 つずつ順に動かす。
- **非同期コマンド・R3 購読の決定的待機**
  - `ReactiveCommand` や `SubscribeAwait` の完了待ちに固定時間の `Task.Delay` を使わない。`TaskCompletionSource`（`RunContinuationsAsynchronously`）と `.WaitAsync(TestTimeouts.Wait)` 等を用いて決定的に待機する。
  - 起きるはずのことを待つ時間の上限には、必ず [TestTimeouts.cs](file:///MediaDeck.Core.Tests/TestTimeouts.cs) の値を使う。5 秒などの短い上限は、CPU が忙しくて処理がなかなか始まらないだけのときにも失敗する。時間切れになること自体を確かめるテストだけは、短い時間を直接指定する。
  - `IsBusy` / `IsRunning` の遷移を待つ場合は、`seenBusy`（`true` を観測した後の `false` 遷移）を確認して完了とする。
  - **注意（`AwaitOperation.Drop` との競合）**: `finally` で `IsBusy.Value = false`（または `IsRunning.Value = false`）にリセットした後、`SubscribeAwait(..., AwaitOperation.Drop)` の内部フラグ解放前に次の `Command.Execute` が呼ばれると正当な再実行が Drop されタイムアウトすることがある。`IsBusy` / `IsNotRunning` を `CanExecute` に組み込んで再入防止しているコマンドでは、テスト・実装側の `SubscribeAwait` に `AwaitOperation.Sequential` を用いること。
- **一時ファイル・一時ディレクトリの後始末**
  - 一時領域は `Path.Combine(Path.GetTempPath(), $"MediaDeck_..._{Guid.NewGuid():N}")` のようにテストごとに分離し、`Dispose()` で確実に削除する。
  - 準備と後片付けでの削除や移動には、[TestFiles.cs](file:///MediaDeck.Core.Tests/TestFiles.cs) を使う。Windows では、ウイルス対策ソフトなどが作ったばかりのファイルを一瞬開いていて、`Directory.Delete` などが失敗することがある。

## 4. コーディング規約と設計観点

1. **規約の遵守**
   - [AGENTS.md](file:///AGENTS.md) および [.editorconfig](file:///.editorconfig) に従う（タブインデント、ブロック構文、適切な `this.` 修飾子・型明示・アクセシビリティ修飾子）。
   - アサーションは `Shouldly`（`.ShouldBe(...)`, `.ShouldBeTrue()`, `.ShouldThrowAsync<...>()` 等）を使用する。
   - テストクラスおよび `[Fact]` / `[Theory]` テストメソッドには、検証内容を示す日本語 XML ドキュメントコメント（`/// <summary>...</summary>`）を付与する。
   - テスト内で生成した `IDisposable`（ViewModel、DB ファクトリ、`CancellationTokenSource`、`R3` 購読等）は `using` または `Dispose()` で確実に解放する。
   - 既存テストクラスから安易にテストヘルパーを別ファイルへ切り出して共有せず、プロジェクト既定の共通スタブ以外のローカルヘルパーはそのテストファイル内に閉じる。
2. **網羅すべきテスト観点**
   - **正常系**: 期待される戻り値、状態遷移、イベント/コレクション通知、DB・ファイル永続化。
   - **境界値・空入力**: 空リスト、`null`、0 件、クランプ上下限（例: 最小 1 や 0〜100%）。
   - **異常系・キャンセル**: 例外発生時の後続継続・ロールバック・エラー状態保持、`CancellationToken` による中断と状態復元。
   - **再実行・ライフサイクル**: 再初期化・再実行時のカウンター/状態リセット、冪等性、`Dispose()` 時の子リソース解放。

## 5. 作業完了前の検証

テスト作成・修正後は、CI 相当の条件を含めて以下をすべて確認してください。

1. **テスト実行（Release 構成も確認推奨）**
   ```bash
   dotnet test MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release
   ```
2. **ソリューション全体のビルド（WinUI 側との契約整合性確認）**
   ```bash
   dotnet build -p:Platform=x64
   ```
3. **フォーマット検証**
   ```bash
   dotnet format --verify-no-changes
   ```