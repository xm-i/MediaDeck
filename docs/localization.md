# 多言語対応（ローカライズ）の運用

MediaDeck の UI 文字列とドキュメント類を多言語で提供するための方針と手順をまとめる（Issue #237）。

## 対応言語

| 言語 | 言語設定のタグ | リソースフォルダ | 状況 |
| --- | --- | --- | --- |
| 日本語 | `ja-JP` | `Strings/ja` | 対応済み（マスター） |
| 英語 | `en-US` | `Strings/en` | 対応済み |
| 簡体字中国語 | `zh-CN` | `Strings/zh-Hans` | 対応済み |
| 繁体字中国語 | `zh-TW` | `Strings/zh-Hant` | 対応済み |
| 韓国語 | `ko-KR` | `Strings/ko` | 対応済み |
| ドイツ語 | `de-DE` | `Strings/de` | 対応済み |
| スペイン語 | `es-ES` | `Strings/es` | 対応済み |
| フランス語 | `fr-FR` | `Strings/fr` | 対応済み |
| ポルトガル語（ブラジル） | `pt-BR` | `Strings/pt-BR` | 対応済み |
| ロシア語 | `ru-RU` | `Strings/ru` | 対応済み |
| イタリア語 | `it-IT` | `Strings/it` | 対応済み |

- アラビア語・ヘブライ語などの RTL 言語は当面対象外とする。
- 中国語のリソースフォルダは地域ではなく文字体系（`zh-Hans` / `zh-Hant`）で分ける。Windows のリソース解決は `zh-CN`・`zh-SG` を `zh-Hans` に、`zh-TW`・`zh-HK` を `zh-Hant` に対応付けるため、地域違いのシステム言語でも同じリソースが使われる。

## UI リソース（`.resw`）

- 日本語の `Strings/ja/Resources.resw` を正（マスター）とし、他の言語は日本語版から AI で翻訳・差分同期して生成・更新する。意味が曖昧な箇所は英語版で補う。
- リソースは `MediaDeck/Strings/` と `MediaDeck.MediaItemTypes.UI/Strings/` の 2 か所にある。キーを追加・変更・削除したら、両方のすべての言語を同時に更新する。
- XAML の `x:Uid` のキーは、その XAML と同じプロジェクトの `Strings` に置く（別のプロジェクトに置いたキーは引かれない）。コードから `IStringProvider` で使うキーは `MediaDeck/Strings` に置く。
- 画面やコードから使わなくなったキーは、すべての言語から削除する。
- 翻訳時に守ること:
  - キーは日本語版と完全に一致させる。
  - `{0}` などの書式プレースホルダーと改行の数を日本語版と揃える。引数番号は揃える必要があるが、書式指定（`{1:D2}` の `:D2` など）は言語の慣習に合わせて変えてよい（例: 年月のグループ見出しは `ja` が `{0}年{1}月`、`de` が `{1:D2}.{0}`）。
  - 製品名（MediaDeck）、ライセンス名、ファイル形式名（PDF など）、キー名（F2 など）、`AND` / `OR` は翻訳しない。
  - 言語変更までの導線（`NavMenu_Config.Text`、`Config_Language_*`、`LanguageConfigPage_*` など）は、読めない言語で起動しても言語設定にたどり着けるよう、日本語版と同じく「各言語の訳 / 英語」または「各言語の訳＋改行＋英語」の形にし、英語部分は変えない。「言語と地域」のページ名（`Config_Language_Name`）も、設定の一覧に収まるよう、併記する英語は `Language` だけにする（英語版は `Language & region`）。`Menu` のキーは英語のまま。
- 上記の食い違いは `MediaDeck.Core.Tests/Repository/RepositoryConsistencyTests.cs` が CI で検出する。

### 誤訳を防ぐ翻訳ルール

`RepositoryConsistencyTests` はキー・プレースホルダー・改行数・英語導線までは検証できるが、**UI の文脈に合わない誤訳や画面間の参照不整合は検出できない**。翻訳・更新時は次のルールを守る（#246・#247 のレビューで実際に発生した誤訳の再発防止）。

- **キー名や日本語文言だけで訳さず、実際の利用箇所（XAML / C#）を確認する**
  - 1 つのキーを複数の UI 文脈で共用していることがある。たとえば `VideoPlayer_TrackFormat`（「トラック {0}」）は音声トラックと字幕トラックの両メニューで共用されるため、近くに `VideoPlayer_AudioTracks` があっても「音轨 / 音軌」ではなく「轨道 / 軌道」と訳す。
