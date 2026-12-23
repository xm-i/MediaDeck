---
description: 新バージョンのリリース準備（バージョン番号の更新、CHANGELOG（11 言語）の更新、バージョンコミット）を行う
---

# バージョンアップ手順の実行

以下の手順に従って、MediaDeck の新バージョンリリース準備を行ってください。
詳細なルールと背景は [.agents/skills/version-bump/SKILL.md](../../.agents/skills/version-bump/SKILL.md) を参照してください。

## 実行手順

1. **コミットログと前タグの確認**:
   - `git tag --sort=-version:refname` で最新タグを確認。
   - `git log <前タグ>..HEAD --oneline --no-merges` で変更コミットを取得。

2. **バージョン番号の更新**:
   - `Directory.Build.props`: `<Version>`, `<AssemblyVersion>`, `<FileVersion>` を更新。
   - `MediaDeck/Package.appxmanifest`: `<Identity Version="...">` を4桁（X.Y.Z.0）で更新。
   - `MediaDeck/Package.Dev.appxmanifest`: `<Identity Version="...">` を4桁（X.Y.Z.0）で更新。

3. **CHANGELOG の更新（11 言語）**:
   - 日本語版 `docs/changelog/CHANGELOG.ja.md` に、`## vX.Y.Z` と該当するカテゴリ（`### 新機能` / `### 改善` / `### 不具合修正`）を先頭の版として追記する。
   - 同じ内容を、英語の `CHANGELOG.md`（`### New Features` / `### Improvements` / `### Bug Fixes`）と、残り 9 言語の `docs/changelog/CHANGELOG.<言語>.md` に翻訳して追記する。カテゴリの見出しは各ファイルの直前の版に合わせ、箇条書きの数と順序を全言語で揃える。
   - 一般ユーザー向けに技術用語を避けた平易な表現（日本語は「〜できるようになりました」「〜する問題を修正しました」等、英語は `Added ...` / `Improved ...` / `Fixed ...` 等）で書く。
   - 内部改善やリファクタリングは除外する。

4. **検証とコミット**:
   - `dotnet build`、`dotnet test`、`dotnet format` を実行してエラーがないことを確認。
   - ユーザーからコミット作成の明示的な指示がある場合のみ、コミットメッセージ `vX.Y.Z` でコミットを作成（指示がない場合は勝手にコミットしない）。
