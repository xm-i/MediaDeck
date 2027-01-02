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
  <a href="README.ja.md">日本語</a> ・
  <b>简体中文</b> ・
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
  <a href="https://mediadeck.xm-i.net">官方网站</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck：浏览照片库，通过标签搜索缩小范围，然后打开照片" />
</p>

---

MediaDeck 是一款适用于 Windows 的免费开源媒体管理应用。只需添加存放照片、视频、PDF 和 ZIP 文件的文件夹，它就会在您的电脑上建立一个可快速搜索的媒体库。您可以按自己的习惯添加标签，按分辨率、评分或日期筛选，在地图上查看照片的拍摄地点，并在文件发生变化时保持媒体库井然有序，即使有数万个项目也同样流畅。

## 为什么选择 MediaDeck？

- **文件保持在原来的位置。** MediaDeck 只读取您添加的文件夹，不会导入、复制或上传任何文件。媒体库（数据库和缩略图）也保存在您的电脑上。
- **媒体库再大也很快。** 加载过程中就会显示结果，滚动和搜索都不会卡住，无论是 500 个文件还是 50,000 个文件。
- **想到什么就搜什么。** 输入标签、文件夹、相册或地点，或者用 `prop.Width >= 3840`、`prop.Rate > 3` 这样的条件比较属性，并可自由组合。
- **标签能识别不同写法。** 为标签设置读音和别名（例如“富士山”“Fujisan”“Mt. Fuji”），用其中任何一个都能找到。
- **所有内容集中在一处。** 照片（包括 RAW 和 HEIF）、视频、PDF 和 ZIP 压缩文件都在同一个媒体库中。
- **免费开源**，采用 GNU General Public License v3.0，界面支持 11 种语言。

## 功能

### 跟得上思路的搜索

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="搜索栏中的标签条件，以及用于创建 prop. 条件（Rate ≥ 3）的对话框" />

- 搜索条件会变成可自由组合的标记：标签、文件夹、相册、地点和关键词。
- 同一行内的条件以 AND 组合；用“+ OR”添加的行之间以 OR 组合。右键单击某个条件（或输入以 `-` 开头的词）可排除匹配项。
- 以 `prop.` 开头可比较分辨率、文件大小、评分、日期、媒体类型等。
- 将筛选和排序保存为预设，一键即可切换。
- 将当前搜索条件保存为智能相册：它会显示在相册树中，每次打开时都会显示最新结果。

### 带读音和别名的标签

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="搜索建议中的 Mt. Fuji 标签，以及显示其读音和别名的标签管理窗口" />

- 用类别整理标签，并为每个标签设置读音和任意数量的别名。
- 可以将标签放在父标签之下（例如 动物 > 猫）。按父标签搜索或筛选时，也会找到带有其子标签的文件。
- 在详细信息窗格中一次为多个文件添加标签，输入时会显示建议。
- 为文件评分和添加备注，并据此搜索。
- 可以从图像和 `.xmp` 文件中读取在 Lightroom、digiKam 等软件中为照片添加的评分和关键字并导入。导入前可以确认内容，原始文件不会被修改。

### 查看照片的拍摄地点

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="按地点聚合照片图钉的地图视图" />

- 自动读取照片中的位置信息。
- 相近的照片会聚合显示，放大后逐渐分开。
- 可按地址或地名搜索。
- 可列出当前地图范围内的所有项目。
- 对于没有位置信息的照片，可在地图上单击右键来设置位置。位置只保存在媒体库中，不会修改您的文件。

### 分组浏览，直达目标分组

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="按文件夹分组的网格，旁边是可折叠的分组列表" />

- 可按日期、文件夹、分辨率、文件大小、评分等分组。
- 通过可折叠的分组列表，在大型媒体库中也能直接跳转到任意分组。

### 多选项卡操作，视图随心选

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="标题栏中的多个选项卡，以及列表视图和详细信息窗格" />

