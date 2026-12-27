# Third-Party Notices / サードパーティライセンス

MediaDeck is licensed under the [GNU General Public License v3.0](LICENSE) (GPL-3.0-only).
It uses the third-party software listed below. Each one stays under its own license.
The license texts are shown in the app, under **License Information**.
The `Licenses` folder next to the app holds this file, the license of MediaDeck, and the notice files that came with the packages and with FFmpeg, which list the software those packages include in turn.

MediaDeck は [GNU General Public License v3.0](LICENSE)（GPL-3.0-only）で公開しています。
下の表のサードパーティ製ソフトウェアを使っており、それぞれ元のライセンスに従います。
ライセンス文は、アプリの **ライセンス情報** 画面で確認できます。
アプリと同じ場所の `Licenses` フォルダーには、このファイル、MediaDeck のライセンス、各パッケージと FFmpeg に付いている表記のファイル（その中にさらに含まれるソフトウェアの一覧）を入れています。

## Shipped with the app / アプリに同梱されるもの

| Software | License | GPLv3 compatible | Notes |
| --- | --- | --- | --- |
| [.NET](https://github.com/dotnet/runtime) (.NET Runtime, .NET Desktop Runtime, Microsoft.Extensions.\*, System.Drawing.Common and others) | MIT | Yes | |
| [.NET Community Toolkit](https://github.com/CommunityToolkit/dotnet) (CommunityToolkit.Mvvm, CommunityToolkit.Common) | MIT | Yes | |
| [ASP.NET Core](https://github.com/dotnet/aspnetcore) (Microsoft.AspNetCore.App shared framework, including Kestrel) | MIT | Yes | Used by the LAN web viewer |
| [AutoDiAttributes](https://github.com/xm-i/AutoDiAttributes) | MIT | Yes | |
| [Entity Framework Core](https://github.com/dotnet/efcore) (Microsoft.EntityFrameworkCore.\*, Microsoft.Data.Sqlite) | MIT | Yes | |
| [FFmpeg](https://github.com/FFmpeg/FFmpeg) (GPL shared build from [FFmpeg-Builds](https://github.com/FFmpeg-Builds/FFmpeg-Builds), including x264, x265 and other GPL libraries) | GPL-3.0-or-later | Yes | Bundled as separate DLLs and executables (`gpl-shared`). The version, the source code locations and the libraries linked into it are in [FFmpeg-components.txt](MediaDeck/Licenses/FFmpeg-components.txt) |
| [FFMpegCore](https://github.com/rosenbjerg/FFMpegCore) | MIT | Yes | |
| [Flyleaf](https://github.com/SuRGeoNix/Flyleaf) (FlyleafLib, FlyleafLib.Controls.WinUI) | LGPL-3.0-or-later | Yes | |
| [Flyleaf.FFmpeg.ABI](https://github.com/SuRGeoNix/Flyleaf.FFmpeg.ABI) | MIT | Yes | Dependency of Flyleaf |
| [GenJsonConfig](https://github.com/xm-i/GenJsonConfig) | MIT | Yes | |
| [ImageMagick](https://github.com/ImageMagick/ImageMagick) | ImageMagick License | Yes | Included in Magick.NET |
| [Instances](https://github.com/rosenbjerg/Instances) | MIT | Yes | Dependency of FFMpegCore |
| [Magick.NET](https://github.com/dlemstra/Magick.NET) | Apache-2.0 | Yes | |
| [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) | Apache-2.0 | Yes | |
| [ObservableCollections](https://github.com/Cysharp/ObservableCollections) (ObservableCollections, ObservableCollections.R3) | MIT | Yes | |
| [QRCoder](https://github.com/Shane32/QRCoder) | MIT | Yes | Used by the LAN web viewer |
| [R3](https://github.com/Cysharp/R3) (R3, R3Extensions.WinUI3) | MIT | Yes | |
| [Reactive Extensions](https://github.com/dotnet/reactive) (System.Reactive, System.Interactive) | MIT | Yes | |
| [Serilog](https://github.com/serilog/serilog) (Serilog and its sinks/extensions) | Apache-2.0 | Yes | |
| [SharpCompress](https://github.com/adamhathcock/sharpcompress) | MIT | Yes | |
| [SharpGen](https://github.com/SharpGenTools/SharpGenTools) (SharpGen.Runtime) | MIT | Yes | Dependency of Vortice.Windows |
| [SQLite](https://sqlite.org/) (e_sqlite3) | Public domain | Yes | |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) | Apache-2.0 | Yes | Dependency of Entity Framework Core |
| [Velopack](https://github.com/velopack/velopack) | MIT | Yes | Portable version only |
| [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (Vortice.\*, including [Vortice.Mathematics](https://github.com/amerkoleci/Vortice.Mathematics)) | MIT | Yes | Dependency of Flyleaf |
| [WebView2 SDK](https://aka.ms/webview) (Microsoft.Web.WebView2) | BSD-3-Clause | Yes | Dependency of the Windows App SDK |
| [Windows App SDK](https://github.com/microsoft/WindowsAppSDK) (Microsoft.WindowsAppSDK) | Microsoft Software License Terms | See note | Windows platform runtime (WinUI 3) |
| [Windows Community Toolkit](https://github.com/CommunityToolkit/Windows) (CommunityToolkit.WinUI.\*) | MIT | Yes | |
| [Windows ML](https://github.com/microsoft/windowsml) (Microsoft.Windows.AI.MachineLearning, including ONNX Runtime and DirectML) | Microsoft Software License Terms | See note | Part of the Windows App SDK |
| [Windows SDK for .NET](https://aka.ms/WinSDKProjectURL) (Microsoft.Windows.SDK.NET.Ref, including [C#/WinRT](https://github.com/microsoft/CsWinRT), MIT) | Microsoft Software License Terms | See note | |
| [XAML Behaviors](https://github.com/microsoft/XamlBehaviors) (Microsoft.Xaml.Behaviors.WinUI.Managed) | MIT | Yes | Dependency of the Windows Community Toolkit |
| [XAML Map Control](https://github.com/ClemensFischer/XAML-Map-Control) | MIT | Yes | |
| [XmpCore](https://github.com/drewnoakes/xmp-core-dotnet) | BSD-3-Clause | Yes | Dependency of MetadataExtractor |

**Note on Windows App SDK:** The Windows App SDK is Microsoft's platform runtime that WinUI 3 apps run on. Its files are distributed with the app under Microsoft's own license terms and are not covered by MediaDeck's license. The same goes for Windows ML, which is part of it, and for the Windows SDK for .NET.

**Windows App SDK について:** Windows App SDK は WinUI 3 アプリが動く土台となる Microsoft のランタイムです。アプリに同梱していますが、Microsoft 独自のライセンスで配布されており、MediaDeck のライセンスの対象ではありません。その一部である Windows ML と、Windows SDK for .NET も同じです。

## Build and test only / ビルド・テストのみで使うもの

These are not shipped with the app. / アプリには同梱されません。

| Software | License |
| --- | --- |
| Microsoft.Windows.SDK.BuildTools, Microsoft.Windows.SDK.BuildTools.MSIX | Microsoft Software License Terms |
| Microsoft.CodeAnalysis (Roslyn) | MIT |
| xUnit, Microsoft.NET.Test.Sdk, coverlet.collector, Moq, Shouldly | Apache-2.0 / MIT / BSD-3-Clause |

## Images / 画像

Sample photos and videos in the README screenshots are from [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 or public domain). They are not shipped with the app.
The app icons are MediaDeck's own.

README のスクリーンショットに写っている写真・動画は Wikimedia Commons のもので、アプリには同梱されません。アプリのアイコンは MediaDeck 独自のものです。
