---
name: sample-library
description: >-
  実物の写真・RAW・動画・PDF・アーカイブを使って動作を確かめるとき、README やストア用の画面を撮るとき、
  新しいサンプルファイルを入手・追加するときに使用する。
  サンプルの置き場所（C:\Users\admin\MediaDeckSample）、フォルダー構成、追加と出典の記録の手順を定義する。
---

# サンプルライブラリの使い方

実物のファイルでの動作確認と画面の撮影には、開発用の PC にある次のフォルダーを使います。リポジトリには含まれません。

```
C:\Users\admin\MediaDeckSample
```

クラウドのコンテナーや CI など、このフォルダーが無い環境では使えません。その場合は、無いことを報告して、テスト内で作ったファイルで確かめてください。

## 1. フォルダー構成

| 場所 | 内容 |
| --- | --- |
| `Library/Photos/` | 写真（`Japan`、`Camera Roll`、`Cities`、`Landscapes`、`Nature` など）。撮影日時や位置情報を持つものがある |
| `Library/Photos/RAW/` | カメラの RAW（CR2・CR3・NEF・ARW・DNG・ORF・RW2・RAF・PEF を 1 点ずつ） |
| `Library/Photos/Unsorted/` | `IMG_*.jpg` は、重複ファイル検出を試すための、ほかの写真の完全なコピー |
| `Library/Videos/` | 動画 |
| `Library/Documents/` | PDF |
| `Library/Archives/` | ZIP |
| `AppBase/` | アプリの `--base` フォルダー（設定・状態・DB・サムネイル・ログ）。`Library` が登録済み |
| `credits.csv` / `CREDITS.md` | 全ファイルの出典とライセンス |

RAW のうち、次の 2 点は特殊です。

- `Samsung SM-G973U.dng`: 拡張子は DNG だが、中身は JPEG（位置情報あり）
- `Fujifilm FinePix S5000.RAF`: 画素が斜めに並ぶセンサーで、RAW 本体の幅と高さがほぼ同じ値で記録されている

## 2. 使うときの注意

- `Library/` のファイルは、変更・移動・削除しない。書き込みを伴う確認（回転、名前の変更、削除など）は、一時フォルダーにコピーしたもので行う。
- `AppBase/` は、これまでの設定やタグが入った環境なので、消さない。スキーマの変更や初回起動を確かめるときは、一時フォルダーを `--base` に指定して、別の環境で起動する。
- `AppBase/` の設定は作成した時点のもので、後から増えた既定の対象拡張子（WebP・RAW など）は入っていない。必要なら設定画面で追加する。
- ユニットテストから参照しない。CI には無いため、テストで使うファイルはテストの中で作る（例: [TiffTestFile.cs](file:///MediaDeck.Core.Tests/MediaItemTypes/TiffTestFile.cs)）。
- スクリーンショットを公開するときは、写っている CC BY / CC BY-SA の作品の作者とライセンスを `CREDITS.md` で調べて表示する。

## 3. サンプルを追加する手順

1. **ライセンスを確かめる**: パブリックドメイン・CC0・CC BY・CC BY-SA のものだけを使う。写真や動画は [Wikimedia Commons](https://commons.wikimedia.org/)、RAW は [raw.pixls.us](https://raw.pixls.us/)（CC0）から探す。
2. **ダウンロードの許可を得る**: ファイル名・入手元・サイズをユーザーに示し、承認を得てからダウンロードする。
3. **内容を確かめる**: 入手元がハッシュ値を公開していれば照合する。
4. **`Library/` の合う場所に置く**: 撮影情報を保つため、再保存や変換をせず、元のファイルのまま置く。
5. **出典を記録する**: 次の 2 つを両方とも更新する（改行は CRLF、文字コードは BOM なしの UTF-8）。
   - `credits.csv`: 列は `local_path,title,author,source_url,license,license_url,has_gps,notes`。すべての値を `"` で囲む。
   - `CREDITS.md`: フォルダーごとの見出しに 1 行ずつ足し、見出しの件数と、冒頭の「License summary」の件数も直す。