- 可随时切换网格、列表、详细信息、地图和日历视图。
- 像浏览器一样使用选项卡和多个窗口。每个选项卡都会记住各自的搜索条件、排序和布局。
- 内置图片、视频和 PDF 查看器，也可以用您喜欢的应用打开文件。
- 选择 2 到 4 张图片，然后在右键菜单中选择“并排比较”，即可同步缩放和移动来进行对比。无需离开比较画面，就能评分、添加标签，或逐张移除候选图片，直到只剩最后一张。
- 直接从缩略图的位置开始：从缩略图对应的画面播放视频，或从用作缩略图的那一页打开 PDF 或压缩文件。支持指定起始位置的外部程序也可以这样打开。
- 只需在网格中将鼠标指针停留在视频上，即可播放静音预览。也可以在设置中关闭此功能。

### 用手机或平板电脑浏览

- 从菜单启动“Web 查看器”并扫描二维码，即可在浏览器中打开媒体库，无需在设备上安装应用。
- 可借助标签和文件夹建议进行搜索、更改排序，并查看照片和视频。
- HEIC、RAW、MKV、WMV 等浏览器无法显示的格式会即时转换。
- 只有同一局域网内的设备才能连接。您还可以要求输入 PIN，并启用 HTTPS。请仅在家庭网络等可信的网络中使用。

### 让媒体库井井有条

| 重复文件检测 | 文件同步确认 |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="列出内容相同文件的重复文件检测窗口" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="列出在 MediaDeck 之外移动或删除的文件的窗口" /> |

- 即使文件名不同，也能找出内容相同的文件。
- 可检测在文件资源管理器中移动、重命名或删除的文件，并由您选择要应用哪些更改。
- 可选择视频的任意一帧作为缩略图，也可以批量重新生成缩略图。
- 在“统计信息”中查看各类型的数量和大小、各年份的照片数量以及最常用的标签；单击无标签文件等项目即可进行搜索。

### 与 Windows 融为一体的设计

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="使用浅色和深色主题以及不同主题色的 MediaDeck" />

- 采用 Fluent 设计，支持浅色和深色主题，并可选择主题色。
- 界面支持英语、日语、简体中文、繁体中文、韩语、德语、西班牙语、法语、葡萄牙语（巴西）、俄语和意大利语。
- 可在应用内更新（Microsoft Store 版和便携版均支持）。

## 支持的文件

| 类型 | 格式 |
| --- | --- |
| 图片 | JPEG、PNG、GIF、BMP、TIFF、WebP、HEIF/HEIC、PSD、RAW (CR2、CR3、NEF、ARW、DNG、ORF、RW2、RAF、PEF)、ICO、PCX、Netpbm 等（WebP、PSD 和 RAW 仅在全新安装时加入目标扩展名，现有用户请在设置中添加） |
| 视频 | MP4、MKV、AVI、MOV、WebM、WMV，以及 FFmpeg 可读取的其他格式 |
| PDF | 页面预览和缩略图 |
| 压缩文件 | ZIP、7z、RAR（使用其中的图片作为缩略图；7z 和 RAR 仅在全新安装时加入目标扩展名，现有用户请在设置中添加） |

## 快速入门

**系统要求：** Windows 10 版本 1809 或更高版本，或 Windows 11。

1. **安装：** 从 [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4) 获取，或从 [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) 下载最新的 zip 并解压缩。
2. **添加文件夹：** 在“文件夹管理”中添加文件夹。扫描在后台进行，您可以立即开始浏览。
3. **搜索、添加标签、探索：** 在搜索栏中输入内容，从详细信息窗格添加标签，或切换到地图视图。

## 键盘快捷键

