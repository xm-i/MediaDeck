---
name: version-bump
description: >-
  新バージョンのリリース準備、バージョン番号の更新、CHANGELOG（11 言語）の更新、
  またはバージョンコミットを行う際に使用する。
---

# バージョンアップ & リリース準備手順

新バージョンのリリース準備、バージョン番号更新、CHANGELOG更新、およびバージョンコミットを行う際の手順書です。

## 1. コミットログと前回タグの確認

1. 前回タグを確認する:
   ```bash
   git tag --sort=-version:refname
   ```
2. 前回タグからのコミットログを取得する:
   ```bash
   git log <前回タグ>..HEAD --oneline --no-merges
   ```

## 2. バージョン番号の更新
以下の3箇所のバージョン番号を新バージョンに更新します。

1. **[Directory.Build.props](file:///Directory.Build.props)**
   - `<Version>`: 新バージョン（例: `1.0.3`）
   - `<AssemblyVersion>`: 新バージョン（例: `1.0.3.0`）
   - `<FileVersion>`: 新バージョン（例: `1.0.3.0`）
2. **[MediaDeck/Package.appxmanifest](file:///MediaDeck/Package.appxmanifest)**
   - `<Identity Version="...">`: 新バージョン（4桁形式、例: `1.0.3.0`）
3. **[MediaDeck/Package.Dev.appxmanifest](file:///MediaDeck/Package.Dev.appxmanifest)**
   - `<Identity Version="...">`: 新バージョン（4桁形式、例: `1.0.3.0`）
   - ※ Debug ビルドで使われるため忘れずに更新すること。

## 3. CHANGELOG の更新（11 言語）

CHANGELOG は README と同じ 11 言語で、1 言語 1 ファイルです。英語は [CHANGELOG.md](file:///CHANGELOG.md)、他の 10 言語は `docs/changelog/CHANGELOG.<言語>.md` にあります。
日本語版（[docs/changelog/CHANGELOG.ja.md](file:///docs/changelog/CHANGELOG.ja.md)）に新バージョンのエントリを先頭の版として書き、同じ内容を残りの 10 言語に翻訳して追加します。v1.1.1 以前の版は翻訳しません。
手順 1 のコミットログを、次のルールに従って取捨選択・意訳します。

### CHANGELOG の記載ルール
- **対象読者**: 一般ユーザー向け。
- **構成**: バージョン見出し（`## vX.Y.Z`）の下にカテゴリの見出し（`###`）と箇条書きを置く。バージョン・カテゴリ・箇条書きの数と順序は全言語で揃える（`RepositoryConsistencyTests` で検出される）。カテゴリの見出しの訳は、各ファイルの直前の版に合わせる。
- **使われる場所**: GitHub Releases の本文に載せる更新内容は英語だけにし、他の言語は CHANGELOG へのリンクを載せる。更新パッケージのリリースノートには英語と日本語を入れる（どちらも `.github/workflows/release.yml` が `tools/build-release-notes.py` で作る）。リリースに載っていない言語は、アプリの更新通知が更新先のタグのファイルを、サイトが既定ブランチのファイルを直接読む。そのため、**タグを付ける前に**全言語を揃え、ファイルの場所・名前とバージョン見出しの形を変えないこと（変える場合は `ReleaseNotesLocalizer` と MediaDeckSite の `fetch-releases.mjs` も直す）。
- **翻訳**: `docs/localization.md` の翻訳ルール・記号のルール・用語集に従い、画面名・機能名は各言語の `.resw` の訳に合わせる。
- **記載基準**: 「このアプリを使うユーザーの操作・体験に直接影響する変更か？」で判断し、該当する変更だけを記載する。内部的なリファクタリング、コード品質、開発用スクリプトの変更などは記載しない。
- **文体**: 技術用語・クラス名・メソッド名は使わず、どの言語でも一般ユーザー向けの平易な表現で書く（英語は `Added ...` / `Improved ...` / `Fixed ...` 等、日本語は「〜できるようになりました」「〜する問題を修正しました」等）。

### 記載フォーマット例（該当するカテゴリのみ記載）
```markdown
## vX.Y.Z

### 新機能
- 〜を追加しました

### 改善
- 〜を改善しました

### 不具合修正
- 〜する問題を修正しました
```

英語版では `### New Features`（`Added ...`）/ `### Improvements`（`Improved ...`）/ `### Bug Fixes`（`Fixed ...`）とします。

## 4. ビルド・テスト・フォーマットの検証

作業完了前に、ビルドエラー、テスト失敗、フォーマット違反がないことを確認します。

```bash
dotnet build
dotnet test
dotnet format --verify-no-changes
```

## 5. コミットの作成

検証に合格し、**ユーザーからコミット作成の明示的な指示がある場合のみ**、更新した設定ファイルと 11 言語の CHANGELOG をコミットします（明示的な指示がない場合は勝手にコミットせず、変更内容の報告に留めること）。

- **コミットメッセージ形式**: `vX.Y.Z`（例: `v1.0.3`）

## 6. リリースの公開と winget の登録

タグを push すると、`.github/workflows/release.yml` がリリースをドラフトで作ります。公開するまで、既存の利用者には自動更新が届きません。公開（Publish）はユーザーが行います。

- 公開前に、両チャンネル（`win-x64` / `win-arm64`）の `Setup.exe`・`Portable.zip`・更新パッケージが揃っていることと、リリースノートの内容を確認する。`Setup.exe` がないと winget に登録できない。本文の先頭のダウンロードのリンクは、公開するまで開けない（404 になる）。
- 公開すると、`.github/workflows/winget.yml` が microsoft/winget-pkgs へ登録の PR を出す。実行が成功したことと、PR の検査が通ったことを確認する。
- 失敗したときの対応は [docs/winget.md](file:///docs/winget.md) を参照する。
