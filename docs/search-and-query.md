# 検索・フィルター・ソート・グループ化の設計

本ドキュメントは、MediaDeck の検索条件モデル、プロパティ（`prop.`）・メタデータ（`meta.`）検索、クエリ実行パイプライン、SQLite 固有の制約とパフォーマンス方針、スマートアルバムとタブ状態同期、およびプリセット設定モデルをまとめたものです。

> 記載内容は `develop` ブランチ（コミット `508f803f` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. 検索条件モデル（OR 行・AND 条件・除外）

### 1.1 基底インターフェース

| インターフェース | パス | 役割 |
| --- | --- | --- |
| `ISearchCondition` | `MediaDeck.Composition/Interfaces/Files/ISearchCondition.cs` | `[GenerateJsonConfigDto]` 付き基底。`DisplayText`（内部表記。表示には `SearchConditionDisplayHelper.Format` を使用）、`WherePredicate`、`IsMatchForSuggest` |
| `IExcludableSearchCondition` | `MediaDeck.Composition/Interfaces/Files/IExcludableSearchCondition.cs` | `IsExcluded` / `WithExcluded(bool)`。**`WherePredicate` は常に一致側を返し、`Expression.Not` は `SearchConditionRows.BuildPredicate` が一元的に適用する** |
| `IRepositorySearchCondition` | `MediaDeck.Composition/Interfaces/Notifications/IRepositorySearchCondition.cs` | `FolderSearchCondition` と `AlbumSearchCondition` のマーカー（行内での排他置換や一括クリア時の保持判定に使用） |
| `IFolderSearchCondition` | `MediaDeck.Composition/Interfaces/Notifications/IFolderSearchCondition.cs` | `FolderPath` と `IncludeSubDirectories` を公開 |

### 1.2 フラットリストと `OrSeparatorSearchCondition`

モデル層には行クラスを持たせず、**フラットな `ObservableList<ISearchCondition>` を `OrSeparatorSearchCondition` で区切る表現**を採用しています。

- **`SearchConditionRows`**（`MediaDeck.Core/Models/Files/SearchConditions/SearchConditionRows.cs`）:
  - `Split`: `OrSeparatorSearchCondition` を境に行へ分割します。
  - `BuildPredicate`: 各行内の非 null 式を `ParameterReplacer` で共通パラメータ `"m"` に揃え、`IExcludableSearchCondition { IsExcluded: true }` を `Expression.Not` で反転し、行内を `AndAlso`（AND）、行同士を `OrElse`（OR）で結合します（フォルダ/アルバム条件もその行の中だけで AND 結合）。
  - `Normalize`: 先頭・末尾・連続した `OrSeparatorSearchCondition` を除去します。
  - `CreateSaveableSnapshot`: 未確定スタブ（`IsConfigured == false`）を除いて正規化します（スマートアルバム保存用）。
- 入力時（`SearchConditionManagerViewModel`）: 先頭が `-` / `－`（`\uFF0D`）/ `−`（`\u2212`）かつ 2 文字以上の単語は除外条件になります。区切り文字は `,` のほか IME の `、` `､` `，` も受け付けます。

### 1.3 全 11 種の `ISearchCondition` 実装

配置: `MediaDeck.Core/Models/Files/SearchConditions/`

| クラス | DTO 型名 | 除外 | 主な挙動 |
| --- | --- | --- | --- |
| `WordSearchCondition` | `"word"` | 可 | `EF.Functions.Like(FilePath, pattern, "\\") \|\| EF.Functions.Like(Position!.DisplayName!, pattern, "\\")` |
| `TagSearchCondition` | `"tag"` | 可 | 評価時に `ITagsManager.GetSelfAndDescendantTagIds(TagId)`（BFS＋循環ガード）で自身＋全子孫タグ ID を展開。サジェストは `TagName`/`Ruby`/`Romaji` と全別名を `SearchTextNormalizer` で照合。タグを削除すると `RemoveDeletedTag` で現在の条件・履歴・開いていないタブから取り除く（スマートアルバムは、絞り込みが緩んで中身が変わらないよう残す）。別のタグに統合したときは `ReplaceMergedTag` で、スマートアルバムを含むすべてを統合先のタグに付け替え、重なった条件は 1 つにまとめる |
| `FolderSearchCondition` | `"folder"` | 不可 | ドライブルート正規化（`"D:"` → `"D:\"`）。サブフォルダ含む場合は完全一致＋プレフィックス一致 |
| `AlbumSearchCondition` | `"album"` | 不可 | サブアルバム含む場合は `Path == p \|\| Path.StartsWith($"{p}/")`。リネーム追従ヘルパーあり |
| `AddressSearchCondition` | `"address"` | 可 | 親階層を遡って `Position.Addresses` の AND 条件を生成（`IsYet`/`IsFailure` ノードにも対応） |
| `GeoBoundsSearchCondition` | `"geobounds"` | 可 | 緯度範囲と経度範囲（`-180..180` 正規化・日付変更線またぎ対応）。地図の「この範囲を一覧表示」から全 OR 行に追加される |
| `CalendarPeriodSearchCondition` | `"calendarperiod"` | 可 | 日付の基準（`CalendarDateBasis`: `TakenTime`, `CreationTime`, `ModifiedTime`, `RegisteredTime`, `LastAccessTime`, `ViewedTime`）と年・月・日で、始まりを含み終わりを含まない範囲を絞り込む。`ViewedTime` は `MediaItemViewHistories` を見て、その期間に 1 回でも開いたファイルを探す。年がない場合は撮影日時のないファイル（`ViewedTime` では開いた記録のないファイル）を探す。カレンダーの「一覧表示」から全 OR 行に追加され、カレンダーに戻ると外れる |
| `PropertySearchCondition` | `"property"` | 可 | `IsConfigured` 時のみ `MediaItemPropertyCatalog.Find(PropertyName)?.Build(...)` へ委譲 |
| `MetadataSearchCondition` | `"metadata"` | 可 | `meta.` 条件（2.3 節参照） |
| `CustomPropertySearchCondition` | `"customProperty"` | 可 | 利用者が作ったプロパティの値で絞り込む（2.4 節参照）。プロパティや選択肢を削除すると `RemoveUnavailable` で現在の条件・履歴・開いていないタブから取り除く。スマートアルバムには残し、何も一致しない条件にする |
| `OrSeparatorSearchCondition` | `"or"` | 不可 | 行区切りマーカー（`WherePredicate => null`） |

