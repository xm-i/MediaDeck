<p align="center">
  <img src="../../MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="../../README.md">English</a> ・
  <b>日本語</b> ・
  <a href="README.zh-Hans.md">简体中文</a> ・
  <a href="README.zh-Hant.md">繁體中文</a> ・
  <a href="README.ko.md">한국어</a> ・
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">公式サイト</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="写真ライブラリを閲覧し、タグ検索で絞り込んで写真を開いている MediaDeck" />
</p>

---

MediaDeck は、Windows 向けの無料・オープンソースのメディア管理アプリです。写真・動画・PDF・ZIP が入っているフォルダを登録するだけで、PC の中に高速に検索できるライブラリを作ります。自分の言葉でタグを付け、解像度・評価・日付で絞り込み、撮影場所を地図で振り返り、ファイルが動いてもライブラリを整った状態に保てます。数万件のライブラリでも快適です。

## MediaDeck の魅力

- **ファイルは今の場所のまま。** 登録したフォルダを読み取るだけで、取り込み・コピー・アップロードはしません。ライブラリ（データベースとサムネイル）も PC の中に保存されます。
- **大量のファイルでも速い。** 読み込みの途中から結果が表示され、スクロールも検索も止まりません。500 件でも 50,000 件でも同じ感覚で使えます。
- **思いついた条件でそのまま検索。** タグ・フォルダ・アルバム・地名を入力したり、`prop.Width >= 3840` や `prop.Rate > 3` のようにプロパティで比較したりでき、自由に組み合わせられます。
- **表記ゆれに強いタグ。** タグに読み仮名や別名（例:「富士山」「ふじさん」「Mt. Fuji」）を登録しておけば、どれで探しても見つかります。
- **全部まとめてひとつの場所で。** 写真（RAW・HEIF を含む）、動画、PDF、ZIP を同じライブラリで並べて扱えます。
- **無料のオープンソース**（GNU General Public License v3.0）。画面は 11 言語に対応しています。

## 機能

### 考えるスピードについてくる検索

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="タグのトークンと、prop. の条件（Rate ≥ 3）を作るダイアログを開いた検索バー" />

- 検索条件はトークンとして組み合わせられます（タグ、フォルダ、アルバム、地名、フリーワード）。
- 1 行の中のトークンは AND、「＋ OR」で足した行同士は OR で結ばれます。トークンを右クリック（または `-` から始まる単語を入力）すると、一致するものを除外できます。
- `prop.` から始めると、解像度・ファイルサイズ・評価・日時・メディアの種類などで比較できます。
- フィルターと並べ替えをプリセットとして保存し、ワンクリックで切り替えられます。
- 今の検索条件をスマートアルバムとして保存できます。アルバムツリーに並び、開くたびに最新の結果を表示します。

### 読み仮名と別名を持てるタグ

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="検索候補に出た Mt. Fuji タグと、読み仮名・別名を表示したタグ管理" />

- タグをカテゴリで整理し、読み仮名や別名をいくつでも登録できます。
- タグに親タグを設定して階層にできます（例: 動物 > 猫）。親タグで検索・フィルターすると、子のタグが付いたファイルも見つかります。
- 詳細ペインから複数のファイルにまとめてタグを付けられ、入力中は候補が表示されます。
- 評価やメモを付けて、それで検索することもできます。
- Lightroom や digiKam などで写真に付けた評価とキーワードを、画像の中と `.xmp` ファイルから読み取って取り込めます。取り込む内容を先に確かめられ、元のファイルは書き換えません。

### 撮影した場所を地図で振り返る

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="撮影地ごとに写真のピンがまとまって表示される地図表示" />

- 写真の位置情報を自動で読み取ります。
- 近くの写真はまとめて表示され、拡大すると分かれていきます。
- 住所や地名でも検索できます。
- 表示中の範囲で撮った写真や動画を一覧で見られます。
- 位置情報のない写真には、地図を右クリックして場所を設定できます。設定はライブラリにだけ保存し、ファイルは書き換えません。

### グループ分けして、目当てのグループへすぐ移動

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="フォルダでグループ分けしたグリッドと、横の折りたためるグループ一覧" />

- 日付・フォルダ・解像度・ファイルサイズ・評価などでグループ分けできます。
- 折りたためるグループ一覧から、大きなライブラリでも目的のグループへすぐ移動できます。