- **UI 部品の役割に合う語形・品詞に揃える**
  - `ComboBox` や `RadioButtons` の選択肢になるキーは、値や文章と連結する前提の表現（`（等於）`、`以上（不含）`、`와(과) 같음` のような括弧・助詞付き）にしない（例: `FilterCreator_Comparison_*`）。
  - 同じ選択肢一覧の中で品詞を混ぜない（例: `Feedback_Category_BugReport` を `fr` で動詞句 `Signaler un bogue` にせず、他項目と揃えて名詞句 `Rapport de bogue` にする。`FileChangeFilter_Renamed` も同一覧の品詞に揃えて `fr` は `Renommage` にする）。
  - 技術・UI 文脈で意味が変わる語は直訳しない（例: 検索トークン種別の `SearchToken_Kind_Word` は `zh-Hans` で `单词` ではなく `关键词`、ドイツ語の `stack trace` は `Stapelüberwachung` ではなく `Stacktrace`）。
  - 「クリア / リセット」と「削除」を混同させない（例: `de` で `Clear` を一律に `Löschen` にせず、`Zurücksetzen` / `Leeren` を使い分ける）。
- **同一画面・隣接コントロール・相互参照先の文言を揃える**
  - ヒント文・確認ダイアログ・エラー文でボタン名・カテゴリ名・ウィンドウ名を参照する際は、**参照先キーの実際の訳語**と一致させる。マスター（日本語）に揺れがある場合でも、各言語内では実際に表示される表記に揃える（例: `TagManager_DeleteCategoryConfirmation_Content` は `TagCategory_Unassigned_Name` と同じ `无类别` / `無類別` / `범주 없음`）。
  - 絞り込みラジオボタンと一覧カードのバッジが同じ画面に並ぶ場合は、同じ概念を指す語にする（例: `FileChangeFilter_Renamed` と `FileChangeType_Renamed` を `de` で `Geändert` / `Umbenannt`、`fr` で `Modification` / `Renommé` と食い違わせない）。
  - 上下に並ぶプレースホルダー等の例示が重複して紛らわしくならないようにする（例: `NewAlbumDialog` / `RenameAlbumDialog` の名前例とパス例 `旅行/2024` で、名前例を同じ `旅行` にしない）。
- **同一ウィンドウ内で別の対象に同じ訳語を当てない**
  - 例: `zh-Hant` の更新通知ウィンドウでは `Release Notes` に `版本資訊` を使うため、別ウィンドウの「MediaDeck について」（`關於 MediaDeck`）への案内で `版本資訊畫面` と書くと混同する。
- **対象言語の Windows 標準用語・自然な一般語・重複のない表現を優先する**
  - 漢字が同じ・似ていても意味が異なる語に注意する（例: `zh-Hans` の `Archive` はセーブデータ寄りの `存档` ではなく `压缩文件`、`zh-Hant` の `Rating` は年齢制限寄りの `分級` ではなく Windows 標準の `評等`、`zh-Hant` のグリッド表示は罫線寄りの `格線` ではなく `網格`）。
  - `version v{0}` / `versión v{0}` のような接頭辞の重複を作らない（`v{0}` だけでよい）。
  - `"{path}"` のようにコマンドラインへそのまま渡る文字列リテラルの引用符は、各言語の引用符（`« … »` 等）へ変換せず ASCII の `"` を保つ。
  - 修飾キー（`Ctrl` / `Shift` 等）のローカライズ有無は言語内で統一する（例: `de` は `Strg` / `Umschalt` / `Leertaste` / `Entf`、`fr` は `Maj` / `Espace` / `Échap` / `Suppr`、`es` は `Mayús` / `Supr`、`it` は `Maiusc` / `Barra spaziatrice` / `Canc`）。
  - 省略記号は日本語版と同じく ASCII の `...` を使う（ダイアログやウィンドウを開くコマンドの末尾、読み込み中の表示など）。`…`（U+2026）と混在させない。
  - 入力例の小数は各言語の小数点記号で書く（`de` / `fr` / `es` / `it` / `pt-BR` / `ru` は `1,5GB`、`0,5`）。入力の解析（`DecimalSeparatorNormalizer`）はどの地域設定でもカンマ小数を受け付ける。例を並べるときの区切りはカンマ小数と紛れないよう `;` にする。
  - 「一覧から外す」操作（フォルダの登録解除、タグを外す等）を「削除」と訳さない。ディスク上のファイルやフォルダが消えると誤解されるため、`Remove` / `Entfernen` / `Retirer` / `移除` / `제거` 等を使い、確認ダイアログのボタンも同じ語にする。
  - ラテン文字の言語でボタン・ラベルが長くなる箇所に注意し、XAML 側でテキスト要素に固定 `Width` を付けない（`MinWidth` または `Auto` を使う）。