### 1.4 通知ディスパッチャと履歴

- **`SearchConditionNotificationDispatcher`**（Scoped）: 条件変更・並べ替え・グループ化・フィルター・手動リロードを `SearchRequested` へ統合し、`ThrottleLast(200ms)` でデバウンスします。
- **`SearchConditionManager`**（Scoped）: `SearchConditions`（`TabStateModel.SearchState.SearchCondition` と同期）と候補一覧を管理。利用者操作は `Committed`、リネーム追従・履歴復元は `Rewritten` を発行します。
- **`SearchConditionSuggestionRanker`**: 検索欄の候補を、完全一致 → 前方一致 → 途中で一致 → その他（親フォルダのパスや内部名だけの一致）の順に、種類をまたいで並べます。同じ強さの中はタグ → カスタムプロパティ → プロパティ → メタデータ → アルバム → フォルダの順、さらに件数の多い順です。出す数はタグ 8 件、アルバム・フォルダ・プロパティは 5 件ずつまで（`prop.` から入力したときはプロパティをすべて出す）。スマートアルバムは、アルバムの条件ではファイルが見つからないため候補にしません。
- **`RecentSearchConditionHistory`**（Singleton）: 検索欄で使った条件（入力したワードと、候補から選んだ条件）を新しい順に 20 件まで `AppStateModel.RecentSearchConditions` に保存し、すべてのタブで共有します。検索欄に何も入力していないときに、入力先の行にまだない条件を 8 件まで候補に出します。左ペインや詳細ペインから適用した条件は記録しません。
- **`SearchNavigationHistory`**（Scoped）: タブごとのメモリ内履歴（`MaxEntries = 50`、永続化なし）。ソート・グループ・フィルターは対象外。未確定スタブ含有時や直前と同一条件時は積まず、アルバムパスの変更と、タグ・カスタムプロパティの削除、タグの統合には追従します。

### 1.5 値を選んで検索する操作

左ペイン・詳細ペイン・統計のどこでも、値を選んだときの動きは同じです。今の条件を消すか足すかは `SearchConditionRows.ApplyValue` が決め、各画面はクリックの種類に合わせて追加先（`SearchConditionRowTarget?`）を渡します。

| 操作 | 追加先 | 動き |
| --- | --- | --- |
| クリック、`Enter`、右クリックの「この値で検索」 | `null` | OR の行も含めて今の条件をすべて外し、選んだ値だけで検索する |
| `Ctrl` を押しながらの同じ操作、右クリックの「検索条件に追加」 | 行を指定 | 今の条件を残して足す。OR の行が複数あるときは、足す行（または新しい行・すべての行）をメニューで選ぶ |

- **足したときに重なる条件**: フォルダとアルバムは行の中でどちらか 1 つ、場所も行の中で 1 つだけとし、選び直すと入れ替えます。ほかの値は、同じ条件（`GetIdentity`）が足す行にあれば足しません。
- **ダブルクリックで検索する場所**: 詳細ペインのタグとカスタムプロパティの値（チップ）。クリックは選択や編集の操作と重なるためです。足すときは `Ctrl` を押しながらダブルクリックします。
- **スマートアルバム**: 保存した条件を開くものなので、`Ctrl` を押しても今の条件には足さず、いつも保存した条件に切り替えます。右クリックにも「検索条件に追加」は出しません。
- **この決まりの対象外**: 地図の「この範囲を一覧表示」、カレンダーの「一覧表示」、フォルダグループを開く操作は、見ている結果をさらに絞り込む操作なので、今の条件を残します。
- **画面側の共通処理（`ValueSearchHelper`）**: `Ctrl` の判定と行を選ぶメニュー（`Apply`）、右クリックの 2 項目（`SetMenuItems`）、ツールチップの説明（`FormatToolTip`）をまとめています。`Enter` と `Ctrl+Enter` は `KeyboardInputHelper.HandleValueSearchKey` で判定します。新しい場所から値で検索できるようにするときも、これらを使います。

