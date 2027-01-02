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
  <a href="README.zh-Hans.md">简体中文</a> ・
  <b>繁體中文</b> ・
  <a href="README.ko.md">한국어</a> ・
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">官方網站</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: 瀏覽相片媒體櫃、以標籤搜尋縮小範圍，然後開啟相片" />
</p>

---

MediaDeck 是適用於 Windows 的免費開放原始碼媒體管理應用程式。只要加入存放相片、影片、PDF 和 ZIP 檔案的資料夾，它就會在您的電腦上建立可快速搜尋的媒體櫃。您可以依自己的習慣加上標籤，依解析度、評等或日期篩選，在地圖上查看相片的拍攝地點，並在檔案變動時讓媒體櫃保持整齊，即使有數萬個項目也同樣順暢。

## 為什麼選擇 MediaDeck？

- **檔案留在原本的位置。** MediaDeck 只會讀取您登錄的資料夾，不會匯入、複製或上傳任何檔案。媒體櫃（資料庫和縮圖）也儲存在您的電腦上。
- **媒體櫃再大也很快。** 載入途中就會顯示結果，捲動和搜尋都不會停頓，無論是 500 個檔案還是 50,000 個檔案。
- **想到什麼就搜尋什麼。** 輸入標籤、資料夾、相簿或地點，或以 `prop.Width >= 3840`、`prop.Rate > 3` 這類條件比較屬性，並可自由組合。
- **標籤能辨識不同寫法。** 為標籤設定讀音和別名（例如「富士山」、「Fujisan」、「Mt. Fuji」），用其中任何一個都找得到。
- **所有內容集中在一處。** 相片（包括 RAW 和 HEIF）、影片、PDF 和 ZIP 封存檔都在同一個媒體櫃中。
- **免費且開放原始碼**，採用 GNU General Public License v3.0，介面支援 11 種語言。

## 功能

### 跟得上思緒的搜尋

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="搜尋列中的標籤條件，以及用來建立 prop. 條件（Rate ≥ 3）的對話方塊" />

- 搜尋條件會變成可自由組合的項目: 標籤、資料夾、相簿、地點和字詞。
- 同一列內的條件以 AND 組合；以「+ OR」新增的列之間以 OR 組合。以滑鼠右鍵按一下條件（或輸入以 `-` 開頭的字詞）可排除符合的項目。
- 以 `prop.` 開頭可比較解析度、檔案大小、評等、日期、媒體類型等。
- 將篩選和排序儲存為預設集，按一下即可切換。
- 將目前的搜尋條件儲存為智慧相簿: 它會顯示在相簿樹狀結構中，每次開啟時都會顯示最新結果。

### 具有讀音和別名的標籤

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="搜尋建議中的 Mt. Fuji 標籤，以及顯示其讀音和別名的標籤管理視窗" />

- 以類別整理標籤，並為每個標籤設定讀音和任意數量的別名。
- 可以將標籤放在上層標籤之下（例如 動物 > 貓）。以上層標籤搜尋或篩選時，也會找到加上其下層標籤的檔案。
- 在詳細資料窗格中一次為多個檔案加上標籤，輸入時會顯示建議。
- 為檔案評等並加上備註，再依此搜尋。
- 可以從影像和 `.xmp` 檔案中讀取在 Lightroom、digiKam 等軟體中為相片加入的評等和關鍵字並匯入。匯入前可以確認內容，原始檔案不會被修改。

### 查看相片的拍攝地點

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="依地點聚合相片圖釘的地圖檢視" />

- 自動讀取相片中的位置資訊。
- 相近的相片會聚合顯示，放大後逐漸分開。
- 可依地址或地名搜尋。
- 可用清單檢視目前地圖範圍中的所有項目。
- 對於沒有位置資訊的相片，可在地圖上按滑鼠右鍵來設定位置。位置只會儲存在媒體櫃中，不會變更您的檔案。

### 分組瀏覽，直接前往目標群組

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="依資料夾分組的網格，旁邊是可摺疊的群組清單" />

- 可依日期、資料夾、解析度、檔案大小、評等等分組。
- 透過可摺疊的群組清單，在大型媒體櫃中也能直接跳到任何群組。

### 以索引標籤作業，檢視方式隨您選擇

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="標題列中的多個索引標籤，以及清單檢視和詳細資料窗格" />