### タブで並行作業、好きな表示で

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="タイトルバーに並ぶ複数のタブと、リスト表示・詳細ペイン" />

- グリッド・リスト・詳細・地図・カレンダーの 5 つの表示をいつでも切り替えられます。
- ブラウザのようにタブや別ウィンドウを開けます。検索条件・並べ替え・レイアウトはタブごとに保存されます。
- 画像・動画・PDF はアプリ内で表示でき、好きな外部アプリで開くこともできます。
- 画像を 2～4 枚選んで右クリックメニューの「並べて比較」を選ぶと、拡大と移動を連動させながら見比べられます。その画面のまま、評価やタグを付けたり、候補を 1 枚ずつ外して最後の 1 枚に絞り込んだりできます。
- サムネイルの場面からすぐ始められます。動画はサムネイルの位置から再生でき、PDF とアーカイブはサムネイルのページから表示できます。開始位置を指定できる外部プログラムでも同じように開けます。
- グリッドで動画にマウスカーソルを載せるだけで、音なしのプレビューを再生できます。設定でオフにすることもできます。

### スマートフォンやタブレットから見る

- メニューから「Web ビューア」を開始して QR コードを読み取ると、ブラウザでライブラリを見られます。端末にアプリを入れる必要はありません。
- タグやフォルダの候補を使った検索、並べ替え、写真と動画の表示ができます。
- HEIC・RAW・MKV・WMV など、ブラウザで表示できない形式はその場で変換します。
- 接続できるのは同じ LAN 内の端末だけです。PIN を必須にしたり、HTTPS を使ったりすることもできます。自宅など信頼できるネットワークでのみ使ってください。

### ライブラリをきれいに保つ

| 重複ファイル検出 | ファイルの同期確認 |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="中身が同じファイルを一覧表示する重複ファイル検出" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="MediaDeck の外で移動・削除されたファイルの一覧" /> |

- ファイル名が違っていても、中身が同じファイルを見つけます。
- エクスプローラーでの移動・名前変更・削除を検出し、どの変更を反映するかを選べます。
- 動画の好きなシーンをサムネイルにしたり、サムネイルをまとめて作り直したりできます。
- 「統計」で、種類別の件数と容量、撮影年別の件数、よく使うタグを確認できます。タグのないファイルなどの項目をクリックすると、その条件で検索できます。

### Windows になじむデザイン

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="ライトテーマとダークテーマ、異なるアクセントカラーの MediaDeck" />

- Fluent デザインで、ライト・ダークテーマとアクセントカラーを選べます。
- 日本語・英語・簡体字中国語・繁体字中国語・韓国語・ドイツ語・スペイン語・フランス語・ポルトガル語（ブラジル）・ロシア語・イタリア語の表示に対応しています。
- アプリ内から更新できます（Microsoft Store 版・ポータブル版の両方）。

## 対応ファイル

| 種類 | 形式 |
| --- | --- |
| 画像 | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm など（WebP・PSD・RAW は新規インストール時のみ対象拡張子に入るため、既存の環境では設定で追加してください） |
| 動画 | MP4, MKV, AVI, MOV, WebM, WMV など、FFmpeg が読める形式 |
| PDF | ページのプレビューとサムネイル |
| アーカイブ | ZIP・7z・RAR（中の画像をサムネイルに使用。7z・RAR は新規インストール時のみ対象拡張子に入るため、既存の環境では設定で追加してください） |

## はじめかた

**動作環境:** Windows 10 バージョン 1809 以降、または Windows 11