---

## 2. `prop.`・`meta.` 検索と入力パーサー

### 2.1 `MediaItemPropertyCatalog`（全 29 プロパティ）

`MediaDeck.Core/Models/Files/SearchConditions/MediaItemPropertyCatalog.cs` に登録されています。

| 分類 | 演算子 | プロパティ | 備考 |
| --- | --- | --- | --- |
| 数値・比較 | `>`, `>=`, `=`, `<=`, `<` | `Rate`, `Width`, `Height`, `UsageCount`, `TagCount`, `AlbumCount`, `AspectRatio`, `FileSize`, `Duration`, `CreationTime`, `ModifiedTime`, `LastAccessTime`, `LastViewedTime`, `RegisteredTime`, `TakenTime` | `Rate` は `RateExpressions` で未評価（`-1`/`0`）を変換（例: `= 0` → `Rate < 1`）。`Duration` は `VideoDurationExpressions`（非動画/未取得は不一致）。`TakenTime` と `LastViewedTime` は `null` 不一致。**画面に出る値で比べる**（下記） |
| 列挙値 | `=` | `MediaType`, `HealthStatus` | `Enum.TryParse(..., ignoreCase: true)` |
| 真偽値 | `=` | `IsExists`, `IsInvalid`, `IsAutoGeneratedThumbnail`, `IsUnderFolderGroup`, `IsFavorite`, `IsCloudOnly` | `bool.TryParse`。条件の入力画面では、列挙値と同じく「はい」「いいえ」を選択肢から選ぶ（`MediaItemPropertyInputKind.Boolean`） |
| 文字列 | `=`, `Contains` | `Description`, `DirectoryPath`, `FilePath`, `CameraMake`, `CameraModel`, `LensModel` | `Contains` は `EF.Functions.Like(..., "\\")`。`CameraMake`/`CameraModel`/`LensModel` は `COALESCE` 後に `EF.Functions.Collate(..., "NOCASE")` を明示（SQLite では `COALESCE` で列照合順序が失われるため） |

**画面に出る値での比較**: 画面で選んだ・入力した値と、表示されている値が同じファイルが一致するよう、次の値は幅のあるものとして比べます。

| 値 | 扱い |
| --- | --- |
| 時刻のない日付（条件の入力画面が作る `yyyy-MM-dd`） | その日の始まりから終わりまで（`SearchDateRange`、`SearchTypeConverters.BuildRangeComparisonBody`）。`= 2024-05-01` はその日のすべて、`> 2024-05-01` は翌日から。`meta.` の日付も同じ。トークン表示は時刻なしなら日付のみ（`d`）、時刻ありなら日時（`G`） |
| 秒までの再生時間 | 表示は 1 秒未満を切り捨てるため、`1:30` は 90 秒以上 91 秒未満。フィルターの上限も同じ |
| 単位付きのファイルサイズの `=` | 表示は小数 2 桁のため、単位の ±0.005（`FileSizeText.TryParseDisplayedRange`）。大小の比較は入力した値ちょうど |
| 縦横比の `=` | ±0.005（16:9 は `1.78` で一致） |

### 2.1.1 詳細ペインからの値検索（`DetailSearchConditionFactory`）

詳細ペインの各項目の名前や値のすぐ右に出る検索ボタン（`InlineIconButtonStyle`）から、一致検索できます。今の条件を消すか足すかは 1.5 節の決まりに従い、`Ctrl+クリック`で足します。検索できない値には、ボタンを出しません。

- **見出し**: ファイルパス（`FolderSearchCondition`・サブフォルダを含まない）、評価（未評価は `0`）。
- **組み込みプロパティ（`FilePropertyListBuilder`）**: 撮影・作成・更新・最終アクセス・最終閲覧・登録の各日時（設定の粒度に従う）、カメラ（機種優先、無ければメーカー）、レンズ、解像度（幅・高さ）、ファイルサイズ（表示と同じ丸め幅）、再生時間（秒切り捨ての 1 秒幅）、ページ数/ファイル数（`MediaType` と `meta.PageCount`）、使用回数。複数選択時は、全件同一の日時・カメラ・レンズ・解像度の本体と、混在時の内訳行（値行のみ。「ほか N 種類」「記録なし」は対象外）から検索できます。
- **カスタムプロパティ**: 単一共通値・複数値チップに加え、単一混在値の内訳行（値行のみ）から検索できます。
- **メタデータ**: 単一選択時のテキスト型・解釈できる数値型・解釈できる日時型（値自体に時刻が無い日付のみの項目は `Hour` 以下でも `Day` に丸める）。
- **説明**: 単一選択かつ空白以外の説明文があるとき、未保存の入力を確定してから完全一致検索します。