- 可隨時切換網格、清單、詳細資料、地圖和行事曆檢視。
- 像瀏覽器一樣使用索引標籤和多個視窗。每個索引標籤都會記住各自的搜尋條件、排序和版面配置。
- 內建影像、影片和 PDF 檢視器，也可以用您喜歡的應用程式開啟檔案。
- 選取 2 到 4 張影像，然後在右鍵選單中選擇[並排比較]，即可同步縮放和移動來進行對照。不必離開比較畫面，就能評等、新增標籤，或逐張移除候選影像，直到只剩最後一張。
- 直接從縮圖的位置開始: 從縮圖對應的畫面播放影片，或從用作縮圖的那一頁開啟 PDF 或封存檔。支援指定起始位置的外部程式也能這樣開啟。
- 只要在網格中將滑鼠指標停留在影片上，即可播放靜音預覽。也可以在設定中關閉此功能。

### 用手機或平板電腦瀏覽

- 從功能表啟動「Web 檢視器」並掃描 QR 代碼，即可在瀏覽器中開啟媒體櫃，不需要在裝置上安裝應用程式。
- 可利用標籤和資料夾建議來搜尋、變更排序，並檢視相片和影片。
- HEIC、RAW、MKV、WMV 等瀏覽器無法顯示的格式會即時轉換。
- 只有同一區域網路內的裝置才能連線。您也可以要求輸入 PIN，並啟用 HTTPS。請僅在家用網路等信任的網路中使用。

### 讓媒體櫃井然有序

| 尋找重複檔案 | 檔案同步確認 |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="列出內容相同檔案的尋找重複檔案視窗" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="列出在 MediaDeck 之外移動或刪除的檔案的視窗" /> |

- 即使檔案名稱不同，也能找出內容相同的檔案。
- 可偵測在檔案總管中移動、重新命名或刪除的檔案，並由您選擇要套用哪些變更。
- 可選擇影片的任一畫面作為縮圖，也可以批次重新產生縮圖。
- 在「統計資料」中查看各類型的數量和大小、各年份的相片數量，以及最常用的標籤；按一下無標籤檔案等項目即可搜尋。

### 與 Windows 融為一體的設計

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="使用淺色和深色佈景主題以及不同輔色的 MediaDeck" />

- 採用 Fluent 設計，支援淺色和深色佈景主題，並可選擇輔色。
- 介面支援英文、日文、簡體中文、繁體中文、韓文、德文、西班牙文、法文、葡萄牙文（巴西）、俄文和義大利文。
- 可在應用程式內更新（Microsoft Store 版和可攜版皆支援）。

## 支援的檔案

| 類型 | 格式 |
| --- | --- |
| 影像 | JPEG、PNG、GIF、BMP、TIFF、WebP、HEIF/HEIC、PSD、RAW (CR2、CR3、NEF、ARW、DNG、ORF、RW2、RAF、PEF)、ICO、PCX、Netpbm 等（WebP、PSD 和 RAW 僅在全新安裝時加入目標副檔名，現有使用者請在設定中新增） |
| 影片 | MP4、MKV、AVI、MOV、WebM、WMV，以及 FFmpeg 可讀取的其他格式 |
| PDF | 頁面預覽和縮圖 |
| 封存檔 | ZIP、7z、RAR（使用其中的影像作為縮圖；7z 和 RAR 僅在全新安裝時加入目標副檔名，現有使用者請在設定中新增） |

## 開始使用

**系統需求:** Windows 10 版本 1809 或更新版本，或 Windows 11。

1. **安裝:** 從 [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4) 取得，或從 [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) 下載最新的 zip 並解壓縮。
2. **加入資料夾:** 在「資料夾管理」中加入資料夾。掃描會在背景進行，您可以立即開始瀏覽。
3. **搜尋、加上標籤、探索:** 在搜尋列中輸入內容、從詳細資料窗格加上標籤，或切換到地圖檢視。

## 鍵盤快速鍵