1. **インストール:** [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4) から入手するか、[GitHub Releases](https://github.com/xm-i/MediaDeck/releases) から最新の zip をダウンロードして展開します。
2. **フォルダを登録:** 「フォルダ管理」でフォルダを追加します。スキャンはバックグラウンドで進むので、すぐに閲覧を始められます。
3. **検索・タグ付け・探索:** 検索バーに入力したり、詳細ペインからタグを付けたり、地図表示に切り替えたりしてみてください。

## キーボードショートカット

| キー | 操作 |
| --- | --- |
| `Enter` | 選択したファイルを開く |
| `F2` | 選択したファイルの名前を変更（評価やタグはそのまま） |
| `Delete` | 選択したファイルをライブラリから外す（ファイル自体は残ります） |
| `Ctrl+F` | 検索バーへ移動 |
| `Ctrl+T` | 新しいタブ |
| `Ctrl+W` | タブを閉じる |
| `Ctrl+B` | 左ペインの表示を切り替え |
| `Ctrl+Shift+B` | 詳細ペインの表示を切り替え |
| `Enter` / `Ctrl+Enter` | 左ペインなどの値だけで検索 / 検索条件に追加（クリックでも可） |
| `Alt+←` / `Alt+→` | 検索条件の履歴を戻る / 進む |
| `←` / `→` | 詳細ビューアで前後のファイルへ |
| `Shift+←` / `Shift+→` | 詳細ビューアで動画を 5 秒戻す / 進める |
| `F11` | 詳細ビューアでプレビューを全画面表示（`F11` か `Esc` で戻る） |
| `F5` | 詳細ビューアで今のファイルからスライドショー（`Space` で一時停止、`Esc` で終了） |
| `PageUp` / `PageDown` | 詳細ビューアで PDF のページや、ZIP・7z・RAR の中の画像をページとしてめくる（マウスホイールでも可） |
| `←` / `→` | 比較画面で、評価やタグを付ける画像を切り替え（`Esc` で比較を閉じる） |
| `Esc` | MediaDeck の中で開いたファイルから元の一覧に戻る（開いている間は、詳細ビューアと同じキーが使える） |
| `1`–`5` / `0` | グリッド・リスト・詳細ビューア（全画面とスライドショーを含む）・比較画面で、選択したファイルに評価を付ける / 評価なしに戻す（テンキーも可） |
| `F1` | ショートカットキー一覧を開く |
| `Ctrl+,` | 設定を開く |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | 左から 1～8 番目のタブ / 最後のタブへ切り替え |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | 表示を切り替え（右下の切り替えボタンの並び順） |
| `Ctrl+R` | 今の条件で検索し直す |
| `Ctrl++` / `Ctrl+-` | サムネイルを大きく / 小さく |
| `Shift+Delete` | ごみ箱へ移動 |
| `Ctrl+C` / `Ctrl+Shift+C` | ファイルをコピー / ファイルパスをコピー |
| `Ctrl+E` | フォルダを開く |
| `Ctrl+M` | 別のフォルダへ移動 |
| `Ctrl+D` | 並べて比較 |
| `F` | お気に入りに追加 / お気に入りから外す |
| `Space` | 動画の再生 / 一時停止（スライドショー中は、スライドショーの一時停止 / 再開） |
| `M` | 動画の音を消す / 戻す |
| `,` / `.` | 動画を 1 コマ戻す / 進める |

## 設定と起動オプション

設定ファイルは初回起動時に作られ、アプリ内で変更できます。スキャンするフォルダと拡張子、読み込み件数、メディアの種類ごとの外部プログラム（VLC など）、サムネイルの表示方法やサイズ、アクセントカラー、表示言語を設定できます。ファイルは、メディアの種類の既定に外部プログラムを設定していなければ、MediaDeck の中で開きます。

ライブラリを特定のフォルダに置きたいとき（設定・状態ファイル・サムネイル・データベースがその下に保存されます）は、`--base` を付けて起動します。

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`、`--base=<path>`、`/base:<path>` のどの書き方でも指定できます。

## フィードバック

不具合やご要望は、アプリ内のフィードバック送信か [Issue](https://github.com/xm-i/MediaDeck/issues) からお寄せください。

## ライセンス

MediaDeck は [GNU General Public License v3.0](../../LICENSE)（GPL-3.0-only）で公開しています。各バージョンのソースコードは、このリポジトリと[リリースのタグ](https://github.com/xm-i/MediaDeck/tags)から入手できます。

v1.2.0 までのバージョンは MIT License で公開しており、それらは引き続き MIT License のままです。

MediaDeck が使っているライブラリとそのライセンスは [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md) にまとめています。

スクリーンショットに写っているサンプルの写真・動画は [Wikimedia Commons](https://commons.wikimedia.org/) のもの（CC BY / CC BY-SA / CC0 / パブリックドメイン）です。作者とライセンスは [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv) にあります。

## 開発者向け情報

技術スタック、プロジェクト構成、ビルド手順は[英語版の README](../../README.md#development) にあります。コントリビューター・AI アシスタント向けの規約は [AGENTS.md](../../AGENTS.md) にあります。