検索ボタンの右には、値をコピーするボタンを並べます（組み込みプロパティの値と混在時の内訳行、メタデータの値）。検索できない値でも、値があればコピーできます。メタデータの長い値は、一覧では 100 文字・5 行までに省略し（`MetadataDetailItem` / `TextPreview`）、「全文を表示」で `MetadataValueDialog` を開きます。ダイアログも、画面が固まらないように 100,000 文字までしか表示しません。折り返しをオフにしたときは、`TextBox` が長すぎる行を表示できないため、2,000 文字ごとに改行して表示します。コピーと検索には、どちらも省略前の全文を使います。

### 2.2 入力パーサー（`MediaDeck.Common/Utilities/`）

- **`DecimalSeparatorNormalizer`**: `.` と `,` の両方・複数桁区切り・単一区切りの末尾桁数規則からインバリアント小数へ正規化します。
- **`DurationText`**: コロン表記（`m:ss`, `h:mm:ss`）、秒数値、および多言語単位表記（日・中・韓・英・独・西・葡・伊・仏・露、`Std.` 等の省略ドット許容）を解析します。
- **`FileSizeText`**: 1024 進法（`KB`/`KiB`、仏 `o/Ko/Mo/Go/To`、露 `Б/КБ/МБ/ГБ/ТБ` 等）を解析・表示します。
- **`SearchTextNormalizer`**: **メモリ上の候補/サジェスト絞り込み専用**（NFKC 正規化＋小文字化）。ひらがな/カタカナとアクセント有無は区別します。DB クエリでは使用しません。

### 2.3 `meta.` メタデータ検索と `MetadataKeyProvider`

- `MediaItem.Metadata` は `MediaDeckDbContext.OnModelCreating` で `ComplexProperty(...).ToJson()` の JSON 列（`{"Entries":[{"Key":"...","Value":"..."}]}`）としてマップされています。
- **`IMetadataKeyProvider` / `MetadataKeyProvider`**（Singleton）: SQLite JSON1 の `json_each` / `json_extract` 生 SQL でキー件数集計およびキー別値上位 200 件（`LIMIT 200`）を取得してキャッシュします（同期 SQLite のため `Task.Run` 実行）。`FileRegistered` / `FilesChanged` で `Invalidate()` します。空キーおよび `"Unknown tag (0x"` を含むキーは除外します。
- **`MetadataKeyCatalog`**: 既知キーを `Integer`, `FNumber`, `Decimal`, `ExposureTime`, `DateTime`（その他は `Text`）に分類します。
- **`MetadataSearchCondition.WherePredicate` の 4 パターン**:
  1. キー空欄（全キー）: `Equal`/`Contains` のみ。`Entries.Any(e => EF.Functions.Like(e.Value, ...))`。
  2. キー指定＋`Contains` または `Text` 型: `Like(e.Key, ...) && Like(e.Value, ...)`。
  3. キー指定＋数値型: `MetadataValueParser.TryParseNumber` と SQLite カスタム関数 `PARSE_METADATA_NUMBER` で比較（`Equal` は `±1e-9` 許容）。
  4. キー指定＋日時型: `MetadataValueParser.TryParseDate` と `PARSE_METADATA_DATE_TICKS` で比較（時刻なし日付入力は 1 日幅 `[dayStart, nextDayStart)`）。

### 2.4 カスタムプロパティ（利用者が作るプロパティ）

作者や価格のように、利用者が名前と値の種類を決めて、ファイルごとに値を入れるプロパティです。名前は `prop.` のプロパティと重なってもかまいません（ID で区別し、検索の候補では「カスタム」と表示します）。

| テーブル | 主な列 | 内容 |
| --- | --- | --- |
| `CustomProperties` | `CustomPropertyId`, `PropertyName`（重複不可）, `ValueType`, `IsArray`, `MinValue`, `MaxValue`, `SortOrder`, `InputMediaTypes`, `UnavailableMediaTypes` | プロパティの設定。`ValueType` は `Text` / `Number` / `Date` / `Boolean` / `Choice`。範囲は数値だけで使う。`InputMediaTypes` は、値がなくても入力欄を表示するメディアの種類（`CustomPropertyMediaTypes` のビットの和。`0` は選択なし）。`UnavailableMediaTypes` は、値を入れられないようにしたメディアの種類（同じくビットの和。`0` はすべての種類で使える） |
| `CustomPropertyChoices` | `CustomPropertyChoiceId`, `CustomPropertyId`, `ChoiceName`, `SortOrder` | 選択肢。ファイルの値は ID で持つため、名前を変えても付け直さなくてよい |
| `MediaItemCustomProperties` | 主キー（`MediaItemId`, `CustomPropertyId`, `Seq`）, `Value`, `NumberValue`, `CustomPropertyChoiceId` | ファイルごとの値。複数の値を入れるプロパティは `Seq`（入れた順）で行を分ける |