| 按键 | 操作 |
| --- | --- |
| `Enter` | 打开所选文件 |
| `F2` | 重命名所选文件（保留评分和标签） |
| `Delete` | 从媒体库中移除所选文件（文件本身会保留） |
| `Ctrl+F` | 转到搜索栏 |
| `Ctrl+T` | 新建选项卡 |
| `Ctrl+W` | 关闭选项卡 |
| `Ctrl+B` | 显示或隐藏左窗格 |
| `Ctrl+Shift+B` | 显示或隐藏详细信息窗格 |
| `Enter` / `Ctrl+Enter` | 仅按在左窗格等处选择的值搜索 / 将其添加到搜索条件（也可使用单击 / Ctrl+单击） |
| `Alt+←` / `Alt+→` | 在搜索历史记录中后退 / 前进 |
| `←` / `→` | 在详细信息查看器中切换到上一个 / 下一个文件 |
| `Shift+←` / `Shift+→` | 在详细信息查看器中将视频后退 / 前进 5 秒 |
| `F11` | 在详细信息查看器中全屏预览（按 `F11` 或 `Esc` 退出） |
| `F5` | 在详细信息查看器中从当前文件开始幻灯片放映（按 `Space` 暂停，按 `Esc` 结束） |
| `PageUp` / `PageDown` | 在详细信息查看器中翻阅 PDF 或 ZIP / 7z / RAR 压缩文件的页面（也可使用鼠标滚轮） |
| `←` / `→` | 在比较画面中切换要评分和添加标签的图片（按 `Esc` 关闭） |
| `Esc` | 从在 MediaDeck 中打开的文件返回列表（打开期间可使用与详细信息查看器相同的按键） |
| `1`–`5` / `0` | 在网格、列表、详细信息查看器（包括全屏和幻灯片放映）和比较画面中，为所选文件评分 / 恢复为未评分（也可使用数字小键盘） |
| `F1` | 打开键盘快捷键列表 |
| `Ctrl+,` | 打开设置 |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | 切换到从左数第 1～8 个选项卡 / 最后一个选项卡 |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | 切换视图（按右下角按钮的顺序） |
| `Ctrl+R` | 使用当前条件重新搜索 |
| `Ctrl++` / `Ctrl+-` | 放大 / 缩小缩略图 |
| `Shift+Delete` | 移到回收站 |
| `Ctrl+C` / `Ctrl+Shift+C` | 复制文件 / 复制文件路径 |
| `Ctrl+E` | 打开文件夹 |
| `Ctrl+M` | 移动到其他文件夹 |
| `Ctrl+D` | 并排比较 |
| `F` | 添加到收藏 / 从收藏中移除 |
| `Space` | 播放 / 暂停视频（幻灯片放映期间为暂停 / 继续放映） |
| `M` | 视频静音 / 取消静音 |
| `,` / `.` | 将视频后退 / 前进一帧 |

## 设置和命令行选项

设置会在首次启动时创建，并可在应用中更改：扫描的文件夹和文件类型、每次加载的数量、各媒体类型使用的外部程序（例如 VLC）、缩略图的显示方式和尺寸、主题色以及显示语言。如果没有为该媒体类型将外部程序设为默认，文件会在 MediaDeck 中打开。

如果要将媒体库保存在指定的文件夹中（设置、状态文件、缩略图和数据库都会保存在其中），请使用 `--base` 启动 MediaDeck：

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`、`--base=<path>` 和 `/base:<path>` 这几种写法都可以使用。

## 反馈

发现了问题或有好的想法？请从应用内发送反馈，或提交 [Issue](https://github.com/xm-i/MediaDeck/issues)。

## 许可证

MediaDeck 依据 [GNU General Public License v3.0](../../LICENSE)（GPL-3.0-only）发布。各版本的源代码可从此存储库及其[发布标签](https://github.com/xm-i/MediaDeck/tags)获取。

v1.2.0 及更早版本依据 MIT License 发布，并继续适用该许可证。

MediaDeck 使用的库及其许可证列于 [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)。

屏幕截图中的示例照片和视频来自 [Wikimedia Commons](https://commons.wikimedia.org/)，采用 CC BY、CC BY-SA、CC0 或属于公有领域。作者和许可证列于 [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv)。

## 开发

技术栈、项目结构和构建步骤请参阅[英文版 README](../../README.md#development)。面向贡献者和 AI 助手的规范请参阅 [AGENTS.md](../../AGENTS.md)（日语）。