- **数と名詞を組み合わせる文言は複数形の仕組み（CLDR 規則）を使う**
  - 件数に応じて語形が変わる文言は `IStringProvider.GetPluralString(baseKey, count, args)`（Web ビューアは `WebViewerWebStrings.PluralNames` と `app.js` の `tPlural`）を使い、リソースキーを `{BaseKey}_One` / `{BaseKey}_Few` / `{BaseKey}_Many` / `{BaseKey}_Other` のサフィックス付きで定義する（サフィックス無しのベースキーは置かない）。
  - 言語ごとに必須のサフィックスが異なる（規則は `MediaDeck.Composition.Localization.PluralRules` で定義）:
    - `ja` / `zh-Hans` / `zh-Hant` / `ko`: `_Other` のみ
    - `en` / `de` / `es` / `fr` / `pt-BR` / `it`: `_One` と `_Other`
    - `ru`: `_One` / `_Few` / `_Many` / `_Other`（`_Other` は `_Many` と同じ文言）
  - `fr` / `pt-BR` では `0`、`ru` では `21`・`31` なども `_One` に選ばれるため、`_One` でも必ず数値プレースホルダー（`{0}` 等）を含め、「1 件だけ」を前提とした固定文言にしない。
  - サフィックスの過不足・プレースホルダー・改行数、`GetPluralString` 呼び出し元のベースキーの存在は `RepositoryConsistencyTests` が CI で検証する。
  - 単数・複数と関係ない通常キー（例: `Feedback_Category_Other`）と紛れないよう、複数形グループは `_One` / `_Few` / `_Many` のいずれかが存在するベースキーとして判定される。

- **対応する概念がない日本語特有の語は用語集で固定する**
  - 例: タグの「読み」は韓国語等に直接の対応概念がない。「읽기（ファイル読み込み等と紛らわしい）」等を避け、採用した訳語（`발음`）を用語集に明記して全箇所で統一する。

### 記号・括弧のルール

| 言語 | ボタン名 | 値・オプション・画面名 | 補足括弧 | コロン | 備考 |
| --- | --- | --- | --- | --- | --- |
| `zh-Hans` | `“…”` | `“…”` | 全角 `（）` | 全角 `：` | 文章中のライセンス名等の括弧も全角で統一する（例: `v3.0（GPL-3.0-only）发布`） |
| `zh-Hant` | `[…]` | `「…」` | 全角 `（）` | 半角 `: ` | ボタンと値・オプション名で括弧を使い分け、混在させない |
| `ko` | `[…]` | `'…'` | 半角 `()` | 半角 `: ` | 助数詞（`개` 等）は原則スペースを置かず数値に直結させる（例: `{0}개`） |
| `de` | `„…“` | `„…“` | 半角 `()` | 半角 `: ` | 名詞は大文字で始める。指示文は Sie 形 |
| `es` | `«…»` | `«…»` | 半角 `()` | 半角 `: ` | usted 形。疑問・感嘆は `¿…?` / `¡…!` |
| `fr` | `« … »`（内側に U+00A0） | `« … »`（同左） | 半角 `()` | ` : `（コロンの前に U+00A0。`;` `?` `!` の前も同様） | vous 形。アポストロフィは `’` |
| `pt-BR` | `“…”` | `“…”` | 半角 `()` | 半角 `: ` | ブラジルの用語（arquivo、tela、salvar）。você 形 |
| `ru` | `«…»` | `«…»` | 半角 `()` | 半角 `: ` | 指示文は вы 形（小文字）。`ё` は `е` で統一。数の表記は上の「数と名詞」のルールに従う |
| `it` | `“…”` | `“…”` | 半角 `()` | 半角 `: ` | ボタン・メニューは短い命令形、手順や確認文は不定詞（`Fare clic su…`） |

※ `{path}` やキー名（`F2` 等）、ショートカット併記（`(F5)` / `(Space)`）、コード寄りの書式表記（`SearchToken_ToolTipFormat` 等）は視認性を優先して半角のままとする。

### 主要用語集