| 按鍵 | 動作 |
| --- | --- |
| `Enter` | 開啟選取的檔案 |
| `F2` | 重新命名選取的檔案（保留評等和標籤） |
| `Delete` | 從媒體櫃移除選取的檔案（檔案本身會保留） |
| `Ctrl+F` | 移至搜尋列 |
| `Ctrl+T` | 新增索引標籤 |
| `Ctrl+W` | 關閉索引標籤 |
| `Ctrl+B` | 顯示或隱藏左窗格 |
| `Ctrl+Shift+B` | 顯示或隱藏詳細資料窗格 |
| `Enter` / `Ctrl+Enter` | 僅依在左窗格等處選取的值搜尋 / 將其加入搜尋條件（也可使用按一下 / Ctrl+按一下） |
| `Alt+←` / `Alt+→` | 在搜尋記錄中返回 / 前進 |
| `←` / `→` | 在詳細資料檢視器中切換到上一個 / 下一個檔案 |
| `Shift+←` / `Shift+→` | 在詳細資料檢視器中將影片倒轉 / 快轉 5 秒 |
| `F11` | 在詳細資料檢視器中全螢幕預覽（按 `F11` 或 `Esc` 結束） |
| `F5` | 在詳細資料檢視器中從目前的檔案開始投影片放映（按 `Space` 暫停，按 `Esc` 結束） |
| `PageUp` / `PageDown` | 在詳細資料檢視器中翻閱 PDF 或 ZIP / 7z / RAR 封存檔的頁面（也可使用滑鼠滾輪） |
| `←` / `→` | 在比較畫面中切換要評等和新增標籤的影像（按 `Esc` 關閉） |
| `Esc` | 從在 MediaDeck 中開啟的檔案返回清單（開啟期間可使用與詳細資料檢視器相同的按鍵） |
| `1`–`5` / `0` | 在網格、清單、詳細資料檢視器（包括全螢幕和投影片放映）和比較畫面中，為選取的檔案評等 / 恢復為未評等（也可使用數字鍵台） |
| `F1` | 開啟鍵盤快速鍵清單 |
| `Ctrl+,` | 開啟設定 |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | 切換到從左數第 1～8 個索引標籤 / 最後一個索引標籤 |
| `Ctrl+Shift+1`–`Ctrl+Shift+5` | 切換檢視（依右下角按鈕的順序） |
| `Ctrl+R` | 以目前的條件重新搜尋 |
| `Ctrl++` / `Ctrl+-` | 放大 / 縮小縮圖 |
| `Shift+Delete` | 移至資源回收筒 |
| `Ctrl+C` / `Ctrl+Shift+C` | 複製檔案 / 複製檔案路徑 |
| `Ctrl+E` | 開啟資料夾 |
| `Ctrl+M` | 移動至其他資料夾 |
| `Ctrl+D` | 並排比較 |
| `F` | 新增至我的最愛 / 從我的最愛移除 |
| `Space` | 播放 / 暫停影片（投影片放映期間為暫停 / 繼續放映） |
| `M` | 影片靜音 / 取消靜音 |
| `,` / `.` | 將影片倒退 / 前進一格 |

## 設定和命令列選項

設定會在首次啟動時建立，並可在應用程式中變更: 掃描的資料夾和檔案類型、每次載入的數量、各媒體類型使用的外部程式（例如 VLC）、縮圖的顯示方式與大小、輔色，以及顯示語言。若未將外部程式設為該媒體類型的預設，檔案會在 MediaDeck 中開啟。

若要將媒體櫃放在特定資料夾中（設定、狀態檔案、縮圖和資料庫都會儲存在其中），請以 `--base` 啟動 MediaDeck:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`、`--base=<path>` 和 `/base:<path>` 這幾種寫法都可以使用。

## 意見反應

發現問題或有好點子嗎？請從應用程式傳送意見反應，或建立 [Issue](https://github.com/xm-i/MediaDeck/issues)。

## 授權

MediaDeck 依據 [GNU General Public License v3.0](../../LICENSE)（GPL-3.0-only）發行。各版本的原始碼可從此存放庫及其[發行標籤](https://github.com/xm-i/MediaDeck/tags)取得。

v1.2.0 及更早版本依據 MIT License 發行，並繼續適用該授權。

MediaDeck 使用的程式庫及其授權列於 [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)。

螢幕擷取畫面中的範例相片和影片來自 [Wikimedia Commons](https://commons.wikimedia.org/)，採用 CC BY、CC BY-SA、CC0 或屬於公有領域。作者和授權列於 [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv)。

## 開發

技術堆疊、專案結構和建置步驟請參閱[英文版 README](../../README.md#development)。適用於貢獻者和 AI 助理的規範請參閱 [AGENTS.md](../../AGENTS.md)（日文）。
