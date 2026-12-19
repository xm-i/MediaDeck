<p align="center">
  <img src="MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck icon" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Get it from Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="Latest release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="License: GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="#english">English</a> ・ <a href="#日本語">日本語</a> ・ <a href="https://mediadeck.xm-i.net">Website</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: browsing a photo library, narrowing it down with a tag search, and opening a photo" />
</p>

---

<a id="english"></a>

## English

MediaDeck is a free, open-source media manager for Windows. Point it at the folders where your photos, videos, PDFs and ZIP files already live, and it builds a fast, searchable library on your PC. Tag things the way you think, filter by resolution, rating or date, see where your photos were taken on a map, and keep the library tidy as files change, even with tens of thousands of items.

### Why MediaDeck?

- **Your files stay where they are.** MediaDeck reads the folders you register. Nothing is imported, copied or uploaded, and the library (database and thumbnails) lives on your PC.
- **Fast, even with huge libraries.** Results appear while they are still loading, so scrolling and searching never freeze, whether you have 500 files or 50,000.
- **Search the way you think.** Type a tag, a folder, an album or a place, or compare properties like `prop.Width >= 3840` or `prop.Rate > 3`, and combine them freely.
- **Tags that understand spelling variations.** Give a tag a reading and aliases (for example "Mt. Fuji", "Fujisan", "富士山") and any of them finds it.
- **One place for everything.** Photos (including RAW and HEIF), videos, PDFs and ZIP archives sit side by side in the same library.
- **Free and open source** under the GNU General Public License v3.0, in English, Japanese, Chinese (Simplified and Traditional), Korean, German, Spanish, French, Brazilian Portuguese, Russian and Italian.

### Features

#### Search that keeps up with you

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Search bar with a tag token and the dialog for building a prop. condition (Rate ≥ 3)" />

- Search conditions become tokens you can mix: tags, folders, albums, places and free words.
- Tokens in a row are combined with AND; add rows with "+ OR" to match any of them. Right-click a token (or type a word starting with `-`) to exclude matches.
- Start with `prop.` to compare resolution, file size, rating, dates, media type and more.
- Save filters and sort orders as presets and switch between them in one click.
- Save the current search as a smart album: it sits in the album tree and shows the latest results each time you open it.

#### Tags with readings and aliases

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Search suggesting the Mt. Fuji tag, next to the Tag Manager showing its reading and aliases" />

- Organize tags into categories, and give each one a reading and any number of aliases.
- Nest tags under a parent tag (for example Animal > Cat). Searching or filtering by the parent also finds files tagged with its children.
- Add tags to many files at once from the detail pane, with suggestions as you type.
- Rate files and add notes, then search by them.

#### See where your photos were taken

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Map view with photo pins clustered by location" />

- Location data is read from your photos automatically.
- Nearby photos are grouped into clusters that split apart as you zoom in.
- Search by address or place name.
- List everything in the current map area.
- Set the location of photos that have none by right-clicking the map. It is stored in the library only; your files are not changed.

#### Group your library and jump straight to a group

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Grid grouped by folder with a collapsible list of groups on the side" />

- Group by date, folder, resolution, file size, rating and more.
- A collapsible list of groups lets you jump to any of them in large libraries.

#### Work in tabs, view your way

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Several tabs in the title bar, with the list view and the detail pane" />

- Grid, list, detail and map views, switchable at any time.
- Tabs and multiple windows like a web browser. Each tab remembers its own search, sort and layout.
- Built-in viewers for images, videos and PDFs, or open files in the app of your choice.

#### Keep the library tidy

| Duplicate finder | Change sync |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Duplicate finder listing identical files" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Window listing files moved or deleted outside MediaDeck" /> |

- Find identical files even when their names differ.
- Files moved, renamed or deleted in File Explorer are detected, and you choose which changes to apply.
- Pick any frame of a video as its thumbnail, or regenerate thumbnails in bulk.

#### Looks at home on Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck in light and dark themes with different accent colors" />

- Fluent design with light and dark themes, and a choice of accent colors.
- English, Japanese, Simplified Chinese, Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian and Italian UI.
- Updates itself in the app (Microsoft Store and portable versions).

### Supported files

