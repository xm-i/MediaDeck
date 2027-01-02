<p align="center">
  <img src="MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <b>English</b> ・
  <a href="docs/readme/README.ja.md">日本語</a> ・
  <a href="docs/readme/README.zh-Hans.md">简体中文</a> ・
  <a href="docs/readme/README.zh-Hant.md">繁體中文</a> ・
  <a href="docs/readme/README.ko.md">한국어</a> ・
  <a href="docs/readme/README.de.md">Deutsch</a> ・
  <a href="docs/readme/README.es.md">Español</a> ・
  <a href="docs/readme/README.fr.md">Français</a> ・
  <a href="docs/readme/README.pt-BR.md">Português (Brasil)</a> ・
  <a href="docs/readme/README.ru.md">Русский</a> ・
  <a href="docs/readme/README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Website</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: browsing a photo library, narrowing it down with a tag search, and opening a photo" />
</p>

---

MediaDeck is a free, open-source media manager for Windows. Point it at the folders where your photos, videos, PDFs and ZIP files already live, and it builds a fast, searchable library on your PC. Tag things the way you think, filter by resolution, rating or date, see where your photos were taken on a map, and keep the library tidy as files change, even with tens of thousands of items.

## Why MediaDeck?

- **Your files stay where they are.** MediaDeck reads the folders you register. Nothing is imported, copied or uploaded, and the library (database and thumbnails) lives on your PC.
- **Fast, even with huge libraries.** Results appear while they are still loading, so scrolling and searching never freeze, whether you have 500 files or 50,000.
- **Search the way you think.** Type a tag, a folder, an album or a place, or compare properties like `prop.Width >= 3840` or `prop.Rate > 3`, and combine them freely.
- **Tags that understand spelling variations.** Give a tag a reading and aliases (for example "Mt. Fuji", "Fujisan", "富士山") and any of them finds it.
- **One place for everything.** Photos (including RAW and HEIF), videos, PDFs and ZIP archives sit side by side in the same library.
- **Free and open source** under the GNU General Public License v3.0, with a user interface in 11 languages.

## Features

### Search that keeps up with you

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Search bar with a tag token and the dialog for building a prop. condition (Rate ≥ 3)" />

- Search conditions become tokens you can mix: tags, folders, albums, places and free words.
- Tokens in a row are combined with AND; add rows with "+ OR" to match any of them. Right-click a token (or type a word starting with `-`) to exclude matches.
- Start with `prop.` to compare resolution, file size, rating, dates, media type and more.
- Save filters and sort orders as presets and switch between them in one click.
- Save the current search as a smart album: it sits in the album tree and shows the latest results each time you open it.

### Tags with readings and aliases

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Search suggesting the Mt. Fuji tag, next to the Tag Manager showing its reading and aliases" />

- Organize tags into categories, and give each one a reading and any number of aliases.
- Nest tags under a parent tag (for example Animal > Cat). Searching or filtering by the parent also finds files tagged with its children.
- Add tags to many files at once from the detail pane, with suggestions as you type.
- Rate files and add notes, then search by them.
- Import the ratings and keywords you gave your photos in Lightroom, digiKam and similar apps, reading them from the images and from `.xmp` files. You review what will be added first, and the original files are never changed.

### See where your photos were taken

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Map view with photo pins clustered by location" />

- Location data is read from your photos automatically.
- Nearby photos are grouped into clusters that split apart as you zoom in.
- Search by address or place name.
- List everything in the current map area.
- Set the location of photos that have none by right-clicking the map. It is stored in the library only; your files are not changed.

### Group your library and jump straight to a group

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Grid grouped by folder with a collapsible list of groups on the side" />

- Group by date, folder, resolution, file size, rating and more.
- A collapsible list of groups lets you jump to any of them in large libraries.

### Work in tabs, view your way

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Several tabs in the title bar, with the list view and the detail pane" />