| 概念 | 日本語 (`ja`) | 英語 (`en`) | 簡体字 (`zh-Hans`) | 繁体字 (`zh-Hant`) | 韓国語 (`ko`) | ドイツ語 (`de`) | スペイン語 (`es`) | フランス語 (`fr`) | ポルトガル語 (`pt-BR`) | ロシア語 (`ru`) | イタリア語 (`it`) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| フォルダ | フォルダ | Folder | 文件夹 | 資料夾 | 폴더 | Ordner | Carpeta | Dossier | Pasta | Папка | Cartella |
| タグ | タグ | Tag | 标签 | 標籤 | 태그 | Tag | Etiqueta | Étiquette | Marca | Тег | Tag |
| アルバム | アルバム | Album | 相册 | 相簿 | 앨범 | Album | Álbum | Album | Álbum | Альбом | Album |
| サムネイル | サムネイル | Thumbnail | 缩略图 | 縮圖 | 썸네일 | Miniaturansicht | Miniatura | Miniature | Miniatura | Эскиз | Miniatura |
| アーカイブ | アーカイブ | Archive | 压缩文件 | 封存檔 | 압축 파일 | Archiv | Archivo comprimido | Archive | Arquivo compactado | Архив | Archivio compresso |
| 評価（星 0〜5） | 評価 | Rating | 评分 | 評等 | 등급 | Bewertung | Clasificación | Classement | Classificação | Оценка | Classificazione |
| お気に入り | お気に入り | Favorites | 收藏 | 我的最愛 | 즐겨찾기 | Favoriten | Favoritos | Favoris | Favoritos | Избранное | Preferiti |
| カスタムプロパティ | カスタムプロパティ | Custom properties | 自定义属性 | 自訂屬性 | 사용자 지정 속성 | Benutzerdefinierte Eigenschaften | Propiedades personalizadas | Propriétés personnalisées | Propriedades personalizadas | Пользовательские свойства | Proprietà personalizzate |
| クラウドのみ（中身が PC にないファイル） | クラウドのみ | Cloud only | 仅在云端 | 僅在雲端 | 클라우드에만 있음 | Nur in der Cloud | Solo en la nube | Cloud uniquement | Somente na nuvem | Только в облаке | Solo nel cloud |
| グリッド表示 | グリッド | Grid | 网格 | 網格 | 그리드 | Raster | Cuadrícula | Grille | Grade | Сетка | Griglia |
| トラック（音声・字幕共用） | トラック | Track | 轨道 | 軌道 | 트랙 | Spur | Pista | Piste | Faixa | Дорожка | Traccia |
| 単語（検索キーワード） | 単語 | Word | 关键词 | 字詞 | 단어 | Stichwort | Palabra clave | Mot clé | Palavra-chave | Ключевое слово | Parola chiave |
| 未分類タグのカテゴリ | カテゴリなし | No category | 无类别 | 無類別 | 범주 없음 | Keine Kategorie | Sin categoría | Sans catégorie | Sem categoria | Без категории | Nessuna categoria |
| タグの読み仮名 | 読み | Ruby / Reading | 读音 | 讀音 | 발음（要ネイティブ確認） | Aussprache（要ネイティブ確認） | Pronunciación（要ネイティブ確認） | Prononciation（要ネイティブ確認） | Pronúncia（要ネイティブ確認） | Произношение（要ネイティブ確認） | Pronuncia（要ネイティブ確認） |
| 登録（ライブラリ等へ追加） | 登録 | Register / Add | 添加 | 登錄 | 등록 | Hinzufügen | Registrar | Ajouter | Adicionar | Добавить / Добавление | Aggiungi |
| 更新内容（Release Notes） | 更新内容 | Release Notes | 更新内容 | 版本資訊 | 릴리스 정보 | Versionshinweise | Notas de la versión | Notes de publication | Notas de versão | Заметки о выпуске | Note sulla versione |
| アプリ情報（About） | MediaDeck について | About MediaDeck | 关于 MediaDeck | 關於 MediaDeck | MediaDeck 정보 | Info zu MediaDeck | Acerca de MediaDeck | À propos de MediaDeck | Sobre o MediaDeck | О программе MediaDeck | Informazioni su MediaDeck |

### 翻訳・更新後のレビュー観点

AI で翻訳や差分更新を行った後は、`dotnet test` とは別に次を確認する。