- **値を入れる列**: 文字と日付（`yyyy-MM-dd`）は `Value`、数値と、はい・いいえ（`1` / `0`）は `NumberValue`、選択肢は `CustomPropertyChoiceId` に入れます。数値を文字の列に入れないのは、`10` が `9` より前に並んだり、比較のたびに変換が必要になったりするためです。
- **`CustomPropertiesManager`**（Singleton）: 設定をメモリに持ち、追加・変更・削除をデータベースへ保存してから `Definitions` に流します。検索の候補・並べ替え・表示する項目の画面は、この通知で更新します。値の種類は値の入ったファイルがある間、`IsArray` のオフは 2 つ以上の値が入ったファイルがある間、変えられません。プロパティを削除すると、値のほかに、並べ替えの条件と表示する項目の設定からも取り除きます。
- **`CustomPropertyValueEditor`**（Singleton）: 値の読み書きをまとめ、変わったファイルの新しい値を `FileNotifications.CustomPropertiesUpdated` で知らせます。範囲の確認は入力欄で行い、範囲を狭める前に入れた値は残します。
- **詳細ペインでの表示と編集**: 通常時は値の入っているプロパティだけを読み取り専用（項目名を上、値を下）で表示します。ヘッダー右端の編集ボタンを押すと Flyout が開き、値の入っているプロパティと、`InputMediaTypes` で選んだ種類のファイルだけを選んでいる間の未入力プロパティ（`CustomPropertyDefinition.AlwaysShowsInput`）の入力欄を並べます。ほかのプロパティは Flyout 内のインラインボタンから足して入力できます。保存できない入力エラーが残っている間は Flyout を閉じず（外クリックも一覧へ貫通させない）、エラーがない状態で閉じると、別の操作先へ移っていない限り一覧の選択中ファイルへフォーカスを戻します。
- **使えるメディアの種類（`UnavailableMediaTypes`）**: 管理画面では使える種類を選びますが、保存するのは外した種類です。あとで増えた種類も、選び直さずに使えます。選択中のファイルに外した種類が 1 つでも含まれる間は（`CustomPropertyDefinition.IsAvailableFor`）、追加の候補に出さず、`InputMediaTypes` の設定も効きません。すでに入っている値は消さず、表示し、外すことだけができます。
- **検索（`CustomPropertySearch`）**: 相関サブクエリの `EXISTS` に変換します。複数の値のうち 1 つでも一致すれば一致です。比較方法は、文字が「含む」「等しい」、数値と日付が大小の比較、はい・いいえと選択肢が「等しい」で、どの種類でも「値がある」「値がない」を選べます。「値がない」は、入れ忘れたファイルを探せるよう、使えない種類のファイルを除きます。「値がない」を除外する条件は「値がある」と同じ意味になります。索引は（`CustomPropertyId`, `MediaItemId`）と（`CustomPropertyChoiceId`, `MediaItemId`）です。
- **並べ替え（`CustomPropertySortItem`）**: 複数の値は最初の値、選択肢は設定した並び順で並べます。値のないファイルは、昇順でも降順でも最後になります。
- **一覧での読み込み**: カード・ツールチップ・ステータスバーに出す設定（`DisplayItemCatalog.UsesCustomProperties`）のときだけ、タグと同じく 500 件ごとに 1 回の別クエリで読みます。出す設定に変えたときは、`MediaContentLibrary` が読み込み済みのファイルの分を読み足します。閲覧履歴やカレンダーで選んだ、一覧にないファイルの値の変更は `LibraryFileSelector` が反映します。詳細ペインは選択のたびに `CustomPropertiesDetailModel` が読みます。
- **まだ対応していない場所**: グループ化、統計、LAN 内 Web ビューア。

---

## 3. クエリ実行パイプラインと段階的読み込み

```mermaid
flowchart LR
    Disp["SearchConditionNotificationDispatcher<br/>SearchRequested (200ms)"] --> Lib["MediaContentLibrary<br/>AwaitOperation.Switch"]
    Lib --> Filter["FilesLoader.BuildFilteredQuery<br/>検索条件 → Filter → FolderGroup → maxId"]
    Filter --> Order["FilesLoader.BuildQuery<br/>Group → Sort → ThenBy(MediaItemId)"]
    Order --> Stream["MediaItemListQuery.StreamListItemsAsync<br/>軽量 Select + 500 件チャンクでタグ取得"]
    Stream --> Flush["段階フラッシュ<br/>Initial=500 / Inc=1000 / Max=3000"]
```

