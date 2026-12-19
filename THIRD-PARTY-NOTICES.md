# Third-Party Notices / サードパーティライセンス

MediaDeck is licensed under the [GNU General Public License v3.0](LICENSE) (GPL-3.0-only).
It uses the third-party software listed below. Each one stays under its own license.
The full license texts of the main libraries are also shown in the app, under **License Information**.

MediaDeck は [GNU General Public License v3.0](LICENSE)（GPL-3.0-only）で公開しています。
下の表のサードパーティ製ソフトウェアを使っており、それぞれ元のライセンスに従います。
主なライブラリのライセンス全文は、アプリの **ライセンス情報** 画面でも確認できます。

## Shipped with the app / アプリに同梱されるもの

| Software | License | GPLv3 compatible | Notes |
| --- | --- | --- | --- |
| [FFmpeg](https://ffmpeg.org/) (GPL shared build from [FFmpeg-Builds](https://github.com/FFmpeg-Builds/FFmpeg-Builds), including x264, x265 and other GPL libraries) | GPL-3.0-or-later | Yes | Bundled as separate DLLs and executables (`gpl-shared`) |
| [Flyleaf](https://github.com/SuRGeoNix/Flyleaf) (FlyleafLib, FlyleafLib.Controls.WinUI) | LGPL-3.0-or-later | Yes | |
| Flyleaf.FFmpeg.ABI | MIT | Yes | |
| [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (Vortice.WinUI) | MIT | Yes | Dependency of Flyleaf |
| [FFMpegCore](https://github.com/rosenbjerg/FFMpegCore) | MIT | Yes | |
| [Magick.NET](https://github.com/dlemstra/Magick.NET) | Apache-2.0 | Yes | Includes [ImageMagick](https://imagemagick.org/) (ImageMagick License) |
| [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) | Apache-2.0 | Yes | |
| [SharpCompress](https://github.com/adamhathcock/sharpcompress) | MIT | Yes | |
| [Entity Framework Core](https://github.com/dotnet/efcore) (Microsoft.EntityFrameworkCore.Sqlite, Microsoft.Data.Sqlite) | MIT | Yes | |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) | Apache-2.0 | Yes | |
| [SQLite](https://sqlite.org/) (SQLitePCLRaw.lib.e_sqlite3) | Public domain | Yes | |
| [.NET](https://github.com/dotnet/runtime) / Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging | MIT | Yes | |
| [ASP.NET Core](https://github.com/dotnet/aspnetcore) (Microsoft.AspNetCore.App shared framework, including Kestrel) | MIT | Yes | Used by the LAN web viewer |
| [QRCoder](https://github.com/Shane32/QRCoder) | MIT | Yes | Used by the LAN web viewer |
| [System.Drawing.Common](https://github.com/dotnet/winforms) | MIT | Yes | Dependency of QRCoder |
| [Windows Community Toolkit](https://github.com/CommunityToolkit/Windows) (CommunityToolkit.WinUI.*) | MIT | Yes | |
| [.NET Community Toolkit](https://github.com/CommunityToolkit/dotnet) (CommunityToolkit.Mvvm) | MIT | Yes | |
| [R3](https://github.com/Cysharp/R3) (R3, R3Extensions.WinUI3) | MIT | Yes | |
| [ObservableCollections](https://github.com/Cysharp/ObservableCollections) (ObservableCollections, ObservableCollections.R3) | MIT | Yes | |
| [Reactive Extensions](https://github.com/dotnet/reactive) (System.Reactive, System.Interactive) | MIT | Yes | |
| [Serilog](https://github.com/serilog/serilog) (Serilog and its sinks/extensions) | Apache-2.0 | Yes | |
| [Velopack](https://github.com/velopack/velopack) | MIT | Yes | |
| [XAML Map Control](https://github.com/ClemensFischer/XAML-Map-Control) | MIT | Yes | |
| [AutoDiAttributes](https://github.com/xm-i/AutoDiAttributes) | MIT | Yes | Source generator (build time) |
| [GenJsonConfig](https://github.com/xm-i/GenJsonConfig) | MIT | Yes | Source generator (build time) |
| [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (Microsoft.WindowsAppSDK) | Microsoft Software License Terms | See note | Windows platform runtime (WinUI 3) |

**Note on Windows App SDK:** The Windows App SDK is Microsoft's platform runtime that WinUI 3 apps run on. It is distributed under Microsoft's own license terms and is not covered by MediaDeck's license.

**Windows App SDK について:** Windows App SDK は WinUI 3 アプリが動く土台となる Microsoft のランタイムです。Microsoft 独自のライセンスで配布されており、MediaDeck のライセンスの対象ではありません。

## Build and test only / ビルド・テストのみで使うもの

These are not shipped with the app. / アプリには同梱されません。

| Software | License |
| --- | --- |
| Microsoft.Windows.SDK.BuildTools | Microsoft Software License Terms |
| Microsoft.CodeAnalysis (Roslyn) | MIT |
| xUnit, Microsoft.NET.Test.Sdk, coverlet.collector, Moq, Shouldly | Apache-2.0 / MIT / BSD-3-Clause |

## Images / 画像

Sample photos and videos in the README screenshots are from [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 or public domain). They are not shipped with the app.
The app icons are MediaDeck's own.

README のスクリーンショットに写っている写真・動画は Wikimedia Commons のもので、アプリには同梱されません。アプリのアイコンは MediaDeck 独自のものです。