1. **共用キー・UI 部品・品詞の確認**: 変更・追加したキーの呼び出し元を検索し、複数用途での共用や `ComboBox` / `RadioButtons` / ボタン / ツールチップでの見え方、同じ一覧内での品詞一致を確認する。
2. **相互参照・隣接文言の確認**: メッセージ内で参照しているボタン名・カテゴリ名・ウィンドウ名や、絞り込み項目とカード見出し（例: `FileChangeFilter_*` と `FileChangeType_*`）が一致し、上下に並ぶプレースホルダーの例示が衝突していないことを確認する。
3. **同語衝突・用語集・重複表現の確認**: 同一ウィンドウ内で同じ訳語が別の意味になっていないか、上の主要用語集から外れた訳や `Clear` / `Delete` の混同、`version v{0}` のような重複がないかを確認する。
4. **記号・括弧・全角半角・レイアウトの機械チェック**: 各言語でボタン引用括弧・補足括弧・コロン・修飾キー表記の混在がないか、コマンドライン文字列リテラル（`"{path}"` 等）の引用符が変わっていないか、仮名や別文字体系の混入がないか、助数詞サフィックスの前後空白が適切か、XAML でテキストに固定 `Width` が付いていないかを確認する。

## 書式・カルチャ

- **.NET のカルチャは表示言語に合わせる**: 起動時に `AppCultureResolver.Apply` で、`CultureInfo.CurrentUICulture` を実際に読み込まれたリソースの言語にする。`CultureInfo.CurrentCulture`（日付・数値の書式）は、Windows の地域設定の言語が表示言語と同じならその地域設定を尊重し（英語表示で英国の日付書式など）、異なる場合は表示言語の既定の地域の書式にする（繁体字中国語は、.NET に任せると香港になるため台湾を指定している）。言語設定の変更はアプリの再起動後に反映されるため、起動時の 1 回だけでよい。
- **日付の形式と週の始まり**: 利用者は設定の「言語と地域」ページで、日付の形式（`LanguageConfigModel.DateFormat`）と週の始まりの曜日（`FirstDayOfWeek`）を選べる。既定の「自動」は上のカルチャのまま使い、選ばれている場合は `AppCultureResolver.Customize` が `CurrentCulture` の `ShortDatePattern` / `DateSeparator` / `FirstDayOfWeek` だけを置き換える。画面側は設定を直接見ず、次のとおりカルチャに従えばよい。
  - 日付は `d` / `g` / `G` の書式で表示する。年月（`Y`）・月日（`M`）・長い日付（`D`）は設定の対象外で、表示言語の書式のまま。
  - WinUI の日付のコントロール（`CalendarDatePicker` など）は .NET のカルチャを参照しないため、`Views/Helpers/CalendarDatePickerHelper` の値を `DateFormat` と `FirstDayOfWeek` に渡す。
  - 形式を追加する場合は `AppDateFormat` と `AppDateFormatExtensions.ToShortDatePattern` に加える。選択肢の表示名は見本の日付から作られるため、文言の追加は要らない。
  - LAN 内 Web ビューアの日付は、見ている端末の言語に従う（この設定は使わない）。
- **表示用の書式は現在のカルチャを使い、保存・受け渡し用の値は `InvariantCulture` で作る**: 検索条件やデータベースに保存する日付（`yyyy-MM-dd`）・数値（フレームレートなど）は、地域設定に左右されないよう `CultureInfo.InvariantCulture` を明示する（タイの仏暦や、カンマ小数点で保存されるのを防ぐ）。
- **ファイルサイズ**: 表示は `FileSizeText.Format`（`StringUtility.LongToFileSize` も同じ）を使う。単位は UI の言語に合わせ（`fr` は `o` / `Ko` / `Mo` / `Go`、`ru` は `Б` / `КБ` / `МБ` / `ГБ`、それ以外は `B` / `KB` / `MB` / `GB`）、入力ではどの言語の単位も受け付ける。
- **再生時間の入力**: `DurationText.TryParse` はカンマの小数点（`1,5 min`）と、対応言語の単位（`1分30秒`、`1 Std. 30 Min.`、`2 ч 5 мин` など）を受け付ける。単位を追加する場合は `DurationText` の単位表に追加する。
- **週の始まり**: カレンダー表示と、「今週」「先週」のグループは `CurrentCulture.DateTimeFormat.FirstDayOfWeek` に従う（欧州などでは月曜日。設定で選ばれている場合はその曜日）。
- **座標**: 緯度・経度は地図サービスなどへそのまま貼り付けられるよう、表示言語にかかわらず小数点を `.`、区切りを `, ` にする（`GpsLocationExtensions.ToCoordinateText`）。方位の文字（北・南・西・東）はリソース（`SearchToken_GeoBoundsRangeFormat`）で切り替える。
- **解像度**: 表示は乗算記号 `×` で統一する（`1920×1080`）。動画のメタデータとして保存する値は従来どおり `x` のまま。