- Grid, list, detail, map and calendar views, switchable at any time.
- Tabs and multiple windows like a web browser. Each tab remembers its own search, sort and layout.
- Built-in viewers for images, videos and PDFs, or open files in the app of your choice.
- Select 2 to 4 images and choose "Compare side by side" from the right-click menu to compare them with zoom and pan in sync. Rate and tag them without leaving the comparison, and remove candidates one by one until you are down to the last image.
- Start right at the thumbnail: play a video from the moment shown in its thumbnail, or open a PDF or an archive at the page used for it. External programs that accept a start position can do the same.
- Play a silent preview just by pointing at a video in the grid. You can turn this off in Settings.

### Browse from your phone or tablet

- Start the Web viewer from the menu and scan the QR code. Your library opens in the browser, with no app to install on the device.
- Search with tag and folder suggestions, change the sort order, and view photos and videos.
- Formats that browsers cannot show, such as HEIC, RAW, MKV and WMV, are converted on the fly.
- Only devices on the same local network can connect. You can also require a PIN and turn on HTTPS. Use it only on a network you trust, such as your home network.

### Keep the library tidy

| Duplicate File Finder | Review file changes |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Duplicate File Finder listing identical files" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Window listing files moved or deleted outside MediaDeck" /> |

- Find identical files even when their names differ.
- Files moved, renamed or deleted in File Explorer are detected, and you choose which changes to apply.
- Pick any frame of a video as its thumbnail, or regenerate thumbnails in bulk.
- See counts and sizes by type, photos by year, and your most used tags in Statistics, and click an item such as untagged files to search for it.

### Looks at home on Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck in light and dark themes with different accent colors" />

- Fluent design with light and dark themes, and a choice of accent colors.
- Available in English, Japanese, Simplified Chinese, Traditional Chinese, Korean, German, Spanish, French, Brazilian Portuguese, Russian and Italian.
- Updates itself in the app (Microsoft Store and portable versions).

## Supported files

| Type | Formats |
| --- | --- |
| Images | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm, and more (WebP, PSD, and RAW are added to the target extensions for new installs only, so existing users add them in Settings) |
| Videos | MP4, MKV, AVI, MOV, WebM, WMV, and other formats FFmpeg can read |
| PDF | Page previews and thumbnails |
| Archives | ZIP, 7z, RAR (an image inside is used as the thumbnail; 7z and RAR are added to the target extensions for new installs only, so existing users add them in Settings) |

## Get started

**Requirements:** Windows 10 version 1809 or later, or Windows 11.

1. **Install** from the [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), or download the latest zip from [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) and extract it.
2. **Add your folders** in the Folder Manager. MediaDeck scans them in the background, and you can start browsing right away.
3. **Search, tag and explore.** Type in the search bar, add tags from the detail pane, or switch to the map view.

## Keyboard shortcuts