| Type | Formats |
| --- | --- |
| Images | JPEG, PNG, GIF, BMP, TIFF, HEIF/HEIC, PSD, RAW (RAF), ICO, PCX, Netpbm, and more |
| Videos | MP4, MKV, AVI, MOV, WebM, WMV, and other formats FFmpeg can read |
| PDF | Page previews and thumbnails |
| Archives | ZIP, 7z, RAR (an image inside is used as the thumbnail; 7z and RAR are added to the target extensions for new installs only, so existing users add them in Settings) |

### Get started

**Requirements:** Windows 10 version 1809 or later, or Windows 11.

1. **Install** from the [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), or download the latest zip from [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) and extract it.
2. **Add your folders** in the Folder Manager. MediaDeck scans them in the background, and you can start browsing right away.
3. **Search, tag and explore.** Type in the search bar, add tags from the detail pane, or switch to the map view.

### Keyboard shortcuts

| Key | Action |
| --- | --- |
| `Enter` | Open the selected file |
| `F2` | Rename the selected file (the rating and tags are kept) |
| `Delete` | Remove the selected files from the library (the files themselves are kept) |
| `Ctrl+F` | Focus the search bar |
| `Ctrl+T` | New tab |
| `Ctrl+W` | Close the tab |
| `←` / `→` | Previous / next file in the detail viewer |
| `Shift+←` / `Shift+→` | Back / forward 5 seconds in a video in the detail viewer |
| `F11` | Full screen preview in the detail viewer (`F11` or `Esc` to exit) |
| `F5` | Slideshow from the current file in the detail viewer (`Space` to pause, `Esc` to end) |
| `PageUp` / `PageDown`, mouse wheel | Turn the pages of a ZIP / 7z / RAR archive in the detail viewer |

### Settings and command-line options

Settings are created on first launch and can be changed in the app: scanned folders and file types, loading batch sizes, external programs per media type (for example VLC), thumbnail size and quality, accent color, and display language.

To keep the library in a specific folder (the settings, state files, thumbnails and database are stored under it), start MediaDeck with `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`, `--base=<path>` and `/base:<path>` are all accepted.

### Feedback