## WinUI に内蔵された文言

`ToggleSwitch` の「オン」「オフ」など、WinUI のコントロールが既定で表示する文言は、アプリの `.resw` ではなく `Microsoft.ui.xaml.dll` の言語別ファイル（`.mui`）から、プロセスの UI 言語に従って読み込まれる。

- **Packaged 版**: `PrimaryLanguageOverride` が OS 側に保存され、WinUI がプロセスの UI 言語へ反映するため、対応は不要。
- **Unpackaged 版**: `PrimaryLanguageOverride` はリソース（`.resw`）の読み込みにしか効かないため、起動時に `ProcessUILanguageUtility.TrySet` でプロセスの UI 言語にも同じ言語を設定する。
- **言語タグは地域まで含める**: 内蔵の文言は `en-us` や `zh-CN` のような地域付きの名前で用意されており、`en` のような言語だけのタグでは見つからず OS の言語になる。`LanguageConfigPageViewModel.SupportedLanguages` のタグは必ず地域付きにする（`RepositoryConsistencyTests` で検証される）。

## 文字列の組み立て（連結しない）

語順・記号・複数形は言語ごとに異なるため、翻訳済みの断片をコードや XAML の `Run` でつなげて文を作らない。

- **文は 1 つの書式キーにまとめる**: 「`{0}` 件中 `{1}` 件を表示」のような文は、前後の断片（`…Prefix` / `…Suffix`）に分けず、プレースホルダー付きの 1 キー（`FileChangeSync_ShowingFormat` など）にする。件数で語形が変わる場合は複数形キー（`GetPluralString`）にする。XAML では件数の複数形を `PluralCountConverter`（`ConverterParameter` に基本キー）で、引数が 2 つ以上の場合は `Views/Helpers/LocalizedTextHelper` の関数バインドで表示する。
- **括弧・区切りの記号はリソースから取る**: 補足の括弧（`Common_ParenthesizedFormat`: `{0} ({1})` / `{0}（{1}）`）、一覧の区切り（`Common_ListSeparator`: `, ` / `、`）、件数の括弧（`Common_ParenthesizedCountFormat`、名前の直後に添える場合は前の空白を含む `Common_CountSuffixFormat`）は、コードでは `StringProviderFormatExtensions`（`FormatParenthesized` / `JoinList` / `FormatParenthesizedCount` / `FormatCountSuffix`）、XAML では `ParenthesizedCountConverter` / `CountSuffixConverter` を使う。日本語・中国語は全角の括弧と読点、韓国語は半角の括弧。
- **「ほか N 件」も書式に含める**: 先頭の項目と残りの件数は `Common_TextAndMoreCountFormat`（`{0} 他 {1} 件` など）で 1 つの文にする。サブフォルダーを含むなどの補足も、本文を `{0}` に含めた書式キー（`SearchToken_IncludeSubFoldersFormat` など）にする。
- **比較と値の語順**: 評価・解像度のフィルターでは、比較（以上・以下など）を値の前に置くか後に置くかを `FilterCreator_OperatorFirst`（`true` / `false`。画面には表示しない）で切り替える。日本語・韓国語は値が先（`★3 以上`）、それ以外は比較が先（`at least ★3`）。
- **言語に依存しない記号はそのまま使ってよい**: 並べ替えの順序の矢印 ` → ` や、ツールチップの行頭の `•` は全言語共通。

## 検索・入力の正規化

- **文字列の検索は `SearchTextNormalizer` でそろえてから比べる**: 大文字小文字（アクセント付きのラテン文字・キリル文字・ギリシャ文字を含む）と全角半角（NFKC）の違いを無視する。ひらがなとカタカナ（日本語では使い分けているため）、アクセントの有無（`e` と `é`）、濁点の有無（`か` と `が`）は区別する。候補の絞り込み（タグ・フォルダ・アルバム・場所・メタデータなど）では `StringComparison.CurrentCultureIgnoreCase` ではなく `SearchTextNormalizer.Contains` / `StartsWith` を使う。
- **データベースのキーワード検索**: 行ごとにアプリの関数（C#）を呼ぶと件数に比例して重くなるため、SQLite の `LIKE` だけで部分一致を調べる。そのため大文字小文字は ASCII（英字）だけを同一視し、キリル文字・アクセント付き文字の大文字小文字、全角半角、ひらがなカタカナは区別する（同梱の SQLite は ICU なしのため、`lower()` や `NOCASE` も ASCII だけ）。単語中の `%` `_` はエスケープしてそのままの文字として探す。英字以外の大文字小文字も同一視したい場合は、FTS5 の trigram（`MATCH`）が候補になるが、2 文字以下の語を探せないことと DB マイグレーションが必要なことに注意する。
- **IME の全角入力**: 検索欄では、除外の印として全角の `－` とマイナス記号 `−` も受け付け、区切りとして `,` に加えて `、` `､` `，` も受け付ける。