- **キャンセルと排他**: `MediaContentLibrary` は `SearchRequested` を `AwaitOperation.Switch` で購読し、新しい検索が始まると前の `CancellationToken` をキャンセルします（内部は `AsyncLock` で直列化）。
- **絞り込み順（`FilesLoader.BuildFilteredQuery`）**:
  1. `db.MediaItems.AsNoTracking().Where(searchConditions)`
  2. `FilterSelector.SetFilterConditions(query)`（選択プリセット間およびプリセット内すべて AND）
  3. `FolderGroupContentsSelector`（非表示かつアルバム条件なし・対象フォルダが `FolderGroup` 外なら `!x.IsUnderFolderGroup`）
  4. スナップショット上限 `x.MediaItemId <= _snapshotMaxMediaItemId`（検索のあとに登録されたファイルを、追加読み込みに含めない）
- **並び替え順（`FilesLoader.BuildQuery`）**:
  1. グルーピング有効時: `GroupSelector.ApplyGroupOrder` が第 1 ソート、`SortSelector.AppendSortConditions` が `ThenBy`
  2. グルーピング無効時: `SortSelector.SetSortConditions`（全体方向と項目方向の XOR で昇降決定）。条件を選んでいないときは、登録した順（`MediaItemId`）に全体方向で並べ、画面には「登録日時」と表示します。選択中の条件を削除したときも、この状態に戻します。ファイル名は、フォルダを除いた名前の文字の順に並べます（数字の大小では並べません。行ごとの C# の処理が要り、遅くなるため）。撮影日時・再生時間・最終閲覧日時・位置情報・拡張子の値のないファイルは、昇順でも降順でも最後になります（`SortItem` の `hasNoValue`）。`RandomSortItem` はシード値に基づく SQL 変換可能な二乗剰余ハッシュ式で、追加読み込みの間も順序が変わりません。
  3. 末尾タイブレーカー: 同値行の順序不定による重複・取りこぼしを防ぐため、必ず `.ThenBy(x => x.MediaItemId)` を付与します。
- **軽量投影と遅延読み込み（`MediaItemListQuery`）**: 一覧では重い `Metadata` JSON・`AdditionalInfo`・ハッシュ列を読まず、`Pdf`/`Archive` の `PageCount` のみ相関サブクエリで取得します。タグは `TagBatchSize = 500` 件単位の別クエリ（`ReadTagsAsync`）で紐付けます。全メタデータは詳細表示時に `MediaItemMetadataReader.ReadAsync` で 1 件ずつ読み込みます。
- **段階的読み込み・詳細ペイン検索設定（`SearchConfigModel`）**:
  - `InitialLoadCount`（既定 `500`）: 初回の UI フラッシュ件数
  - `IncrementalLoadCount`（既定 `1000`）: 2 回目以降のフラッシュ単位
  - `MaxLoadCount`（既定 `3000`）: 1 回のロード操作の最大取得件数
  - `DetailDateSearchPrecision`（既定 `Day`）: 詳細ペインの日時項目から検索するときの粒度（`Year` / `Month` / `Day` / `Hour` / `Minute` / `Second`）
  - 追加読み込みは、件数（`OFFSET`）ではなく読み込み済みの ID（`_loadedIds`）で続きを決めます。並び順の ID だけを先頭から読み、読み込み済みでないものを `MaxLoadCount` 件集めてから、行を ID で読みます（`FilesLoader.GetFilesStreamAsync` の `loadedIds`）。件数で読み飛ばすと、表示中のファイルの評価やタグを変えて検索結果から外れた分だけ、続きのファイルが抜けるためです。
  - 総件数は、初回で `MaxLoadCount` に達したときだけ問い合わせます。
- **カレンダーの集計（`MediaCalendarQuery`）**: `BuildFilteredQuery` の結果の全体を、件数と代表のファイルの ID だけ日ごとに 1 回でまとめます（段階的読み込みの件数には左右されません）。日時は文字列で保存されているため、日付の関数を使わず先頭の 10 文字でまとめます。月や年を切り替えても数え直さず、代表のサムネイルだけを月ごとに読み込みます。
- **リポジトリ層（`MediaDeck.Core/Models/Repositories/`）**:
  - `FolderRepository`: `DirectoryPath` ごとの集計からツリーを構築し `MergeFrom` で展開状態を維持。
  - `AlbumRepository`: 通常アルバムとスマートアルバムを管理。アイテム追加は `IdChunkSize = 500` 分割。リネーム時は配下パス・スマートアルバム JSON・通知・未ロードタブの状態も書き換えます。
  - `TagRepository`: `ITagsManager` をラップし、タグでの検索とドロップ時のタグ付けを担当。
  - `ViewHistoryRepository`: 最近開いたファイルを `RecentlyViewedFileQuery` で `MediaItemViewHistoryId` の降順に 500 件ずつ（`ViewHistoryRepositoryViewModel.PageSize`）読み込みます。検索条件にはせず、左ペインの「履歴」に直接並べ、下までスクロールすると続きを読み込みます。同じファイルは最後の記録の 1 件だけにし、見出しの「表示オプション」の「重複を含める」（`TabStateModel.ShowViewHistoryDuplicates`、既定はオフ）をオンにすると、開いた回数だけ並べます。続きは件数ではなく末尾の ID を目印に読むため、途中で記録が増えても重複や抜けは起きません。「履歴」を表示している間だけ、`FileNotifications` の通知（`ViewHistoryRecorded` など）と検索の終わりに、読み込み済みの分を読み直します。