| Key | Action |
| --- | --- |
| `Enter` | Open the selected file |
| `F2` | Rename the selected file (the rating and tags are kept) |
| `Delete` | Remove the selected files from the library (the files themselves are kept) |
| `Ctrl+F` | Focus the search bar |
| `Ctrl+T` | New tab |
| `Ctrl+W` | Close the tab |
| `Ctrl+B` | Show or hide the left pane |
| `Ctrl+Shift+B` | Show or hide the detail pane |
| `Enter` / `Ctrl+Enter` | Search only by the value selected in the left pane, etc. / add it to the search conditions (click / Ctrl+click works too) |
| `Alt+←` / `Alt+→` | Back / forward through the search history |
| `←` / `→` | Previous / next file in the detail viewer |
| `Shift+←` / `Shift+→` | Back / forward 5 seconds in a video in the detail viewer |
| `F11` | Full screen preview in the detail viewer (`F11` or `Esc` to exit) |
| `F5` | Slideshow from the current file in the detail viewer (`Space` to pause, `Esc` to end) |
| `PageUp` / `PageDown` | Turn the pages of a PDF or a ZIP / 7z / RAR archive in the detail viewer (the mouse wheel works too) |
| `←` / `→` | Switch the image to rate and tag in the comparison view (`Esc` to close) |
| `Esc` | Return to the list from a file opened inside MediaDeck (the detail viewer keys work there too) |
| `1`–`5` / `0` | Rate the selected files / set them back to unrated in the grid, the list, the detail viewer (including full screen and slideshow) and the comparison view (the numeric keypad works too) |
| `F1` | Open the list of keyboard shortcuts |
| `Ctrl+,` | Open Settings |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | Switch to the 1st–8th tab from the left / the last tab |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | Switch the view (in the order of the buttons at the bottom right) |
| `Ctrl+R` | Search again with the current conditions |
| `Ctrl++` / `Ctrl+-` | Larger / smaller thumbnails |
| `Shift+Delete` | Move to Recycle Bin |
| `Ctrl+C` / `Ctrl+Shift+C` | Copy the files / copy the file paths |
| `Ctrl+E` | Open file location |
| `Ctrl+M` | Move to another folder |
| `Ctrl+D` | Compare side by side |
| `F` | Add to / remove from favorites |
| `Space` | Play / pause the video (during a slideshow, pause / resume the slideshow) |
| `M` | Mute / unmute the video |
| `,` / `.` | Back / forward one frame in a video |

## Settings and command-line options

Settings are created on first launch and can be changed in the app: scanned folders and file types, loading batch sizes, external programs per media type (for example VLC), thumbnail display and size, accent color, and display language. Files open inside MediaDeck unless an external program is set as the default for the media type.

To keep the library in a specific folder (the settings, state files, thumbnails and database are stored under it), start MediaDeck with `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`, `--base=<path>` and `/base:<path>` are all accepted.

## Feedback

Found a bug or have an idea? Send feedback from the app, or open an [issue](https://github.com/xm-i/MediaDeck/issues).

## License

MediaDeck is released under the [GNU General Public License v3.0](LICENSE) (GPL-3.0-only). You can get the source code of each version from this repository and its [release tags](https://github.com/xm-i/MediaDeck/tags).

Versions up to v1.2.0 were released under the MIT License, and they stay under it.

The libraries that MediaDeck uses and their licenses are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Sample photos and videos shown in the screenshots are from [Wikimedia Commons](https://commons.wikimedia.org/) under CC BY, CC BY-SA, CC0 or public domain. Authors and licenses are listed in [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Development

### Tech stack

- .NET 11 / WinUI 3 (Windows App SDK), MVVM
- [R3](https://github.com/Cysharp/R3) for reactive state and commands
- SQLite (Entity Framework Core)
- Magick.NET, MetadataExtractor (images and metadata), FFMpegCore / FlyleafLib (video), SharpCompress (7z / RAR)
- ASP.NET Core Minimal API / Kestrel (web viewer)
- Serilog, GenJsonConfig (settings), AutoDiAttributes (DI source generator)

### Project layout

```
MediaDeck/
├── MediaDeck/                   # WinUI 3 app (views, styles)
├── MediaDeck.ViewModels/        # ViewModels (R3)
├── MediaDeck.Core/              # Domain models, search, services
├── MediaDeck.MediaItemTypes/    # Per-media-type logic (image, video, PDF, archive)
├── MediaDeck.MediaItemTypes.UI/ # Per-media-type UI
├── MediaDeck.WebViewer/         # Web viewer for phones and tablets (ASP.NET Core)
├── MediaDeck.Store/             # Settings and state persistence
├── MediaDeck.Composition/       # Shared contracts, DI, database (EF Core)
├── MediaDeck.Common/            # Base classes and helpers
└── lib/                         # Submodules and analyzers
```

Coding rules for contributors and AI assistants are in [AGENTS.md](AGENTS.md) (in Japanese).

### Build

```powershell
git clone --recursive https://github.com/xm-i/MediaDeck.git
cd MediaDeck
dotnet build
dotnet test MediaDeck.Core.Tests
```