## 固定文字列と例外メッセージ

- **`IStringProvider` がないときの代わりの文言に、特定の言語の文を書かない**: テストなどで文字列プロバイダーがない場合は、空文字かリソースキーをそのまま返す。表示名（「未取得」など）を処理の判定に使わず、フラグで判定して表示名は表示する側で決める。
- **例外のメッセージは開発者向け（ログ用）の英語にする**: 利用者に見せる文言は、例外の種類やエラーの理由からリソースで決める。`ex.Message`（OS や FFmpeg の言語）を画面に埋め込む場合は、`IStringProvider.GetErrorMessage(ex)`（`ExceptionMessageExtensions`）を通し、アクセス拒否・ファイルが見つからない・使用中・空き容量不足・タイムアウトなどの、よくある例外を表示言語の文言にする。
- **メタデータのキー**: データベースと検索条件はアプリが付けた英語のキー（`Format`、`BitRate` など）のままにし、表示するときだけ `MetadataKeyDisplayHelper`（XAML では `MetadataKeyToDisplayNameConverter`）で `Metadata_Key_*` の名前にする。カメラなどが付けたキー（Exif など）はそのまま表示する。
- **音声・字幕トラックの言語**: 英語名や ISO のコードではなく、`CultureInfo.DisplayName`（起動時に表示言語へ合わせた UI カルチャの言語）で表示する。
- **XAML の文言**: 製品名を含むボタン（解像度のプリセットなど）も `x:Uid` でリソースにする。コードで書式を使う場合は `string.Format(GetString(key), …)` ではなく `GetString(key, args)` を使う（訳のプレースホルダーが壊れていても例外にしない）。

## Web ビューア

- **ブラウザーの言語で表示する**: 画面の文言は、ブラウザーの `Accept-Language` に対応言語があればその言語、なければアプリの表示言語で返す（`WebViewerLanguageNegotiator` / `WebViewerLocalizedStrings`）。同じ言語の別の地域（`fr-CA` → `fr-FR` など）や中国語の簡体字・繁体字（`zh-HK` / `zh-Hant` → 繁体字）もそろえる。指定した言語の文言は `IStringProvider.ForLanguage(languageTag)` で取得する。
- **文言は HTML に埋め込む**: `/api/strings` の取得に失敗しても画面に英語やキーが出ないよう、サーバーが `index.html` の `lang` 属性と `<script id="app-strings">` に文言を埋め込む（`app.js` は埋め込みがない場合だけ `/api/strings` を読む）。`index.html` には特定の言語の文を書かない。
- **言語ごとの書体**: `app.css` で `:lang(ja)` / `:lang(zh-Hans)` / `:lang(zh-Hant)` / `:lang(ko)` ごとに書体の候補を指定し、漢字が別の言語の字形で表示されないようにする。
- **対応言語を追加するとき**: `WebViewerLanguageNegotiator.SupportedLanguageTags` にも言語タグを追加する（`RepositoryConsistencyTests` で言語設定の選択肢との一致を確認する）。

## 言語を追加する手順

1. `MediaDeck/Strings/<フォルダ>/Resources.resw` と `MediaDeck.MediaItemTypes.UI/Strings/<フォルダ>/Resources.resw` を日本語版から翻訳して作る。作成時は上の「誤訳を防ぐ翻訳ルール」「記号・括弧のルール」「主要用語集」「翻訳・更新後のレビュー観点」を適用する。
2. `LanguageConfigPageViewModel.SupportedLanguages` に言語タグと表示名（その言語自身の表記）を追加する。
3. `MediaDeck/Package.appxmanifest` と `MediaDeck/Package.Dev.appxmanifest` の `<Resources>` に同じ言語タグを追加する。
4. `RepositoryConsistencyTests` の言語タグとリソースフォルダの対応表、`WebViewerLanguageNegotiator.SupportedLanguageTags`、`tools/build-winget-manifests.py` の `RESOURCE_FOLDERS` に追加する。
5. `docs/changelog/CHANGELOG.<フォルダ>.md` を日本語版から翻訳して作り、すべての CHANGELOG の言語切り替えリンクと `ReleaseNotesLocalizer.SupportedLanguages` に追加する。
6. `docs/readme/README.<フォルダ>.md` を日本語版から翻訳して作り、すべての README の言語切り替えリンク・対応言語の一覧・言語数と、`AGENTS.md` の対応言語の記述を更新する。ドイツ語などのラテン文字の言語は語が長くなりやすいので、ボタンやラベルが切れないかを実機で確認する。