Found a bug or have an idea? Send feedback from the app, or open an [issue](https://github.com/xm-i/MediaDeck/issues).

### License

MediaDeck is released under the [GNU General Public License v3.0](LICENSE) (GPL-3.0-only). You can get the source code of each version from this repository and its [release tags](https://github.com/xm-i/MediaDeck/tags).

Versions up to v1.2.0 were released under the MIT License, and they stay under it.

The libraries that MediaDeck uses and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Sample photos and videos shown in the screenshots are from [Wikimedia Commons](https://commons.wikimedia.org/) under CC BY, CC BY-SA, CC0 or public domain. Authors and licenses are listed in [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

---

<a id="日本語"></a>

## 日本語

MediaDeck は、Windows 向けの無料・オープンソースのメディア管理アプリです。写真・動画・PDF・ZIP が入っているフォルダを登録するだけで、PC の中に高速に検索できるライブラリを作ります。自分の言葉でタグを付け、解像度・評価・日付で絞り込み、撮影場所を地図で振り返り、ファイルが動いてもライブラリを整った状態に保てます。数万件のライブラリでも快適です。

### MediaDeck の魅力

- **ファイルは今の場所のまま。** 登録したフォルダを読み取るだけで、取り込み・コピー・アップロードはしません。ライブラリ（データベースとサムネイル）も PC の中に保存されます。
- **大量のファイルでも速い。** 読み込みの途中から結果が表示され、スクロールも検索も止まりません。500 件でも 50,000 件でも同じ感覚で使えます。
- **思いついた条件でそのまま検索。** タグ・フォルダ・アルバム・地名を入力したり、`prop.Width >= 3840` や `prop.Rate > 3` のようにプロパティで比較したりでき、自由に組み合わせられます。
- **表記ゆれに強いタグ。** タグに読み仮名や別名（例:「富士山」「ふじさん」「Mt. Fuji」）を登録しておけば、どれで探しても見つかります。
- **全部まとめてひとつの場所で。** 写真（RAW・HEIF を含む）、動画、PDF、ZIP を同じライブラリで並べて扱えます。
- **無料のオープンソース**（GNU General Public License v3.0）。日本語・英語・中国語（簡体字・繁体字）・韓国語・ドイツ語・スペイン語・フランス語・ポルトガル語（ブラジル）・ロシア語・イタリア語に対応しています。

### 機能

#### 考えるスピードについてくる検索

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="タグのトークンと、prop. の条件（Rate ≥ 3）を作るダイアログを開いた検索バー" />

- 検索条件はトークンとして組み合わせられます（タグ、フォルダ、アルバム、地名、フリーワード）。
- 1 行の中のトークンは AND、「＋ OR」で足した行同士は OR で結ばれます。トークンを右クリック（または `-` から始まる単語を入力）すると、一致するものを除外できます。
- `prop.` から始めると、解像度・ファイルサイズ・評価・日時・メディアの種類などで比較できます。
- フィルターと並べ替えをプリセットとして保存し、ワンクリックで切り替えられます。
- 今の検索条件をスマートアルバムとして保存できます。アルバムツリーに並び、開くたびに最新の結果を表示します。

#### 読み仮名と別名を持てるタグ

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="検索候補に出た Mt. Fuji タグと、読み仮名・別名を表示したタグマネージャー" />

- タグをカテゴリで整理し、読み仮名や別名をいくつでも登録できます。
- タグに親タグを設定して階層にできます（例: 動物 > 猫）。親タグで検索・フィルターすると、子のタグが付いたファイルも見つかります。
- 詳細ペインから複数のファイルにまとめてタグを付けられ、入力中は候補が表示されます。
- 評価やメモを付けて、それで検索することもできます。

#### 撮影した場所を地図で振り返る

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="撮影地ごとに写真のピンがまとまって表示される地図表示" />

- 写真の位置情報を自動で読み取ります。
- 近くの写真はまとめて表示され、拡大すると分かれていきます。
- 住所や地名でも検索できます。
- 表示中の範囲に写っているものを一覧で見られます。
- 位置情報のない写真には、地図を右クリックして場所を設定できます。設定はライブラリにだけ保存し、ファイルは書き換えません。

#### グループ分けして、目当てのグループへすぐ移動

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="フォルダでグループ分けしたグリッドと、横の折りたためるグループ一覧" />

- 日付・フォルダ・解像度・ファイルサイズ・評価などでグループ分けできます。
- 折りたためるグループ一覧から、大きなライブラリでも目的のグループへすぐ移動できます。

#### タブで並行作業、好きな表示で

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="タイトルバーに並ぶ複数のタブと、リスト表示・詳細ペイン" />

- グリッド・リスト・詳細・地図の 4 つの表示をいつでも切り替えられます。
- ブラウザのようにタブや別ウィンドウを開けます。検索条件・並べ替え・レイアウトはタブごとに保存されます。
- 画像・動画・PDF はアプリ内で表示でき、好きな外部アプリで開くこともできます。

#### ライブラリをきれいに保つ

| 重複ファイルの検出 | 変更の同期 |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="中身が同じファイルを一覧表示する重複検出" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="MediaDeck の外で移動・削除されたファイルの一覧" /> |

- ファイル名が違っていても、中身が同じファイルを見つけます。
- エクスプローラーでの移動・名前変更・削除を検出し、どの変更を反映するかを選べます。
- 動画の好きなシーンをサムネイルにしたり、サムネイルをまとめて作り直したりできます。

#### Windows になじむデザイン

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="ライトテーマとダークテーマ、異なるアクセントカラーの MediaDeck" />

- Fluent デザインで、ライト・ダークテーマとアクセントカラーを選べます。
- 日本語・英語・簡体字中国語・繁体字中国語・韓国語・ドイツ語・スペイン語・フランス語・ポルトガル語（ブラジル）・ロシア語・イタリア語の表示に対応しています。
- アプリ内から更新できます（Microsoft Store 版・ポータブル版の両方）。

### 対応ファイル

| 種類 | 形式 |
| --- | --- |
| 画像 | JPEG, PNG, GIF, BMP, TIFF, HEIF/HEIC, PSD, RAW (RAF), ICO, PCX, Netpbm など |
| 動画 | MP4, MKV, AVI, MOV, WebM, WMV など、FFmpeg が読める形式 |
| PDF | ページのプレビューとサムネイル |
| アーカイブ | ZIP・7z・RAR（中の画像をサムネイルに使用。7z・RAR は新規インストール時のみ対象拡張子に入るため、既存の環境では設定で追加してください） |

### はじめかた

**動作環境:** Windows 10 バージョン 1809 以降、または Windows 11

1. **インストール:** [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4) から入手するか、[GitHub Releases](https://github.com/xm-i/MediaDeck/releases) から最新の zip をダウンロードして展開します。
2. **フォルダを登録:** フォルダマネージャーでフォルダを追加します。スキャンはバックグラウンドで進むので、すぐに閲覧を始められます。
3. **検索・タグ付け・探索:** 検索バーに入力したり、詳細ペインからタグを付けたり、地図表示に切り替えたりしてみてください。

### キーボードショートカット

| キー | 操作 |
| --- | --- |
| `Enter` | 選択したファイルを開く |
| `F2` | 選択したファイルの名前を変更（評価やタグはそのまま） |
| `Delete` | 選択したファイルをライブラリから外す（ファイル自体は残ります） |
| `Ctrl+F` | 検索バーへ移動 |
| `Ctrl+T` | 新しいタブ |
| `Ctrl+W` | タブを閉じる |
| `←` / `→` | 詳細ビューアで前後のファイルへ |
| `Shift+←` / `Shift+→` | 詳細ビューアで動画を 5 秒戻す / 進める |
| `F11` | 詳細ビューアでプレビューを全画面表示（`F11` か `Esc` で戻る） |
| `F5` | 詳細ビューアで今のファイルからスライドショー（`Space` で一時停止、`Esc` で終了） |
| `PageUp` / `PageDown`・マウスホイール | 詳細ビューアで ZIP・7z・RAR の中の画像をページとしてめくる |

### 設定と起動オプション

設定ファイルは初回起動時に作られ、アプリ内で変更できます。スキャンするフォルダと拡張子、読み込み件数、メディアの種類ごとの外部プログラム（VLC など）、サムネイルのサイズと品質、アクセントカラー、表示言語を設定できます。

ライブラリを特定のフォルダに置きたいとき（設定・状態ファイル・サムネイル・データベースがその下に保存されます）は、`--base` を付けて起動します。

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`、`--base=<path>`、`/base:<path>` のどの書き方でも指定できます。

### フィードバック

不具合やご要望は、アプリ内のフィードバック送信か [Issue](https://github.com/xm-i/MediaDeck/issues) からお寄せください。

### ライセンス

MediaDeck は [GNU General Public License v3.0](LICENSE)（GPL-3.0-only）で公開しています。各バージョンのソースコードは、このリポジトリと[リリースのタグ](https://github.com/xm-i/MediaDeck/tags)から入手できます。

v1.2.0 までのバージョンは MIT License で公開しており、それらは引き続き MIT License のままです。

MediaDeck が使っているライブラリとそのライセンスは [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) にまとめています。

スクリーンショットに写っているサンプルの写真・動画は [Wikimedia Commons](https://commons.wikimedia.org/) のもの（CC BY / CC BY-SA / CC0 / パブリックドメイン）です。作者とライセンスは [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv) にあります。

---

## Development / 開発者向け情報

### Tech stack / 技術スタック

- .NET 11 / WinUI 3 (Windows App SDK), MVVM
- [R3](https://github.com/Cysharp/R3) for reactive state and commands
- SQLite (Entity Framework Core)
- Magick.NET, MetadataExtractor (images and metadata), FFMpegCore / FlyleafLib (video), SharpCompress (7z / RAR)
- Serilog, GenJsonConfig (settings), AutoDiAttributes (DI source generator)

### Project layout / プロジェクト構成

```
MediaDeck/
├── MediaDeck/                   # WinUI 3 app (views, styles)
├── MediaDeck.ViewModels/        # ViewModels (R3)
├── MediaDeck.Core/              # Domain models, search, services
├── MediaDeck.MediaItemTypes/    # Per-media-type logic (image, video, PDF, archive)
├── MediaDeck.MediaItemTypes.UI/ # Per-media-type UI
├── MediaDeck.Store/             # Settings and state persistence
├── MediaDeck.Composition/       # Shared contracts, DI, database (EF Core)
├── MediaDeck.Common/            # Base classes and helpers
└── lib/                         # Submodules and analyzers
```

Coding rules for contributors and AI assistants are in [AGENTS.md](AGENTS.md). / コントリビューター・AI アシスタント向けの規約は [AGENTS.md](AGENTS.md) にあります。

### Build / ビルド

```powershell
git clone --recursive https://github.com/xm-i/MediaDeck.git
cd MediaDeck
dotnet build -r win-x64
dotnet test MediaDeck.Core.Tests
```
