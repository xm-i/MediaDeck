# 多言語対応（ローカライズ）の運用

MediaDeck の UI 文字列とドキュメント類を多言語で提供するための方針と手順をまとめる（Issue #237）。

## 対応言語

| 言語 | 言語設定のタグ | リソースフォルダ | 状況 |
| --- | --- | --- | --- |
| 日本語 | `ja-JP` | `Strings/ja` | 対応済み（マスター） |
| 英語 | `en-US` | `Strings/en` | 対応済み |
| 簡体字中国語 | `zh-CN` | `Strings/zh-Hans` | 第 1 段階で対応 |
| 繁体字中国語 | `zh-TW` | `Strings/zh-Hant` | 第 1 段階で対応 |
| 韓国語 | `ko-KR` | `Strings/ko` | 第 1 段階で対応 |
| ドイツ語・スペイン語・フランス語 | `de-DE` / `es-ES` / `fr-FR` | — | 第 2 段階（ドイツ語でのレイアウト崩れ検証を含む） |
| ポルトガル語（ブラジル）・ロシア語・イタリア語 | `pt-BR` / `ru-RU` / `it-IT` | — | 第 3 段階 |

- アラビア語・ヘブライ語などの RTL 言語は当面対象外とする。
- 中国語のリソースフォルダは地域ではなく文字体系（`zh-Hans` / `zh-Hant`）で分ける。Windows のリソース解決は `zh-CN`・`zh-SG` を `zh-Hans` に、`zh-TW`・`zh-HK` を `zh-Hant` に対応付けるため、地域違いのシステム言語でも同じリソースが使われる。

## UI リソース（`.resw`）

- 日本語の `Strings/ja/Resources.resw` を正（マスター）とし、他の言語は日本語版から AI で翻訳・差分同期して生成・更新する。意味が曖昧な箇所は英語版で補う。
- リソースは `MediaDeck/Strings/` と `MediaDeck.MediaItemTypes.UI/Strings/` の 2 か所にある。キーを追加・変更・削除したら、両方のすべての言語を同時に更新する。
- 翻訳時に守ること:
  - キーは日本語版と完全に一致させる。
  - `{0}` などの書式プレースホルダーと改行の数を日本語版と揃える。
  - 製品名（MediaDeck）、ライセンス名、ファイル形式名（PDF など）、キー名（F2 など）、`AND` / `OR` は翻訳しない。
  - 言語変更までの導線（`NavMenu_Config.Text`、`Config_Language_*`、`LanguageConfigPage_*` など）は、読めない言語で起動しても言語設定にたどり着けるよう、日本語版と同じく「各言語の訳 / 英語」または「各言語の訳＋改行＋英語」の形にし、英語部分は変えない。`Menu` のキーは英語のまま。
- 上記の食い違いは `MediaDeck.Core.Tests/Repository/RepositoryConsistencyTests.cs` が CI で検出する。

## 言語を追加する手順

1. `MediaDeck/Strings/<フォルダ>/Resources.resw` と `MediaDeck.MediaItemTypes.UI/Strings/<フォルダ>/Resources.resw` を日本語版から翻訳して作る。
2. `LanguageConfigPageViewModel.SupportedLanguages` に言語タグと表示名（その言語自身の表記）を追加する。
3. `MediaDeck/Package.appxmanifest` と `MediaDeck/Package.Dev.appxmanifest` の `<Resources>` に同じ言語タグを追加する。
4. `RepositoryConsistencyTests` の言語タグとリソースフォルダの対応表に追加する。
5. README の対応言語の記述を更新する。第 2 段階のドイツ語などは、長い単語でボタンやラベルが切れないかを実機で確認する。

## ドキュメント類

- **README**: 日本語版を正とする。当面は英語・日本語の併記を維持し、対応言語の一覧を明記する。他言語版を作る場合は別ファイルに分け、冒頭に言語切り替えリンクを置く。
- **CHANGELOG / GitHub Releases**: 日本語の内容を正として英語版を AI で同期生成する（`AGENTS.md` のとおり英語 → 日本語の順で併記）。Releases の本文は英語のみ、または英語＋日本語の折りたたみ（`<details>`）に絞る。
- **Microsoft Store**: アプリ本体の多言語化とストア掲載言語（Store Listing）は分けて扱い、まずは英語・日本語のみ維持する。必要に応じて Partner Center の CSV 一括インポートや `msstore` CLI で拡張し、スクリーンショットは英語 UI を流用する。