- ※ `MediaDeck.WebViewer/Media/WebViewerMediaRepository.cs` も `SearchConditionRows.BuildPredicate`・`ISearchConditionSerializer`・`SortItemFactory`・`maxMediaItemId` スナップショットを共有しています（`MaxTake = 200`）。

---

## 4. SQLite の制約とパフォーマンス方針

- **既定照合順序 `NOCASE`**: `MediaDeckDbContext.ConfigureConventions` で全文字列列に `.UseCollation("NOCASE")` を設定しています。ただし SQLite 標準の `NOCASE` は ASCII 英字のみ同一視し、非 ASCII・全角半角・かなは区別します。メモリ上で DB 順序に揃える場面では `SqliteNoCaseComparer` を使用します。
- **`string.Contains` を避けて `EF.Functions.Like` を使う**: EF Core SQLite は `string.Contains` を `instr()` に変換しますが、`instr()` は `NOCASE` 列でも大文字小文字を区別するため、部分一致では `SqliteLikePattern.Contains`（エスケープ文字 `\`）＋ `EF.Functions.Like` を使用します。
- **IN 句のチャンク分割**: SQLite パラメータ上限対策として `DatabaseQueryLimits.IdChunkSize = 500` で分割します。
- **行ごとの C# UDF 原則禁止と 3 つの例外**: 行ごとにアプリ関数を呼ぶとインデックスが効かず低速化するため、通常の検索・フィルター・ソート・グルーピング（日付/サイズ/解像度/長さの `CASE WHEN`）は純 SQL で組みます。例外として `MediaDeckDbContext.SqliteCustomFunctionsInterceptor` が接続ごとに 1 回登録する 3 個の決定論的スカラー関数のみが存在します。
  1. `GET_FILE_EXTENSION`（`GroupKey.Extension` と `SortItemKey.Extension` 用）
  2. `PARSE_METADATA_NUMBER`（`meta.<key>` 数値比較時のみ）
  3. `PARSE_METADATA_DATE_TICKS`（`meta.<key>` 日時比較時のみ）

---

## 5. スマートアルバムとタブ状態同期

- **`SearchConditionSerializer`**（`MediaDeck.Store/State/SearchConditionSerializer.cs`）: タブ状態と同じ `GenJsonConfig` 多態 DTO 形式で `Albums.SmartSearchConditionJson` へ保存・復元します。復元時は DI スコープを作って `TagSearchCondition(ITagsManager)` 等を解決し、破損 JSON は警告ログを出して空配列を返します。
- **`TabStateModel` / `SearchStateModel` の 2 箇所同期ルール**:
  1. `TabStateModel.ApplyDefaultState`: 新規タブ作成時に `AppState.DefaultTabState` からコピーします（`SearchStateModel.CopyFrom` は検索トークン一覧 `SearchCondition` 自体は意図的にコピーしません）。
  2. `TabViewModel.SubscribeDefaultTabStateSync`: `EnsureLoaded()` で各 `ReactiveProperty` を `.Skip(1)` 付きで購読し、ロード後の変更のみ既定値へ反映します。
  - リフレクションベースのテスト（`TabStateModelTests`, `TabLazyLoadTests`）が同期漏れを自動検出します。

---

## 6. フィルター・ソート・グルーピング設定モデル

アプリ全体のプリセット・表示順定義は `SearchDefinitionsConfigModel`（`MediaDeck.Composition/Stores/Config/Model/SearchDefinitionsConfigModel.cs`）に統合され、読み込み件数設定は `SearchConfigModel` に置かれます。

- **フィルター（`FilteringConditions`: `ObservableList<FilterObject>`）**: 初期値は空。全 21 種の `IFilterItemObject`（`exists`, `healthStatus`, `cloudOnly`, `filePath`, `extension`, `location`, `mediaType`, `rate`, `favorite`, `resolution`, `orientation`, `duration`, `fileSize`, `dateTime`, `usageCount`, `camera`, `description`, `customProperty`, `tagFilter`, `tagPresence`, `folderGroupFilter`）。`TagFilterItemObject` はタグを ID（`TagId`）で持ち、実行時に子孫タグを再展開します。名前（`TagName`）は表示用で、起動時とタグの作成・変更時に `TagsManager` が今のタグの名前に合わせます。タグを統合したときは、統合先のタグの ID と名前に変えます。
  - **管理画面のカテゴリ**: 保存する種類とカテゴリは 1 対 1 ではありません。`tagPresence`（タグの有無）は「タグ」、`orientation`（向き）は「解像度」、`healthStatus`（読み込み状態）は「ファイルの有無」のカテゴリの中で切り替えて登録します。
  - **日時（`dateTime`）**: 比べる日時（`Target`）と絞り込み方（`Mode`）を持ちます。期間の指定（`Range`）は日付（`From` / `To`、両端を含む）、今日からさかのぼる指定（`Within` / `Before`）は長さ（`Amount` と `Unit`）のまま保存し、クエリのたびに今日の日付から範囲を求めます（`DateTimeFilterExpressions`）。「過去 30 日以内」は 30 日前の日の始まりから今日の終わりまで、「30 日前より古い」はその前日までです。
  - **カスタムプロパティ（`customProperty`）**: ID・比較方法・値を持ち、条件式は検索と同じ `CustomPropertySearch` で作ります。プロパティや選択肢を削除してもフィルターは消さず、その条件には何も一致しなくなります。条件を外して一致するファイルを増やすと、気付かないうちに違う結果を見せることになるためです。
  - **撮影した機材（`camera`）**: メーカーと機種を続けて入力しても見つかるよう、2 つをつないだ文字列から探します。含まない条件では、機材が記録されていないファイルも残します。
  - **名前だけの設定からの移行（移行期間中）**: v2.0.0 以前はタグを名前だけで保存していたため、`TagId` の無いフィルターには、`TagsManager` が名前からタグを探して ID を付けます。同じ名前のタグが無いものは `TagId` が無いまま残り、`FilterItemFactory` が名前で絞り込みます。名前で読む処理は、移行期間のあとに削除します（[#608](https://github.com/xm-i/MediaDeck/issues/608)）。
- **ソート（`SortConditions`: `ObservableList<SortObject>`）**: 既定 6 件（`FilePath`, `ModifiedTime`, `Rate`, `UsageCount`, `FileSize`, `Random`）。作り付けの 19 種の `SortItemKey`（`FilePath`, `FileName`, `Folder`, `Extension`, `MediaType`, `CreationTime`, `ModifiedTime`, `LastAccessTime`, `RegisteredTime`, `TakenTime`, `LastViewedTime`, `FileSize`, `Resolution`, `Duration`, `Rate`, `Favorite`, `UsageCount`, `Location`, `Random`）。保存済みの設定の値を変えないよう、列挙値は末尾に追加し、画面に並べる順は `SortDisplayHelper.KeyDisplayOrder` で決めます。カスタムプロパティで並べる項目は `CustomProperty` と `CustomPropertyId` の組で持ちます。
- **グルーピング（`GroupKeyOrder`: `ObservableList<GroupKey>`）**: 全 12 種（`None`, `CreationTime`, `ModifiedTime`, `RegisteredTime`, `Folder`, `MediaType`, `Rate`, `FileSize`, `Resolution`, `Extension`, `Duration`, `TakenTime`）。`GroupKeyHelper` が SQL の `ApplyGroupOrder` とメモリ上グループ見出し構築のバケット規則を共有します（日付は `CurrentCulture.DateTimeFormat.FirstDayOfWeek` 準拠で今週/先週を分類、ファイルサイズは 100KB～50GB+ の 14 段階、解像度は ～8K+ の 7 段階、再生時間は 1m～24h+ の 13 段階）。

---

## 7. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| 検索条件・カタログ | `MediaDeck.Composition/Interfaces/Files/ISearchCondition.cs`、`MediaDeck.Core/Models/Files/SearchConditions/*` |
| 通知・状態・履歴 | `MediaDeck.Core/Models/Files/SearchConditionManager.cs`、`SearchNavigationHistory.cs`、`MediaDeck.Core/Models/NotificationDispatcher/SearchConditionNotificationDispatcher.cs` |
| メタデータキー | `MediaDeck.Core/Services/MetadataKeys/*` |
| ローダー・クエリ | `MediaDeck.Core/Models/Files/MediaContentLibrary.cs`、`MediaDeck.Core/Models/Files/Loaders/*` |
| リポジトリ | `MediaDeck.Core/Models/Repositories/*` |
| カスタムプロパティ | `MediaDeck.Core/Models/CustomProperties/*`、`MediaDeck.ViewModels/CustomProperties/*`、`MediaDeck.ViewModels/Panes/DetailPanes/CustomPropert*.cs` |
| フィルター・ソート・グループ | `MediaDeck.Core/Models/Files/{Filter,Sort,Group}/*` |
| DB 規約・UDF・LIKE | `MediaDeck.Composition/Database/{MediaDeckDbContext.cs,SqliteLikePattern.cs,DatabaseQueryLimits.cs}` |
| パーサー・比較器 | `MediaDeck.Common/Utilities/{DecimalSeparatorNormalizer,DurationText,FileSizeText,SearchTextNormalizer,SqliteNoCaseComparer}.cs` |
| 設定・状態・永続化 | `MediaDeck.Composition/Stores/Config/Model/{SearchConfigModel,SearchDefinitionsConfigModel}.cs`、`MediaDeck.Store/State/SearchConditionSerializer.cs` |
| テスト | `MediaDeck.Core.Tests/Models/Files/*`、`MediaDeck.Core.Tests/Stores/State/TabStateModelTests.cs`、`MediaDeck.Core.Tests/ViewModels/TabLazyLoadTests.cs` |