## ドキュメント類

- **README**: アプリ本体と同じ 11 言語で、言語ごとに 1 ファイルを用意する（Issue #266）。
  - **配置**: 英語版はルートの `README.md`（GitHub のトップに表示される）、他の言語は `docs/readme/README.<リソースフォルダ名>.md`（`README.ja.md`、`README.zh-Hans.md` など）に置く。
  - **マスター**: 日本語版（`docs/readme/README.ja.md`）を正とし、英語版を含む他の言語は日本語版から AI で翻訳・差分同期する。内容を変えるときは、同じ変更で 11 言語すべてを更新する。
  - **言語切り替え**: すべての README の冒頭に 11 言語の一覧を同じ順序で置く。言語名はその言語自身の表記にし、表示中の言語は太字（リンクなし）にする。
  - **構成**: 見出し・箇条書き・表・画像・外部リンクの並びを全言語で揃える。画像は Wiki の同じファイル（英語 UI）を共用し、`alt` だけ翻訳する。LICENSE などリポジトリ内のファイルへは相対リンクにする。
  - **開発者向け情報**: 技術スタック・プロジェクト構成・ビルド手順は英語版だけに書き、他の言語からは `README.md#development` へリンクする。
  - **表記**: 上の「誤訳を防ぐ翻訳ルール」「記号・括弧のルール」「主要用語集」を適用し、ウィンドウ名や機能名は各言語の `.resw` の訳に合わせる。`prop.Rate` などの入力例と、`--base <path>` などの起動オプションは翻訳しない。
  - ファイルの過不足、構成の食い違い、切り替えリンクの漏れ、相対リンク切れは `RepositoryConsistencyTests` が CI で検出する。文章の更新漏れは検出できないため、差分を見て確認する。
- **CHANGELOG**: README と同じ 11 言語で、言語ごとに 1 ファイルを用意する（書く内容の基準は `AGENTS.md` のとおり）。
  - **配置**: 英語版はルートの `CHANGELOG.md`、他の言語は `docs/changelog/CHANGELOG.<リソースフォルダ名>.md` に置く。
  - **マスター**: 日本語版を正とし、英語版を含む他の言語は日本語版から AI で翻訳する。上の「誤訳を防ぐ翻訳ルール」「記号・括弧のルール」「主要用語集」を適用し、画面名や機能名は各言語の `.resw` の訳に合わせる。
  - **対象の版**: 11 言語を揃えるのは v1.2.0 以降。それより前の版は日本語（v1.1.1 は英語も）だけに載せ、他の言語からはリンクする。
  - **表示のしくみ**: アプリの更新通知は、表示言語がリリースノートに載っていればその部分を、載っていなければ更新先の版のタグの CHANGELOG（`raw.githubusercontent.com`）を読む。取得できない場合は英語を表示する（`ReleaseNotesLocalizer`）。サイトの更新履歴は、ビルド時に既定ブランチの CHANGELOG を読む。
  - ファイルの過不足、版・見出し・箇条書きの数の食い違い、切り替えリンクの漏れは `RepositoryConsistencyTests` が CI で検出する。
- **GitHub Releases**: 本文は先頭にダウンロードのリンクを置き、更新内容は英語だけにして、他の言語は CHANGELOG へのリンクを載せる。更新パッケージのリリースノートは、v2.0.0 以前のアプリが日本語をここから読むため、英語と日本語を併記する。どちらも `release.yml` が `tools/build-release-notes.py` で作る。
- **Microsoft Store**: アプリ本体の多言語化とストア掲載言語（Store Listing）は分けて扱い、まずは英語・日本語のみ維持する。必要に応じて Partner Center の CSV 一括インポートや `msstore` CLI で拡張し、スクリーンショットは英語 UI を流用する。
