# 多言語 UI レビュー結果（2026-12）

PR「多言語対応の観点で UI 文言を全面レビュー」で行った文言修正の全一覧。言語ごと・分類ごとに、変更前と変更後、理由（レビュー時のメモ、英語）を載せる。⚠ はネイティブ確認を推奨するもの。表中の ⏎ は改行、⍽ はノーブレークスペース（U+00A0）を表す。

このファイルはレビュー用の記録で、アプリの動作には関係しない。マージ時に不要なら削除してよい。

## 日本語（マスター） (`ja`)

修正 258 件（うちネイティブ確認推奨 17 件、⚠ 印）。

<details><summary>誤訳・文脈違い（4 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Details_DeleteTag.Text` | 削除 | タグを外す | This menu item removes the tag from the selected items (RemoveTagCommand), it does not delete the tag; "削除" right under 「タグ管理を開く」 reads as deleting the tag itself. Meaning clarified; translations should say Remove, not Delete. |
| ⚠ `FolderManager_RemoveFolder.Text` | このフォルダを削除 | このフォルダの登録を解除 | The button only unregisters the folder from MediaDeck (code: 「フォルダーの登録解除」); "削除" with a red trash icon suggests deleting the folder on disk. B-half FolderManager_DeleteConfirmation_* should be aligned. |
| `WebViewerWeb_LoginDescription` | PC の MediaDeck の設定画面（Web ビューア）に表示されている 6 桁の PIN を入力してください。 | PC の MediaDeck の「Web ビューア」ウィンドウに表示されている 6 桁の PIN を入力してください。 | The PIN is shown in the "Web ビューア" window (WebViewerWindow_Title), not in the Settings window; "設定画面" sends users to the wrong place. en "MediaDeck settings (Web viewer)" has the same issue. |
| `FilterCreator_FolderGroup_ShortTitle` | フォルダ | フォルダグループ | This chip selects the folder-group filter (en "Folder Group"); "フォルダ" suggests a plain folder filter. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（18 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Statistics_Refresh.ToolTipService.ToolTip` | 集計し直す | 再集計 | Button tooltip should be a 体言止め command label; "再集計" is the standard term (cf. 再実行, 再生成). |
| `Statistics_Refresh.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | 集計し直す | 再集計 | Same as the tooltip of this button. |
| `FolderRepository_IncludeSubDirectories.Content` | サブディレクトリを含める | サブフォルダを含める | Windows UI says フォルダ, not ディレクトリ; the search chip for the same option already says （サブフォルダを含む）. |
| `FolderManager_GroupSubfolders.Header` | 配下フォルダをグループ化 | サブフォルダをグループ化 | "配下フォルダ" is unusual; サブフォルダ is the standard term and used elsewhere. |
| `SortItemKey_Location` | 座標 | 位置情報 | "座標" is technical; users know this as 位置情報 (the filter short title already uses 位置情報). |
| `FilterCreator_Location_Title` | 座標フィルター | 位置情報フィルター | 座標→位置情報 (consistent with FilterCreator_Location_ShortTitle). |
| `FilterCreator_Location_Contains_True` | 座標情報を含む | 位置情報を含む | 座標情報→位置情報 (common term, consistent with the filter title). |
| `FilterItem_Location_Contains_True` | 座標情報を含む | 位置情報を含む | 座標情報→位置情報 (common term, consistent with the filter title). |
| `FilterCreator_Location_Contains_False` | 座標情報を含まない | 位置情報を含まない | 座標情報→位置情報 (common term, consistent with the filter title). |
| `FilterItem_Location_Contains_False` | 座標情報を含まない | 位置情報を含まない | 座標情報→位置情報 (common term, consistent with the filter title). |
| `ConfigStore_LoadError_Corrupted` | アプリケーション設定ファイルが破損しています。デフォルト設定を使用します。 | アプリケーション設定ファイルが破損しています。既定の設定を使用します。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `ConfigStore_LoadError_CorruptedWithBackup` | アプリケーション設定ファイルが破損しています。デフォルト設定を使用します。元のファイルは {0} に退避しました。 | アプリケーション設定ファイルが破損しています。既定の設定を使用します。元のファイルは {0} に退避しました。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `StateStore_LoadError_Corrupted` | 状態設定ファイルが破損しています。デフォルト設定を使用します。 | 状態設定ファイルが破損しています。既定の設定を使用します。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `StateStore_LoadError_CorruptedWithBackup` | 状態設定ファイルが破損しています。デフォルト設定を使用します。元のファイルは {0} に退避しました。 | 状態設定ファイルが破損しています。既定の設定を使用します。元のファイルは {0} に退避しました。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `StateStore_LoadError_CannotRead` | 状態設定ファイルを読み込めません。デフォルト設定を使用します。 | 状態設定ファイルを読み込めません。既定の設定を使用します。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `StateStore_LoadError_Unexpected` | 状態設定の読み込み中にエラーが発生しました。デフォルト設定を使用します。 | 状態設定の読み込み中にエラーが発生しました。既定の設定を使用します。 | Microsoft term for "default" is 既定; the app already uses 既定 ("システムの既定", "既定ツール"). |
| `About_ViewUpdateDetails.Text` | 更新の詳細を見る | 更新の詳細を表示 | Microsoft UI uses "表示" for view commands; "見る" is casual for a button. |
| `GroupManager_ListHint.Text` | プルダウンに表示される順番をドラッグまたは上下ボタンで変更できます | ドロップダウンに表示される順番は、ドラッグまたは上下のボタンで変更できます | Microsoft term is "ドロップダウン" (not "プルダウン"); sentence reads more naturally with "は". |

</details>

<details><summary>言語内の不統一・参照先との食い違い（121 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `NavMenu_DuplicateDetector.Text` | 重複ファイル検索 | 重複ファイル検出 | Menu item said "検索" but the window it opens is titled 「重複ファイル検出」 and its button is 「検出開始」; aligned to 検出. |
| `Statistics_Error.Message` | しばらくしてから「集計し直す」を押してください。 | しばらくしてから「再集計」を押してください。 | References the button name; updated to the new label 「再集計」. |
| `SearchConfigPage_InitialLoadCount.Text` | 初期ロード件数 | 初期読み込み件数 | 表記ゆれ: the same section mixes ロード and 読み込み (増分読み込み件数); unified to 読み込み. |
| `SearchConfigPage_IncrementalLoadCountDesc.Text` | 初期ロード以降に追加するUI反映のバッチサイズ | 初期読み込み以降に追加で UI に反映するバッチサイズ | ロード→読み込み (same section); "追加するUI反映" was an awkward noun chain; added Latin/Japanese spacing. |
| `SearchConfigPage_MaxLoadCount.Text` | 最大ロード件数 | 最大読み込み件数 | ロード→読み込み, consistent with 増分読み込み件数 in the same section. |
| `AlbumRepository_ContextCreateSmartAlbum.Text` | 今の検索条件をスマートアルバムとして保存... | 現在の検索条件をスマートアルバムとして保存... | "今の" vs "現在の" 表記ゆれ (6 vs 7); unified to the more formal UI term 現在の. |
| `AlbumRepository_CreateSmartAlbum.Text` | 今の検索条件を保存 | 現在の検索条件を保存 | 今の→現在の (unified). |
| `AlbumRepository_ContextUpdateSmartAlbum.Text` | 今の検索条件で更新 | 現在の検索条件で更新 | 今の→現在の (unified). |
| `AlbumRepository_SmartAlbumUpdated` | 「{0}」の検索条件を今の検索条件で更新しました。 | 「{0}」の検索条件を現在の検索条件で更新しました。 | 今の→現在の (unified). |
| `AlbumRepository_SmartAlbumDuplicate` | 「{0}」という名前のアルバムが既にあります。 | 「{0}」という名前のアルバムがすでにあります。 | 既に/すでに 表記ゆれ; MS style and file majority use すでに. |
| `Details_Property_ModifiedTime` | 編集日時 | 更新日時 | Same property is 更新日時 in sort keys and grouping (and in Windows Explorer); 編集日時 is a 表記ゆれ. |
| `SearchProperty_ModifiedTime` | 編集日時 | 更新日時 | Same as Details_Property_ModifiedTime: unify to Explorer term 更新日時. |
| ⚠ `SearchProperty_MediaType` | メディアの種類 | メディアタイプ | Same concept appears as メディアタイプ (7), メディアの種類 (2) and メディア種別 (3); unified to the majority メディアタイプ (cf. メディアタイプフィルター). |
| `SearchProperty_HealthStatus` | 読み取り状態 | 読み込み状態 | Its values say 読み込みエラー; 読み取り/読み込み 表記ゆれ. |
| `ExecConfig_FilePath.ToolTipService.ToolTip` | 実行プログラムの絶対パスです。 | 実行ファイルの絶対パスです。 | Header of this field is 「実行ファイルパス」; "実行プログラム" is inconsistent. |
| `Execution_Help_Intro.Text` | 起動引数（オプション）には、以下のプレースホルダーを使用して実行時にファイル情報を動的に埋め込むことができます。 | 起動引数（オプション）には、次のプレースホルダーを使用して実行時にファイル情報を動的に埋め込むことができます。 | "以下の" vs "次の" (1 vs 6); MS style and file use 次の. |
| `RenameAlbumDialog.Title` | アルバム名を変更 | アルバム名の変更 | Other rename dialog titles use the noun form (名前の変更, タブ名の変更). |
| `RenameAlbumDialog_Error_Duplicate` | 同じ名前のアルバムが既に存在します。 | 同じ名前のアルバムがすでに存在します。 | 既に→すでに (unified). |
| `TabRenameDialog_Name.PlaceholderText` | 名前を入力してください | 名前を入力 | All other input placeholders are short forms (タグ名を入力, 説明を入力, 比較する値を入力). |
| `TagManager_Detail.Text` | 詳細 | 説明 | This field is the tag description; the new-tag dialog labels the same field 「説明（任意）」. |
| `TagManager_DetailInput.PlaceholderText` | 詳細を入力 | 説明を入力 | Same field as NewTagDialog_DescriptionInput (「説明を入力」). |
| `TagManager_AddTag.ToolTipService.ToolTip` | 新しいタグを追加します | 新しいタグを追加 | Sibling tooltips are 体言止め (新しいタグカテゴリを追加, 選択中のタグカテゴリを削除). |
| `TagManager_DeleteTag.ToolTipService.ToolTip` | このタグを削除します | このタグを削除 | Tooltip style: 体言止め like the other tooltips. |
| `TagCategory_Unassigned_Detail` | カテゴリーが設定されていないタグ | カテゴリが設定されていないタグ | カテゴリー (1) vs カテゴリ (23): unified to カテゴリ. |
| ⚠ `Config_Environment_Theme_Default` | システム設定に従う | Windows の設定に従う | The accent-color option on the same page says 「Windows の設定に従う」; theme said 「システム設定に従う」. |
| `EnvironmentConfigPage_SectionDescription.Text` | アプリケーションのテーマとシステムバックドロップを選択します | アプリケーションのテーマ、アクセント色、背景効果を選択します | "システムバックドロップ" is developer jargon and does not match the label on the same page (「背景効果」); accent color was also missing. |
| `ThumbnailConfigPage_CreateLargeThumbnailDesc.Text` | 動画・PDF・アーカイブ等の拡大表示や詳細プレビュー用に高解像度の大きいサムネイルを生成します。画像は常に元ファイルが使用されます。 | 動画・PDF・アーカイブなどの拡大表示や詳細プレビュー用に高解像度の大きいサムネイルを生成します。画像には常に元ファイルが使用されます。 | 等/など 表記ゆれ (MS style: など); "画像は…元ファイルが使用されます" had a double subject. |
| ⚠ `SortManager_WindowTitle` | ソート管理 | 並べ替えの管理 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_SortConditionsTitle.Text` | ソート条件 | 並べ替え条件 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_AddConditionButton.ToolTipService.ToolTip` | 新しいソート条件を追加 | 新しい並べ替え条件を追加 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_ConditionNameTextBox.PlaceholderText` | ソート条件の名前を入力 | 並べ替え条件の名前を入力 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_AddSortItemLabel.Text` | ソート項目を追加 | 並べ替え項目を追加 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_SortItemComboBox.PlaceholderText` | ソート項目を選択 | 並べ替え項目を選択 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_ActiveSortItemsLabel.Text` | 適用中のソート項目 | 適用中の並べ替え項目 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| ⚠ `SortManager_RemoveSortItemButton.ToolTipService.ToolTip` | このソート項目を削除 | この並べ替え項目を削除 | ソート/並べ替え 表記ゆれ: the toolbar and menu say 並べ替え (Windows standard) and 「並べ替えの設定...」 opens this window; unified to 並べ替え. B-half SortManager_* keys need the same. |
| `FilterCreator_Duration_Title` | 再生時間 | 再生時間フィルター | All sibling filter titles end with フィルター. |
| `FilterItem_Rate_GreaterThan` | 評価が「{0}」を超える | 評価が {0} を超える | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Rate_GreaterThanOrEqual` | 評価が「{0}」以上 | 評価が {0} 以上 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Rate_Equal` | 評価が「{0}」と等しい | 評価が {0} と等しい | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Rate_LessThanOrEqual` | 評価が「{0}」以下 | 評価が {0} 以下 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Rate_LessThan` | 評価が「{0}」未満 | 評価が {0} 未満 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Width_GreaterThan` | 幅が「{0}」を超える | 幅が {0} を超える | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Width_GreaterThanOrEqual` | 幅が「{0}」以上 | 幅が {0} 以上 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Width_Equal` | 幅が「{0}」と等しい | 幅が {0} と等しい | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Width_LessThanOrEqual` | 幅が「{0}」以下 | 幅が {0} 以下 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Width_LessThan` | 幅が「{0}」未満 | 幅が {0} 未満 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Height_GreaterThan` | 高さが「{0}」を超える | 高さが {0} を超える | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Height_GreaterThanOrEqual` | 高さが「{0}」以上 | 高さが {0} 以上 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Height_Equal` | 高さが「{0}」と等しい | 高さが {0} と等しい | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Height_LessThanOrEqual` | 高さが「{0}」以下 | 高さが {0} 以下 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Height_LessThan` | 高さが「{0}」未満 | 高さが {0} 未満 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Area_GreaterThan` | 解像度が「{0}」を超える | 解像度が {0} を超える | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Area_GreaterThanOrEqual` | 解像度が「{0}」以上 | 解像度が {0} 以上 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Area_Equal` | 解像度が「{0}」と等しい | 解像度が {0} と等しい | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Area_LessThanOrEqual` | 解像度が「{0}」以下 | 解像度が {0} 以下 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `FilterItem_Resolution_Area_LessThan` | 解像度が「{0}」未満 | 解像度が {0} 未満 | Numeric value quoted with 「」 is unnatural and inconsistent with the duration items (「再生時間が {0} 以上」); write the number plainly with spaces. |
| `BulkThumbnailRegeneration_HeaderTitle.Text` | 一括サムネイル再生成 | サムネイル一括再生成 | Window title says 「サムネイル一括再生成」; header said 「一括サムネイル再生成」. |
| `BulkThumbnailRegeneration_HeaderDescription.Text` | メディア種別ごとの設定を確認してサムネイルを一括再生成します | メディアタイプごとの設定を確認してサムネイルを一括再生成します | Same window labels the field 「メディアタイプ:」; メディア種別/メディアタイプ 表記ゆれ. |
| `BulkThumbnailRegeneration_SettingsHeader.Text` | メディア種別ごとの設定 | メディアタイプごとの設定 | メディア種別→メディアタイプ (same window uses メディアタイプ). |
| `FolderManager_AlreadyAdded_Title` | フォルダーは登録済みです | フォルダは登録済みです | Long-vowel consistency: file uses フォルダ (55) far more than フォルダー (9); glossary lists フォルダ first. |
| `FolderManager_AlreadyAdded_Message` | 次のフォルダーはすでに登録されています。⏎{0} | 次のフォルダはすでに登録されています。⏎{0} | Long-vowel consistency: file uses フォルダ (55) far more than フォルダー (9); glossary lists フォルダ first. |
| `FolderManager_ScanFailed_Title` | スキャンできなかったフォルダーがあります | スキャンできなかったフォルダがあります | Long-vowel consistency: file uses フォルダ (55) far more than フォルダー (9); glossary lists フォルダ first. |
| `FolderManager_ScanFailed_Message` | 次のフォルダーをスキャンできませんでした。ドライブが接続されているか、フォルダーが存在するかを確認してください。⏎{0} | 次のフォルダをスキャンできませんでした。ドライブが接続されているか、フォルダが存在するかを確認してください。⏎{0} | Long-vowel consistency: file uses フォルダ (55) far more than フォルダー (9); glossary lists フォルダ first. |
| `Details_ReadError_OpenFolder.Content` | フォルダーを開く | フォルダを開く | Long-vowel consistency: file uses フォルダ (55) far more than フォルダー (9); glossary lists フォルダ first. |
| `FolderGroup_Badge.Text` (UI) | フォルダー | フォルダ | Long-vowel consistency: フォルダ is the file-wide form. |
| `UpdateNotification_Status_FailedNotWritable` | MediaDeck のフォルダーに書き込めないため、アップデートを適用できません。書き込みできるフォルダーへ移すか、ダウンロードページから手動で更新してください。 | MediaDeck のフォルダに書き込めないため、アップデートを適用できません。MediaDeck を書き込み可能なフォルダへ移動するか、ダウンロードページから手動で更新してください。 | Unify フォルダー->フォルダ; also state what to move (MediaDeck), the original "書き込みできるフォルダーへ移す" lacked an object. |
| `Viewer_ContextCreateNewAlbum` | アルバムを新規作成 | アルバムを新規作成... | Opens the new-album dialog; Windows convention and the album pane menu (AlbumRepository_ContextCreateAlbum "アルバムを新規作成...") use an ellipsis. |
| `Viewer_ContextRenameFile` | 名前を変更 | 名前を変更... | Opens the rename dialog; matches AlbumRepository_ContextRenameAlbum "名前を変更..." and Windows ellipsis convention. |
| `NavMenu_UpdateNotification_ToolTipFormat` | 新しいバージョン (v{0}) が利用可能です。クリックして詳細を確認します。 | 新しいバージョン（v{0}）を利用できます。クリックして詳細を確認します。 | Inside sentences the file uses full-width parentheses ("前回のアップデート（v{0}）を"); "利用可能です" -> "利用できます" to match UpdateAvailableNotification_* wording. |
| `About_UpdateStatus_AvailableFormat` | 新しいバージョン (v{0}) が利用可能です。 | 新しいバージョン（v{0}）を利用できます。 | Full-width parentheses inside a sentence and "利用できます" wording, consistent with UpdateResult_NotAppliedFormat and UpdateAvailableNotification_*. |
| `Group_Duration_1MinTo5Min` | 1分 ～ 5分 | 1～5分 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_5MinTo10Min` | 5分 ～ 10分 | 5～10分 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_10MinTo30Min` | 10分 ～ 30分 | 10～30分 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_30MinTo1Hour` | 30分 ～ 1時間 | 30分～1時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_1HourTo2Hours` | 1時間 ～ 2時間 | 1～2時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_2HoursTo3Hours` | 2時間 ～ 3時間 | 2～3時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_3HoursTo4Hours` | 3時間 ～ 4時間 | 3～4時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_4HoursTo6Hours` | 4時間 ～ 6時間 | 4～6時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_6HoursTo8Hours` | 6時間 ～ 8時間 | 6～8時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_8HoursTo12Hours` | 8時間 ～ 12時間 | 8～12時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `Group_Duration_12HoursTo24Hours` | 12時間 ～ 24時間 | 12～24時間 | Spaces around full-width ～ between Japanese words are non-standard; match the duration presets in the filter ("1～10分", "30分～1時間"). |
| `UpdateNotification_Status_Failed` | アップデートの適用に失敗しました。時間をおいて再度お試しいただくか、ダウンロードページから手動で更新してください。 | アップデートの適用に失敗しました。しばらくしてからもう一度お試しいただくか、ダウンロードページから手動で更新してください。 | Unify "時間をおいて再度" -> "しばらくしてからもう一度" (used by About_UpdateStatus_* and LogConsole_CopyFailed). |
| `UpdateNotification_Status_FailedDiskFull` | ディスクの空き容量が足りないため、アップデートを適用できません。空き容量を増やしてから再度お試しください。 | ディスクの空き容量が足りないため、アップデートを適用できません。空き容量を増やしてから、もう一度お試しください。 | Unify "再度" -> "もう一度" across retry messages. |
| `About_UpdateStatus_FailedRateLimited` | GitHub への問い合わせが多すぎるため、アップデートを確認できませんでした。しばらくしてから再度お試しください。 | GitHub への問い合わせが多すぎるため、アップデートを確認できませんでした。しばらくしてからもう一度お試しください。 | Unify "再度" -> "もう一度" across retry messages. |
| `About_UpdateStatus_FailedUnknown` | アップデートの確認に失敗しました。しばらくしてから再度お試しください。 | アップデートの確認に失敗しました。しばらくしてからもう一度お試しください。 | Unify "再度" -> "もう一度" across retry messages. |
| `UpdateAvailableNotification_MessageFormat` | MediaDeck v{0} を利用できます。タイトルバーの更新ボタンから更新できます。 | MediaDeck v{0} を利用できます。タイトルバーの「アップデート」ボタンから更新できます。 | The title-bar button is labelled "アップデート" (NavMenu_UpdateAvailable); quote it with 「」 as a UI name. |
| `UpdateAvailableNotification_Message` | MediaDeck の新しいバージョンを利用できます。タイトルバーの更新ボタンから更新できます。 | MediaDeck の新しいバージョンを利用できます。タイトルバーの「アップデート」ボタンから更新できます。 | The title-bar button is labelled "アップデート" (NavMenu_UpdateAvailable); quote it with 「」 as a UI name. |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | このバージョンの通知を出さないようにします。バージョン情報の画面からは更新できます。 | このバージョンの通知を表示しないようにします。「MediaDeck について」からは引き続き更新できます。 | The About window is called "MediaDeck について" (glossary, NavMenu_About); "バージョン情報の画面" names no real window. "通知を出さない" -> "表示しない". |
| `FilterManager_NoFilterItemsSummary` | ルールが未設定 | フィルター項目が未設定 | The filter manager calls these "フィルター項目" (FilterManager_AddFilterItemLabel, ActiveFilterItemsLabel); "ルール" appears only here. Parallel to "ソート項目が未設定". |
| `FilterManager_EmptyFilterItemsMessage.Text` | ルールがまだありません。上のカテゴリから条件を追加してください。 | フィルター項目がまだありません。上のカテゴリを選んで追加してください。 | Use "フィルター項目" consistently (not "ルール"); the chips above are categories, the item is added from them. |
| `FilterCreator_Tag_Placeholder.PlaceholderText` | タグ名を入力（読み仮名・別名でも検索可） | タグ名を入力（読み・エイリアスでも検索可） | Tag fields are called "読み" (TagManager_Ruby) and "エイリアス" (TagManager_Aliases); "読み仮名・別名" names neither. |
| `UiConfigPage_ShowGroupInToolbarLabel.Text` | グループをツールバーに表示 | グループ化をツールバーに表示 | The control is labelled "グループ化" (Group_Header, Group_Settings). |
| `Group_OpenSettingsMenu` | グループの設定... | グループ化の設定... | Match "グループ化設定" (Group_Settings tooltip) and the "グループ化管理" window it opens. |
| `FileRecycler_MoveFailed_Message` | {0} 件のファイルをごみ箱へ移動できませんでした。ほかのアプリで開いていないか確認してください。 | {0} 件のファイルをごみ箱へ移動できませんでした。他のアプリで開いていないか確認してください。 | 表記ゆれ: "他のアプリ" is the majority form (5 vs 3: Clipboard_*, WebViewer_*). |
| `FileRelocator_MoveFailed_Message` | {0} 件のファイルを移動できませんでした。ほかのアプリで開いていないか確認してください。 | {0} 件のファイルを移動できませんでした。他のアプリで開いていないか確認してください。 | 表記ゆれ: "他のアプリ" is the majority form. |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | 実行タイプ | 実行方法 | The same setting is called "実行方法" in [Main] ExecConfig_ExecutionType.Header; "実行タイプ" is an inconsistent katakana-ism. |
| `SortManager_RemoveConditionButton.ToolTipService.ToolTip` | 選択中のソート条件を削除 | 選択中の並べ替え条件を削除 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_ConditionSettingsHeader.Text` | ソート条件の設定 | 並べ替え条件の設定 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_DeleteConditionButton.ToolTipService.ToolTip` | このソート条件を削除 | この並べ替え条件を削除 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_NoSortItemsSummary` | ソート項目が未設定 | 並べ替え項目が未設定 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_EmptyConditionsTitle.Text` | ソート条件がありません | 並べ替え条件がありません | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_CreateFirstCondition.Text` | 新しいソート条件を作成 | 新しい並べ替え条件を作成 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_SelectConditionMessage.Text` | 左の一覧からソート条件を選択してください | 左の一覧から並べ替え条件を選択してください | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `SortManager_EmptySortItemsMessage.Text` | ソート項目がまだありません。上の欄から追加してください。 | 並べ替え項目がまだありません。上の欄から追加してください。 | Cross-half glossary: half A unified ソート to 並べ替え (Windows term; toolbar, menu 「並べ替えの設定...」 and window title 「並べ替えの管理」 already use it); these keys in the same window still said ソート. |
| `FilterCreator_MediaType_ShortTitle` | 種別 | メディアタイプ | Cross-half glossary: メディアタイプ was chosen for this concept (SearchProperty_MediaType, メディアタイプフィルター, BulkThumbnail 「メディアタイプ:」); remaining メディア種別/メディアの種類/種別 variants unified. This is the filter category chip next to タグ/評価/フォルダグループ, so the long form fits. |
| `FilterCreator_MediaType_Description` | メディアの種別（画像または動画）で絞り込みます。 | メディアタイプ（画像または動画）で絞り込みます。 | Cross-half glossary: メディアタイプ was chosen for this concept (SearchProperty_MediaType, メディアタイプフィルター, BulkThumbnail 「メディアタイプ:」); remaining メディア種別/メディアの種類/種別 variants unified. |
| `GroupKey_MediaType` | メディア種別 | メディアタイプ | Cross-half glossary: メディアタイプ was chosen for this concept (SearchProperty_MediaType, メディアタイプフィルター, BulkThumbnail 「メディアタイプ:」); remaining メディア種別/メディアの種類/種別 variants unified. |
| `WebViewerWeb_TypeLabel` | メディアの種類 | メディアタイプ | Cross-half glossary: メディアタイプ was chosen for this concept (SearchProperty_MediaType, メディアタイプフィルター, BulkThumbnail 「メディアタイプ:」); remaining メディア種別/メディアの種類/種別 variants unified. (aria-label of the web viewer type selector.) |
| `Statistics_MediaTypeHeader.Text` | 種類別の件数と容量 | メディアタイプ別の件数と容量 | Cross-half glossary: メディアタイプ was chosen for this concept (SearchProperty_MediaType, メディアタイプフィルター, BulkThumbnail 「メディアタイプ:」); remaining メディア種別/メディアの種類/種別 variants unified. The statistics header lists the same media types (画像/動画/PDF...); cf. ExecutionConfigPage_Description 「メディアタイプ別」. |
| `ExecConfig_ToolName.PlaceholderText` | ツール名 (例: VLC) | ツール名（例: VLC） | Must equal the [UI] copy of this key, which half B changed to full-width （） around Japanese content (file convention). |
| `ExecConfig_ToolName.ToolTipService.ToolTip` (UI) | 設定画面やメニューで表示されるツールの名前です。 | 設定画面やメニューに表示されるツールの名前です。 | Must equal the [Main] copy, which half A corrected (particle: 〜に表示される). |
| `ExecConfig_FilePath.ToolTipService.ToolTip` (UI) | 実行プログラムの絶対パスです。 | 実行ファイルの絶対パスです。 | Must equal the [Main] copy, which half A changed to 実行ファイル to match the 「実行ファイルパス」 field header. |
| `RenameFileDialog_Error_Failed` | 名前を変更できませんでした。ほかのアプリで開いていないか確認してください。 | 名前を変更できませんでした。他のアプリで開いていないか確認してください。 | ほかの→他の: every other message uses 他のアプリ (FileRecycler_MoveFailed_Message, FileRelocator_MoveFailed_Message, Clipboard_*); half B decision. |
| `SearchConfigPage_Description` | 検索結果の読み込み件数等を設定します | 検索結果の読み込み件数などを設定します | 等→など: half A chose など (Microsoft style; file majority) and changed it elsewhere; remaining 等 unified. (Key appears unused.) |
| `About_UpdateStatus_NotSupported` | 現在の実行環境（開発ビルド等）ではアップデートの確認を利用できません。 | 現在の実行環境（開発ビルドなど）ではアップデートの確認を利用できません。 | 等→など: half A chose など (Microsoft style; file majority) and changed it elsewhere; remaining 等 unified. |
| `FilterCreator_Exists_Description` | 実ファイルがディスク上に存在するか（リンク切れ等）で絞り込みます。 | 実ファイルがディスク上に存在するか（リンク切れなど）で絞り込みます。 | 等→など: half A chose など (Microsoft style; file majority) and changed it elsewhere; remaining 等 unified. |
| `FilterItem_FolderGroup_Include` | フォルダグループの配下 | フォルダグループ内 | 配下/配下外 for the folder-group filter: half B changed the filter options to 「フォルダグループ内／フォルダグループ外」 (配下外 is a coined term); the filter-item labels shown for the same choice, the description and the old option keys must match. |
| `FilterItem_FolderGroup_Exclude` | フォルダグループの配下外 | フォルダグループ外 | 配下/配下外 for the folder-group filter: half B changed the filter options to 「フォルダグループ内／フォルダグループ外」 (配下外 is a coined term); the filter-item labels shown for the same choice, the description and the old option keys must match. |
| `FilterCreator_FolderGroup_Include` | 配下 | 内 | 配下/配下外 for the folder-group filter: half B changed the filter options to 「フォルダグループ内／フォルダグループ外」 (配下外 is a coined term); the filter-item labels shown for the same choice, the description and the old option keys must match. (Key appears unused.) |
| `FilterCreator_FolderGroup_Exclude` | 配下外 | 外 | 配下/配下外 for the folder-group filter: half B changed the filter options to 「フォルダグループ内／フォルダグループ外」 (配下外 is a coined term); the filter-item labels shown for the same choice, the description and the old option keys must match. (Key appears unused.) |
| `FilterCreator_FolderGroup_Description` | 登録されたフォルダグループの配下かどうかで絞り込みます。 | フォルダグループ内のファイルかどうかで絞り込みます。 | 配下/配下外 for the folder-group filter: half B changed the filter options to 「フォルダグループ内／フォルダグループ外」 (配下外 is a coined term); the filter-item labels shown for the same choice, the description and the old option keys must match. |

</details>

<details><summary>不自然・直訳調の表現（41 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MapViewer_ShowItemsInView.ToolTipService.ToolTip` | 今の地図の範囲に写っているものを一覧で見る | 現在の地図の範囲にあるアイテムを一覧表示 | "写っているもの" (things photographed) is the wrong notion for items located in the map area; casual "今の/一覧で見る" replaced by standard "現在の/一覧表示". |
| `MapViewer_ShowItemsInView.AutomationProperties.Name` | この範囲を一覧で見る | この範囲を一覧表示 | Button/menu label: standard concise "一覧表示" instead of casual "一覧で見る"; kept identical across button text, automation name and context menu. |
| `MapViewer_ShowItemsInViewText.Text` | この範囲を一覧で見る | この範囲を一覧表示 | Button/menu label: standard concise "一覧表示" instead of casual "一覧で見る"; kept identical across button text, automation name and context menu. |
| `MapViewer_ShowItemsInViewMenu` | この範囲を一覧で見る | この範囲を一覧表示 | Button/menu label: standard concise "一覧表示" instead of casual "一覧で見る"; kept identical across button text, automation name and context menu. |
| ⚠ `Statistics_Missing` | ファイルが見つからない | 見つからないファイル | Row label in a list with タグなし／評価なし／撮影日時なし; a predicate clause "ファイルが見つからない" reads like a sentence fragment. Use a noun phrase. |
| `AlbumRepository_SmartAlbumNoConditions` | 保存する検索条件がありません。検索欄に条件を入れてから保存してください。 | 保存する検索条件がありません。検索欄に条件を追加してから保存してください。 | "条件を入れて" is colloquial for UI text; use 追加して. |
| `SearchToken_Include` | 除外をやめる | 除外を解除 | "除外をやめる" is colloquial; "解除" is the standard UI verb for undoing an exclusion. |
| `ExecConfig_ToolName.ToolTipService.ToolTip` | 設定画面やメニューで表示されるツールの名前です。 | 設定画面やメニューに表示されるツールの名前です。 | Correct particle: 〜に表示される (displayed in), not 〜で表示される. |
| `RenameAlbumDialog_Error_UnderSource` | 変更元アルバムの配下に移動することはできません。 | アルバムを自身の配下に移動することはできません。 | "変更元アルバム" is unclear; the error means an album cannot be moved under itself. |
| `CloseWindowDialog_MessageFormat` | このウィンドウには {0} 個のタブが開いています。これらのタブを別のウィンドウに移動しますか？ 移動しない場合、これらのタブは閉じられます。 | このウィンドウには {0} 個のタブが開いています。これらのタブを別のウィンドウに移動しますか？移動しない場合、タブは閉じられます。 | Removed the repeated "これらのタブ" and the half-width space after full-width ？ (file convention: no space, e.g. 「削除しますか？この操作は…」). |
| `Splash_LoadingConfig` | 構成設定を読み込んでいます... | 設定を読み込んでいます... | "構成設定" is redundant/unidiomatic; the app calls these 設定 everywhere else. |
| `TagManager_ParentTagHint.Text` | 親タグで検索すると、このタグが付いたファイルも見つかります。一覧でタグを別のタグへドラッグしても付け替えられます。 | 親タグで検索すると、このタグが付いたファイルも見つかります。一覧でタグを別のタグにドラッグして、親タグを付け替えることもできます。 | "付け替えられます" had no object; state that dragging changes the parent tag. |
| `FolderManager_EmptyFoldersMessage.Text` | 「追加」ボタンを押して、フォルダスキャン設定を追加してください。 | 「追加」ボタンを押して、スキャンするフォルダを追加してください。 | "フォルダスキャン設定を追加" is jargon; the button adds a folder to scan. |
| `Config_Search_Description` | 検索やデータ読み込みパフォーマンスに関する設定です | 検索やデータ読み込みのパフォーマンスを設定します | Awkward noun chain "データ読み込みパフォーマンス"; also matches the 〜を設定します pattern of the other page descriptions. |
| `BulkThumbnailRegeneration_RunStatus_Completed` | すべての再生成が完了しました | 再生成がすべて完了しました | "すべての再生成" is literal; natural word order is 再生成がすべて完了しました. |
| `FileChangeSync_ApplyAllButton.Content` | 表示中をすべて反映 | 表示中の項目をすべて反映 | "表示中をすべて" lacks a noun; clipped wording. |
| `FileChangeSync_DiscardAllButton.Content` | 表示中をすべて無視 | 表示中の項目をすべて無視 | "表示中をすべて" lacks a noun; clipped wording. |
| `NavMenu_UpdateNotification_ToolTip` | 新しいバージョンが利用可能です。クリックして詳細を確認します。 | 新しいバージョンを利用できます。クリックして詳細を確認します。 | "利用可能です" is translationese; the same feature already says "を利用できます" (UpdateAvailableNotification_*). Unified. |
| `UpdateNotification_Heading.Text` | 新しいバージョンの MediaDeck が利用可能です | 新しいバージョンの MediaDeck を利用できます | Unify "が利用可能です" -> "を利用できます" across update messages. |
| `About_UpdateStatus_Available` | 新しいバージョンが利用可能です。 | 新しいバージョンを利用できます。 | Unify "が利用可能です" -> "を利用できます" across update messages. |
| `TagManager_DeleteTagConfirmation_Content` | この操作は元に戻せません。関連するファイルからのタグ付けも解除されます。 | この操作は元に戻せません。このタグが付いているファイルからもタグが外れます。 | "関連するファイルからのタグ付けも解除されます" is stiff/machine-like; say plainly that the tag is removed from the files. |
| `FileChangeMonitor_ApplyError_Message` | 一部のファイル変更をデータベースへ反映できませんでした。競合する変更（削除など）がある場合は一緒に反映するか、状態を確認してください。 | 一部のファイル変更をデータベースに反映できませんでした。削除などの競合する変更がある場合は、それらもまとめて反映するか、ファイルの状態を確認してください。 | Clarify "一緒に反映" (what with?) and vague "状態"; same meaning as en. |
| `FileChangeMonitor_ApplyError_Title` | 同期反映エラー | 変更の反映エラー | "同期反映エラー" is an unnatural compound; the UI calls the action "反映" (FileChangeSync_ApplyItemButton). |
| `Feedback_DescriptionTextBox.Header` | 詳細内容 * | 詳細 * | "詳細内容" is redundant; "詳細" is the usual label. |
| `Feedback_ContactTextBox.Header` | 返信先・連絡先（任意） | 連絡先（任意） | "返信先・連絡先" is redundant; "連絡先" covers both (en "Contact"). |
| `About_UpdateStatus_Initial` | 最新バージョンが公開されているか確認できます。 | 新しいバージョンが公開されているか確認できます。 | "最新バージョンが公開されているか" is odd (the latest is always published); en says "newer version". |
| ⚠ `FilterCreator_Exists_ShortTitle` | 存在 | ファイルの有無 | "存在" alone is unclear as a chip label; the filter checks whether the file exists on disk. |
| `FilterCreator_FolderGroup_OptionInclude` | フォルダグループ配下 | フォルダグループ内 | "配下" is stiff; matches SearchProperty_IsUnderFolderGroup "フォルダグループ内". |
| `FilterCreator_FolderGroup_OptionExclude` | フォルダグループ配下外 | フォルダグループ外 | "配下外" is unnatural; pair with "フォルダグループ内". |
| `GroupManager_ResetOrderButton_Text.Text` | 初期順に戻す | 初期状態に戻す | "初期順" is not a normal word; match the tooltip "表示順を初期状態に戻す". |
| `WebViewerWindow_SettingsSectionDescription.Text` | サーバーの実行中にポート番号・HTTPS・証明書を変更すると、サーバーを開始し直します | サーバーの実行中にポート番号・HTTPS・証明書を変更すると、サーバーを再起動します | "開始し直します" is unnatural; "再起動します". |
| `WebViewerWindow_PortDescription.Text` | 他のアプリと重なって開始できない場合に変更します（80、443、1024～65535） | 他のアプリとポートが競合して開始できない場合に変更します（80、443、1024～65535） | "他のアプリと重なって" is vague; say the port conflicts. |
| `ArchiveBulkThumbnailConfig_Title.Text` (UI) | アーカイブ (Archive) | アーカイブ | The English in parentheses (e.g. "(Archive)") is redundant in Japanese UI; PdfBulkThumbnailConfig_Title is just "PDF". (Key currently appears unused.) |
| `FolderGroupBulkThumbnailConfig_Title.Text` (UI) | フォルダグループ (FolderGroup) | フォルダグループ | The English in parentheses (e.g. "(Archive)") is redundant in Japanese UI; PdfBulkThumbnailConfig_Title is just "PDF". (Key currently appears unused.) |
| `ImageBulkThumbnailConfig_Title.Text` (UI) | 画像 (Image) | 画像 | The English in parentheses (e.g. "(Archive)") is redundant in Japanese UI; PdfBulkThumbnailConfig_Title is just "PDF". (Key currently appears unused.) |
| `VideoBulkThumbnailConfig_Title.Text` (UI) | 動画 (Video) | 動画 | The English in parentheses (e.g. "(Archive)") is redundant in Japanese UI; PdfBulkThumbnailConfig_Title is just "PDF". (Key currently appears unused.) |
| `ArchiveBulkThumbnailConfig_Description.Text` (UI) | アーカイブ内画像エントリの何番目を代表サムネイルとするかを指定します。 | アーカイブ内の何番目の画像を代表サムネイルにするかを指定します。 | "アーカイブ内画像エントリの何番目を…とする" is stiff; also aligned with the folder-group description. |
| `FolderGroupBulkThumbnailConfig_Description.Text` (UI) | フォルダ内アイテムの何番目を代表サムネイルとして用いるかを指定します。 | フォルダ内の何番目のアイテムを代表サムネイルにするかを指定します。 | "…として用いるか" is stiff; aligned with the archive description. |
| `FolderGroupBulkThumbnailConfig_OrderHint.Text` (UI) | フォルダグループは他のメディアアイテムの更新後に自動で最後に処理されます。 | フォルダグループは、他のメディアアイテムの更新が終わった後に自動で処理されます。 | "更新後に…最後に" is redundant. |
| `VideoBulkThumbnailConfig_ModeSeconds.Content` (UI) | 開始からの秒数指定 | 開始からの秒数で指定 | Radio option: "秒数指定" is clipped; "秒数で指定". |
| `VideoBulkThumbnailConfig_ModePercentage.Content` (UI) | 全体長の % 指定 | 全体の長さに対する % で指定 | "全体長の % 指定" is clipped/jargon; natural phrasing. |

</details>

<details><summary>記号・括弧・スペース（38 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TagRepository_TagButton.ToolTipService.ToolTip` | クリックでこのタグに切り替え、Ctrl+クリックで AND 条件に追加。アイテムをドロップするとタグを付けます | クリックでこのタグに切り替え、Ctrl+クリックで AND 条件に追加します。アイテムをドロップするとこのタグを付けます。 | Mixed 体言止め/です・ます in one tooltip and missing final 。; made both sentences complete and consistent. |
| `Statistics_Hint.Text` | 項目をクリックすると、メインウィンドウで今のタブの検索条件をその条件に置き換えて検索します（戻るで元に戻せます）。 | 項目をクリックすると、メインウィンドウで現在のタブの検索条件をその条件に置き換えて検索します（「戻る」で元に戻せます）。 | UI command name 戻る must be in 「」; "今の" unified to "現在の" (file majority / MS style). |
| `NavMenu_SyncNotificationFormat` | ファイル変更 ({0}件) | ファイル変更（{0} 件） | Full-width （） around Japanese text and a space between number and 件, both per file majority. |
| `FolderRepository_EmptyNoFoldersDescription.Text` | フォルダ管理から管理対象のフォルダを追加してください。 | 「フォルダ管理」から管理対象のフォルダを追加してください。 | Window/menu name referenced in a message goes in 「」 (file convention, e.g. 「追加」ボタン). |
| `FolderRepository_EmptyNoMediaDescription.Text` | フォルダ管理から登録フォルダをスキャンしてください。 | 「フォルダ管理」から登録フォルダをスキャンしてください。 | Window/menu name referenced in a message goes in 「」. |
| `Details_MultipleValues.Text` | (複数の値) | （複数の値） | Full-width parentheses around Japanese text (file majority). |
| `MetadataComparisonDialog_LoadingValues.Text` | 値の候補を読み込み中… | 値の候補を読み込み中... | Ellipsis 表記ゆれ: "..." (31) vs "…" (9); unified to the majority "..." (also used by 読み込み中... elsewhere). |
| `MetadataComparisonDialog_LoadingKeys.Text` | キー一覧を読み込み中… | キー一覧を読み込み中... | Ellipsis unified to "..." (file majority). |
| `EnvironmentConfigPage_RestartNotice.Message` | テーマ、アクセント色、背景効果の変更は即座に適用されます | テーマ、アクセント色、背景効果の変更はすぐに適用されます。 | InfoBar message is a full sentence (other InfoBar messages end with 。); 即座に→すぐに (more natural). |
| `FilterItem_Location_Range` | 範囲 [{0}] 〜 [{1}] 内 | 範囲 [{0}] ～ [{1}] 内 | Wave dash 〜 (U+301C) vs fullwidth tilde ～ (U+FF5E): file uses ～ 43 times; unified. |
| `FileChangeSync_OldPathLabel.Text` | 変更前： | 変更前: | Full-width ： vs half-width : (file majority, e.g. 「テーマ:」); unified. |
| `FileChangeSync_NewPathLabel.Text` | 変更後： | 変更後: | Colon unified to half-width. |
| ⚠ `Duplicate_FileCountSuffix.Text` |  件 ·  |  件・ | Japanese separator is 中黒 ・ (as in Statistics_Summary 「全 {0} 件・{1}」), not the Latin middle dot ·. Rendered as "3 件・12 MB". |
| `Viewer_ContextRecreateThumbnail` | サムネイルを再生成 | サムネイルを再生成... | Opens the thumbnail picker / bulk regeneration window, which needs further input; add ellipsis per Windows convention. |
| `Viewer_SearchingTitle.Text` | 検索中… | 検索中... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `StatusBar_Searching` | 検索中… | 検索中... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `StatusBar_SearchingItemCountFormat` | {0} 件（検索中…） | {0} 件（検索中...） | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `Duplicate_Detecting.Text` | 検出中… | 検出中... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `WebViewerWeb_Loading` | 読み込み中… | 読み込み中... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `WebViewerWindow_ImportCertificateButton.Content` | 読み込む… | 読み込む... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `WebViewer_Status_Starting` | 開始しています… | 開始しています... | Ellipsis consistency: the file uses ASCII "..." (31) far more than "…" (9), matching Microsoft Japanese UI style. |
| `Feedback_ContactTextBox.PlaceholderText` | メールアドレスやX(Twitter)/GitHubアカウントなど | メールアドレス、X（Twitter）や GitHub のアカウントなど | Full-width parentheses inside Japanese text, spaces around Latin words, and a natural list ("X（Twitter）や GitHub のアカウント"). |
| ⚠ `Viewer_ContextDefaultSuffix` |  (既定) | （既定） | Parentheses with Japanese content use full-width （） elsewhere ("説明（任意）", "表示間隔（秒）"); the leading half-width space is then unnecessary ("VLC（既定）"). |
| `FilterCreator_Rate_SetZero.Content` | 0 (未評価) | 0（未評価） | Full-width parentheses for Japanese content, per file majority. |
| `FilterCreator_Duration_MinPlaceholder.PlaceholderText` | 最小 (例: 1:00) | 最小（例: 1:00） | Full-width parentheses for Japanese content, per file majority ("アルバムパス（任意。例: 旅行/2024）"). |
| `FilterCreator_Duration_MaxPlaceholder.PlaceholderText` | 最大 (例: 10:00) | 最大（例: 10:00） | Full-width parentheses for Japanese content, per file majority. |
| `Group_Resolution_Tiny` | 極小 (480p 未満) | 極小（480p 未満） | Full-width parentheses for Japanese content, per file majority. |
| `ExecConfig_ToolName.PlaceholderText` (UI) | ツール名 (例: VLC) | ツール名（例: VLC） | Full-width parentheses for Japanese content. Keep identical to the [Main] key of the same name (half A). |
| `ArchiveBulkThumbnailConfig_EntryIndex.Header` (UI) | エントリ番号 (1 始まり) | エントリ番号（1 始まり） | Full-width parentheses for Japanese content, per file majority. |
| `FolderGroupBulkThumbnailConfig_ItemIndex.Header` (UI) | アイテム番号 (1 始まり) | アイテム番号（1 始まり） | Full-width parentheses for Japanese content, per file majority. |
| `PdfBulkThumbnailConfig_PageNumber.Header` (UI) | ページ番号 (1 始まり) | ページ番号（1 始まり） | Full-width parentheses for Japanese content, per file majority. |
| `VideoBulkThumbnailConfig_Seconds.Header` (UI) | 位置 (秒) | 位置（秒） | Full-width parentheses for Japanese content (cf. "シャッター速度（秒）", "表示間隔（秒）"). |
| `FilterCreator_Rate_Description` | 星評価（0〜5）の比較条件で絞り込みます。 | 星評価（0～5）の比較条件で絞り込みます。 | Wave dash consistency: the file uses U+FF5E ～ (43) vs U+301C 〜 (2). |
| `LogConsole_CopyFailed` | クリップボードにコピーできませんでした。少し待ってからもう一度お試しください | クリップボードにコピーできませんでした。少し待ってからもう一度お試しください。 | Two-sentence message: the first ends with 。 but the last does not. |
| `StatusBar_LogErrors_ToolTipFormat` | エラーが {0} 件記録されています。クリックするとログコンソールを開きます | エラーが {0} 件記録されています。クリックするとログコンソールを開きます。 | Two-sentence tooltip: end the last sentence with 。 as in NavMenu_UpdateNotification_ToolTip. |
| `WebViewerWindow_HttpsDescription.Text` | 通信を暗号化します。証明書が必要です | 通信を暗号化します。証明書が必要です。 | Multi-sentence descriptions in this window end with 。 (e.g. ServerSectionDescription); the last sentence lacked it. |
| `Duplicate_FileCountEachSuffix.Text` |  件 · 各  |  件・各  | Half A changed Duplicate_FileCountSuffix from Latin middle dot " · " to Japanese 中黒 "・" (as in Statistics_Summary); the other two strings in the same duplicate window still used " · ", so the window now mixed both separators. Renders "3 件・各 12 MB". |
| `DuplicateDetector_SummaryFormat` | {0} グループ · {1} ファイル · 重複分 {2} | {0} グループ・{1} ファイル・重複分 {2} | Half A changed Duplicate_FileCountSuffix from Latin middle dot " · " to Japanese 中黒 "・" (as in Statistics_Summary); the other two strings in the same duplicate window still used " · ", so the window now mixed both separators. |

</details>

<details><summary>敬体・呼びかけの不統一（3 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Feedback_SubmitError_Message` | フィードバックの送信に失敗しました。ネットワーク接続をご確認のうえ、時間をおいて再度お試しください。 | フィードバックの送信に失敗しました。ネットワーク接続を確認して、しばらくしてからもう一度お試しください。 | Unify retry phrasing ("しばらくしてからもう一度お試しください") and drop "ご確認のうえ"; the rest of the app says "確認してください". |
| `UpdateNotification_Status_FailedNetwork` | アップデートをダウンロードできませんでした。ネットワーク接続をご確認のうえ再度お試しいただくか、ダウンロードページから手動で更新してください。 | アップデートをダウンロードできませんでした。ネットワーク接続を確認してもう一度お試しいただくか、ダウンロードページから手動で更新してください。 | Drop "ご確認のうえ" and "再度" for the plain style used elsewhere ("確認してください", "もう一度"). |
| `About_UpdateStatus_Failed` | アップデートの確認に失敗しました。ネットワーク接続をご確認ください。 | アップデートの確認に失敗しました。ネットワーク接続を確認してください。 | "ご確認ください" -> "確認してください" to match the rest of the app. |

</details>

<details><summary>文法（25 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `About_Description` | Windows向けのメディア管理アプリケーション（画像、動画、PDF、アーカイブファイルなどを一元管理）。 | Windows 向けのメディア管理アプリケーション（画像、動画、PDF、アーカイブファイルなどを一元管理）。 | Space between Latin word and Japanese per file majority (e.g. "MediaDeck について"). |
| `AppDescription` | Windows向けのメディア管理アプリケーション（画像、動画、PDF、アーカイブファイルなどを一元管理）。 | Windows 向けのメディア管理アプリケーション（画像、動画、PDF、アーカイブファイルなどを一元管理）。 | Same text as About_Description; space between Latin word and Japanese per file majority. |
| `SearchConfigPage_CountSettingsDescription.Text` | UIへのファイル読み込み時のバッチ処理件数を設定します。 | UI へのファイル読み込み時のバッチ処理件数を設定します。 | Space between Latin and Japanese per file majority. |
| `SearchConfigPage_InitialLoadCountDesc.Text` | 初回のUI反映時に読み込むアイテム数 | 初回の UI 反映時に読み込むアイテム数 | Space between Latin and Japanese per file majority. |
| `ExecConfig_InternalDescription.Text` | MediaDeckのライブラリ画面でこのフォルダを開きます。 | MediaDeck のライブラリ画面でこのフォルダを開きます。 | Space between Latin and Japanese per file majority. The [UI] copy of this key (B half) should get the same change. |
| `Config_Ui_Description` | タブの操作や表示など、UIに関する設定を行います | タブの操作や表示など、UI に関する設定を行います | Space between Latin and Japanese per file majority. |
| `ThumbnailConfigPage_LargeThumbnailSizeDesc.Text` | 作成される大きいサムネイルの長辺上限サイズ（PDFの場合は生成サイズ）を指定します。変更は今後作成されるサムネイルに適用されます。 | 作成される大きいサムネイルの長辺上限サイズ（PDF の場合は生成サイズ）を指定します。変更は今後作成されるサムネイルに適用されます。 | Space between Latin and Japanese per file majority. |
| `TabViewModel_OtherTabsFormat` | {0}、他{1}個のタブ | {0}、他 {1} 個のタブ | Spaces around the number placeholder per file majority ("{0} 個のタブ" elsewhere). |
| `Viewer_ContextRemoveFileSingle` | ファイルをMediaDeckデータベースから削除しますか？ | このファイルを MediaDeck のデータベースから削除しますか？ | Add space around MediaDeck per file convention, use natural "MediaDeck のデータベース", and "このファイル" to match Viewer_RecycleFileDialog_TitleSingle. |
| `Viewer_ContextRemoveFileMultiple` | {0}件のファイルをMediaDeckデータベースから削除しますか？ | {0} 件のファイルを MediaDeck のデータベースから削除しますか？ | Spacing per file convention ("{0} 件", "MediaDeck の") as in FilesManager_RemovedMultiple etc. |
| `Viewer_RecycleFileDialog_TitleMultiple` | {0}件のファイルをごみ箱へ移動しますか？ | {0} 件のファイルをごみ箱へ移動しますか？ | Spacing: other count messages use "{0} 件" (e.g. FileRecycler_MovedToRecycleBin). |
| `Common_AndMoreCount` | 他{0}件 | 他 {0} 件 | Spacing: numbers are separated by a half-width space elsewhere ("残り {0} 件"). |
| `Feedback_IncludeLogsCheckBox.Content` | 直近のログを添付する（最大100行） | 直近のログを添付する（最大 100 行） | Spacing between number and Japanese per file convention ("上位 30", "1 分ほど"). |
| `SortManager_MoveUp.ToolTipService.ToolTip` | 優先順位を1つ上げる | 優先順位を 1 つ上げる | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `SortManager_MoveDown.ToolTipService.ToolTip` | 優先順位を1つ下げる | 優先順位を 1 つ下げる | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `SortManager_MoveConditionUp.ToolTipService.ToolTip` | 表示順を1つ上へ移動 | 表示順を 1 つ上へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `SortManager_MoveConditionDown.ToolTipService.ToolTip` | 表示順を1つ下へ移動 | 表示順を 1 つ下へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `FilterManager_MoveConditionUp.ToolTipService.ToolTip` | 表示順を1つ上へ移動 | 表示順を 1 つ上へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `FilterManager_MoveConditionDown.ToolTipService.ToolTip` | 表示順を1つ下へ移動 | 表示順を 1 つ下へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `GroupManager_MoveUp.ToolTipService.ToolTip` | 表示順を1つ上へ移動 | 表示順を 1 つ上へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `GroupManager_MoveDown.ToolTipService.ToolTip` | 表示順を1つ下へ移動 | 表示順を 1 つ下へ移動 | Spacing between number and Japanese per file convention ("1 分", "1 コマ"). / Spacing: "1 つ" was introduced with a space after the number but none before it ("を1 つ"); the file convention puts half-width spaces on both sides of numbers next to Japanese ("全 {0} 件", "10 秒戻す"). |
| `Feedback_IncludeEnvironmentCheckBox.Content` | 環境情報を添付する（アプリバージョン、OS等） | 環境情報を添付する（アプリのバージョン、OS など） | Space between "OS" and Japanese per file convention; "など" reads more naturally than "等" in UI text; "アプリのバージョン". |
| `ExecConfig_InternalDescription.Text` (UI) | MediaDeckのライブラリ画面でこのフォルダを開きます。 | MediaDeck のライブラリ画面でこのフォルダを開きます。 | Space between MediaDeck and Japanese per file convention. (Same fix needed for [Main] counterpart in half A.) |
| `Feedback_HeaderDescription.Text` | 不具合の報告や機能のご要望、ご意見をお送りください。送信いただいた内容は今後の開発・改善の参考にさせていただきます。 | 不具合の報告や機能のご要望、ご意見をお送りください。お送りいただいた内容は、今後の開発・改善の参考にさせていただきます。 | "送信いただいた" is not a correct honorific form (should be ご送信/お送りいただいた); reuse "お送り" from the first sentence. |
| `Viewer_ContextOpenWithFormat` | {0}で開く | {0} で開く | {0} is the user-defined tool name (example 「VLC」); file convention puts a space between a placeholder/Latin word and Japanese ("{0} 件", "MediaDeck の"), giving "VLC で開く". |

</details>

<details><summary>原文（マスター）の問題（6 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Viewer_AddFolderDialog_Content` | ライブラリに登録されていない場所のため、次のフォルダを追加してスキャンします。⏎⏎{0} | ドロップした項目はライブラリに登録されていない場所にあるため、次のフォルダを追加してスキャンします。⏎⏎{0} | Subject was missing ("場所のため" had nothing to attach to); state that the dropped items are outside the library. Meaning unchanged. |
| `FileChangeFilter_Renamed` | 変更 | 名前変更 | Renamed is shown as just "変更" (changed), which is ambiguous next to 移動/削除/追加. Meaning becomes more specific; translations derived from "変更" (e.g. en "Changed") should be checked. |
| `FileChangeType_Renamed` | 変更 | 名前変更 | Badge must match the filter option (FileChangeFilter_Renamed); "変更" is ambiguous for a rename. |
| `TagManager_DeleteCategoryConfirmation_Content` | カテゴリに含まれるタグは「未設定」に移動します。この操作は元に戻せません。 | カテゴリに含まれるタグは「カテゴリなし」に移動します。この操作は元に戻せません。 | The unassigned category is shown as "カテゴリなし" (TagCategory_Unassigned_Name), not "未設定"; docs/localization.md requires this reference to match. (en "'Unset'" has the same problem.) |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | ファイルの変更監視が追いつきませんでした。最新状態を反映するには、手動でフォルダの再読み込みを実行してください。 | ファイルの変更を監視しきれませんでした。最新の状態を反映するには、「フォルダ管理」でフォルダをスキャンし直してください。 | There is no "再読み込み" command for folders; the available action is scanning in "フォルダ管理" (NavMenu_FolderManager / "このフォルダをスキャン"). Meaning made concrete; confirm a rescan is the intended recovery. |
| `FolderManager_DeleteConfirmation_Title` | このフォルダを削除しますか？この操作は元に戻せません。 | このフォルダの登録を解除しますか？この操作は元に戻せません。 | The command only unregisters the folder (code: "管理対象から外します"); "このフォルダを削除" reads as deleting the folder on disk. Clarify "ライブラリから". |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 2 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | 登録を解除 |
| `PropertyComparisonDialog_Error_CannotParseValue` | 値を {0} として解釈できません。 | 値を解釈できません。入力形式を確認してください。 |

</details>

<details><summary>見つけたが変えなかったもの（28 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `Repository_Header.Text` | "リポジトリ" is developer jargon for the left pane that lists folders, albums and tags; users would expect e.g. ライブラリ. | Product-level naming decision that affects all languages and docs; needs owner decision. |
| `TagManager_RubyInputShort.PlaceholderText` | Alias reading uses ふりがな while the tag reading field next to it uses 読み. | The glossary explicitly lists 読み / ふりがな; NewTagDialog_AliasRubyInput (B) uses the same ふりがな, so it is consistent for alias rows. Left for owner. |
| `ExecConfig_ToolName.PlaceholderText` | Half-width parentheses around Japanese "(例: VLC)" while full-width （） is the file majority. | The (例: …) pattern is used consistently half-width in several keys incl. the [UI] copy and FilterCreator_Duration_*Placeholder in the B half; change all together or not at all. |
| `AlbumRepository_ContextRenameAlbum.Text` | Windows Explorer uses 「名前の変更」 for this command; file uses 「名前を変更」. | Consistent with Viewer_ContextRenameFile (B); both forms are acceptable. |
| `Execution_Help_Path.Text` | "ダブルクォーテーション": Microsoft terminology is 二重引用符. | Common and understood; taste. |
| `Splash_Ready` | "準備完了..." — trailing ellipsis after a completed state is odd (also in en "Ready..."). | Shown only momentarily; minor; would need en change too. |
| `Config_Environment_Theme_Light` | "ライトテーマ"/"ダークテーマ" next to label 「テーマ:」 is slightly redundant (Windows uses ライト／ダーク). | Acceptable; taste. |
| `FilterItem_FolderGroup_Exclude` | "配下外" is a coined term. | Used consistently in the B half (FilterCreator_FolderGroup_Option*); change together if desired. |
| `SearchConfigPage_Description` | "等" should be "など" and these ScanConfigPage_*/SearchConfigPage_*/ExecutionConfigPage_* page name/description keys duplicate the Config_* keys. | Keys are unused in code (dead resources); not worth editing. |
| `TagRepository_SortOrder_Count` | Tag usage is 使用数 here and in the tag tooltip but 使用回数 in Statistics_TagHeader. | Arguably different nuance (count of items vs times); low impact. |
| `SortManager_* (B: ConditionSettingsHeader, DeleteConditionButton, NoSortItemsSummary, EmptyConditionsTitle, CreateFirstCondition, SelectConditionMessage, EmptySortItemsMessage)` | Terminology split: main UI says 並べ替え (Sort_Header, Sort_CompactLabel, 並べ替えの設定...) but the window it opens says ソート管理/ソート条件/ソート項目. Microsoft term is 並べ替え. | Spans both halves (SortManager_WindowTitle etc. are in half A); needs a coordinated glossary decision (e.g. ソート条件->並べ替え条件, ソート項目->並べ替え項目, ソート管理->並べ替えの管理) applied to all keys at once. |
| `FilterCreator_MediaType_ShortTitle / FilterCreator_MediaType_Description / GroupKey_MediaType / WebViewerWeb_TypeLabel / [UI] *BulkThumbnailConfig (メディアタイプ)` | Same concept written メディアタイプ / メディア種別 / メディアの種類 / 種別 across the file (Microsoft-style would be メディアの種類). | File-wide change across both halves; needs one glossary decision. Each phrasing is understandable. |
| `GroupKey_ModifiedTime / Duplicate_ModifiedTime.Text` | B uses 更新日時 (Windows Explorer term), but half A has Details_Property_ModifiedTime and SearchProperty_ModifiedTime = 編集日時 while Sort keys use 更新日時. | B is already correct; the A-half keys should change to 更新日時. |
| `[Main] counterparts in half A` | For consistency with changes here, half A needs: ExecConfig_ToolName.PlaceholderText -> ツール名（例: VLC）; ExecConfig_InternalDescription.Text -> MediaDeck のライブラリ画面でこのフォルダを開きます。; TagCategory_Unassigned_Detail カテゴリー -> カテゴリ; NavMenu_SyncNotificationFormat ({0}件) -> ({0} 件); FilterCreator_FolderGroup_Include/Exclude and FilterItem_FolderGroup_* 配下/配下外 -> 内/外; RenameFileDialog_Error_Failed ほかのアプリ -> 他のアプリ; MetadataComparisonDialog_Loading* … -> ...; About_Description/AppDescription Windows向け -> Windows 向け. | Outside my half; listed so the A-half reviewer/merger keeps the two halves consistent. |
| `Group_FileSize_* / WebViewerWindow_CertificateValidityFormat` | Spaces around ～ ("100 KB ～ 1 MB", "{0} ～ {1}"). | Kept: these join Latin units/dates where the spaces aid legibility; only the all-Japanese duration groups were compacted. |
| `Feedback_RefreshLogsButton.Text` | Microsoft standard for Refresh is 最新の情報に更新; here 再読み込み. | Button re-reads the recent logs; 再読み込み is accurate and short. Acceptable either way. |
| `About_UpdateStatus_NotSupported / FilterCreator_Exists_Description` | Use 等 (開発ビルド等, リンク切れ等); Microsoft style prefers など. | Taste-level; file uses 等 in several places. Only changed where a spacing fix was needed anyway (Feedback_IncludeEnvironmentCheckBox). |
| `Viewer_ContextRemoveFile` | データベースから削除 is developer-centric; ライブラリから削除 would be friendlier. | Consistent with the confirmation dialogs that say MediaDeck のデータベース; changing needs a product decision. |
| `ArchiveBulkThumbnailConfig_EntryIndexHint / FolderGroupBulkThumbnailConfig_ItemIndexHint / PdfBulkThumbnailConfig_PageNumberHint` | "1 始まり" is programmer jargon. | Understandable to the target audience; alternative ("1 から数えた番号") is longer. Left. |
| `DuplicateDetector_SummaryFormat` | "{1} ファイル" and the Latin middle dot "·". | Consistent within the duplicate window (Duplicate_FileCountSuffix uses " 件 · "); acceptable. |
| `PropertyComparisonDialog_Error_CannotParseValue` | {0} is filled with a CLR type name (e.g. Int32), so the message shows a raw type name. | Needs a code change (see code_issues). |
| `Shutdown_Message.Text` | 終了処理中... vs Splash 起動しています... | Both natural; left. |
| `Sort_Settings.ToolTipService.ToolTip / Sort_OpenSettingsMenu / SortManager_WindowTitle (and Filter_*/Group_* counterparts)` | The command that opens the window says 「並べ替え設定」/「並べ替えの設定...」 while the window title says 「並べ替えの管理」 (same pattern for フィルター and グループ化: 設定 vs 管理). No ソート remains anywhere. | The 設定/管理 split is identical for all three windows and mirrors the English source (Sort settings... -> Sort Manager); unifying it would change 9 keys in every language. Left for an owner decision. |
| `Group_Duration_* / FilterCreator_Duration_Preset*` | Range labels write numbers and units without a space ("1～10分", "30分～1時間"), while sentences use "10 秒戻す", "1 分ほど", "6 時間ごと". | Half B deliberately kept the compact form for these short range labels/chips; consistent within that family. Not reversed. |
| `AlbumRepository_ContextDeleteAlbum.Text` | 「アルバムを削除...」 has an ellipsis although it only opens a confirmation, while 「データベースから削除」 and 「ごみ箱へ移動」 (also confirmed) have none. Windows convention: no ellipsis for a plain confirmation. | Other languages copy the master's ellipsis use; change together with en if desired. Low impact. |
| `LogConsole_CopyFailed` | 「少し待ってからもう一度お試しください」 vs half B's standard 「しばらくしてからもう一度お試しください」. | Clipboard contention is short; 少し待って is accurate and natural. Left. |
| `UpdateNotification_Status_Failed / _FailedNetwork / UpdateResult_NotAppliedFormat` | Use 「もう一度お試しいただくか、…」 rather than the plain 「お試しください」 chosen by half B. | These are "try again OR update manually" sentences, where お試しいただくか is the natural connective form of the same register. Not an inconsistency. |
| `SearchProperty_FilePath / SearchProperty_DirectoryPath` | 「ファイルのパス」 here vs 「ファイルパス」 in Sort/Details/Filter keys. | Parallel pair with 「フォルダのパス」 in the same property list; both forms are natural. Taste. |

</details>

## 英語 (`en`)

修正 409 件（うちネイティブ確認推奨 12 件、⚠ 印）。

<details><summary>誤訳・文脈違い（11 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Details_DeleteTag.Text` | Delete | Remove tag | Menu item calls RemoveTagMenuItem_Click (removes the tag from the selected items); "Delete" suggests deleting the tag itself |
| `Details_TagToolTip_AssignedCountFormat` | Selected: {0} / {1} items | Assigned to {0} of {1} selected items | Code passes AssignedCount and TargetFileCount (only when >1 selected); "Selected: {0} / {1} items" misstates what {0} counts |
| `TagManager_ParentCategory.Text` | Parent Category | Category | 所属カテゴリ is the category the tag belongs to; "Parent Category" collides with the separate "Parent tag" concept. NewTagDialog uses "Category" |
| `FileChangeSync_DiscardItemButton.Content` | Discard | Ignore | 無視 = ignore the change (don't apply it to the library); "Discard" can be read as discarding the file |
| `FileChangeSync_DiscardAllButton.Content` | Discard All Shown | Ignore all shown | Consistent with "Ignore"; sentence case |
| `About_UpdateStatus_FailedRateLimited` | Too many update checks were sent to GitHub. Please try again later. | Could not check for updates because too many requests were sent to GitHub. Try again later. | Current text omits the actual result (update check failed) and implies the user sent too many checks; ja: too many GitHub requests, so the check failed / Remove "please" for consistency with the other error messages. |
| `FilterCreator_Tag_Placeholder.PlaceholderText` | Enter tag name (supports aliases)... | Enter tag name (readings and aliases also work)... | ja says the tag can also be found by its reading (読み仮名) and alias; en dropped "reading" (term used in NewTagDialog_RubyLabel "Reading") |
| `ThumbnailPicker_ErrorInfoBar.Title` | Thumbnail error | Could not create thumbnail | ja サムネイルを作成できませんでした; "Thumbnail error" loses what failed and differs from sibling titles (NewTag/Duplicate) |
| `WebViewerWindow_RegenerateDescription.Text` | All connected devices are signed out. The QR code and PIN are also reissued each time the app restarts. | Reissuing signs out all connected devices. The QR code and PIN are also reissued each time the app restarts. | ja 再発行すると…; the condition is missing, so it reads as if devices are already signed out |
| `ExecConfig_Args.ToolTipService.ToolTip` (UI) | Startup arguments. If left empty, "{path}" (full file path) is passed automatically. | Optional startup arguments. If left empty, "{path}" (the full file path) is passed automatically. | ja says the field is optional (オプション); "Startup arguments" is a calque of 起動引数 — the standard term is command-line arguments / Same ja as the Main key; the settings page help calls them "startup arguments" (Execution_Help_*), so the tooltip should not switch to "Command-line arguments". |
| `WebViewerWeb_LoginDescription` | Enter the 6-digit PIN shown in MediaDeck settings (Web viewer) on your PC. | Enter the 6-digit PIN shown in the "Web viewer" window of MediaDeck on your PC. | The PIN is shown in the Web viewer window (ja 「Web ビューア」ウィンドウ), not in MediaDeck settings; quote the window label as other references to sentence-case labels. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（34 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Common_ShowInExplorer.ToolTipService.ToolTip` | Show in Explorer | Show in File Explorer | Windows product name is "File Explorer" |
| `Statistics_Refresh.ToolTipService.ToolTip` | Recount | Refresh | "Recount" is unusual for a reload icon button; Windows uses "Refresh" |
| `Statistics_Refresh.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | Recount | Refresh | Keep identical to the tooltip; Windows term "Refresh" |
| `FolderRepository_IncludeSubDirectories.Content` | Include Subdirectories | Include subfolders | Windows says "folder", not "directory"; search tokens already say "subfolders"; sentence case |
| `FolderRepository_EmptyNoFoldersTitle.Text` | No folders registered | No folders added | Avoid "registered" calque for adding to the library (glossary allows "Add") |
| `FolderRepository_EmptyNoMediaDescription.Text` | Scan your registered folders in Folder Manager. | Scan your library folders in Folder Manager. | "library folders" is the term used elsewhere (Viewer_AddFolderDialog_Content); avoid "registered" |
| `Sort_ModifiedTime` | Modified Time | Date modified | Windows File Explorer column name is "Date modified" |
| `Details_Property_CreationTime` | Creation Time | Date created | Windows File Explorer property name |
| `Details_Property_ModifiedTime` | Modified Time | Date modified | Windows File Explorer property name |
| `Details_Property_LastAccessTime` | Last Access Time | Date accessed | Windows File Explorer property name |
| `Details_Property_RegisteredTime` | Registered Time | Date added | Date the file was added to the library; "Registered Time" is a calque (glossary: Register / Add) |
| `Search_AddTokens.PlaceholderText` | Add search tokens... | Add search conditions... | "tokens" is developer jargon; the rest of the UI says "search conditions" |
| `Viewer_ColumnCreationTime.Text` | Creation Time | Date created | Explorer column name; consistent with Details_Property_CreationTime |
| `TagManager_Detail.Text` | Detail | Description | Free-text field for a tag; "Detail" is a calque of 詳細. NewTagDialog/TagCategoryEditDialog call the same field "Description" |
| `FolderManager_RegisteredFolders.Text` | Registered Folders | Library folders | Avoid "registered" calque; "library folders" is the term used elsewhere; sentence case |
| `Config_Environment_Theme_Default` | Follow System Settings | Use system setting | Windows 11 theme option wording; sentence case |
| `Config_Environment_Theme_Light` | Light Theme | Light | Windows 11 theme options are "Light" / "Dark" (the label already says "Theme:") |
| `Config_Environment_Theme_Dark` | Dark Theme | Dark | Windows 11 theme options are "Light" / "Dark" |
| `SortItemKey_CreationTime` | Creation Time | Date created | Explorer term; consistent with other date names |
| `SortItemKey_ModifiedTime` | Modified Time | Date modified | Explorer term |
| `SortItemKey_LastAccessTime` | Last Access Time | Date accessed | Explorer term |
| `SortItemKey_RegisteredTime` | Registered Time | Date added | Consistent date naming; avoid "Registered" calque |
| `SortItemKey_Rate` | Rate | Rating | Glossary term is "Rating"; "Rate" is a verb/speed |
| `FilterCreator_Rate_Title` | Rate Filter | Rating filter | Glossary "Rating"; sentence case |
| `BackgroundTask_RegisterFiles` | Register files | Add files | Avoid "Register" for adding files to the library (glossary: Register / Add) |
| `Viewer_ContextOpenFolder` | Open Folder | Open file location | Command calls ShowInExplorer (opens the containing folder with the item selected); Windows term is "Open file location". "Open Folder" is also Title Case and ambiguous for folder-group items |
| `NavMenu_UpdateNotification_ToolTip` | A new version is available. Click to view details. | A new version is available. Select to view details. | Microsoft style: use "select", not "click" (input-agnostic) |
| `NavMenu_UpdateNotification_ToolTipFormat` | A new version (v{0}) is available. Click to view details. | A new version (v{0}) is available. Select to view details. | Microsoft style: use "select", not "click" |
| `SortManager_ToggleItemDirection.ToolTipService.ToolTip` | Click to toggle ascending/descending | Switch between ascending and descending | Avoid "click" (Microsoft style); "toggle ascending/descending" is terse jargon |
| `GroupKey_CreationTime` | Creation Time | Date created | Windows File Explorer column name is "Date created" (sentence case). Apply the same to SortItemKey_/Details_Property_/Viewer_Column* in part A |
| `GroupKey_ModifiedTime` | Modified Time | Date modified | Windows File Explorer column name is "Date modified" |
| `GroupKey_RegisteredTime` | Registered Time | Date added | 登録日時 = when the file was added to the library; glossary Register = Add; parallels Windows "Date added" |
| `StatusBar_LogErrors_ToolTipFormat` | {0} errors were logged. Click to open the log console | Errors logged: {0}. Select to open the log console. | Use "select", not "click"; full sentences take a period / "1 errors were logged" for a count of 1; label-colon-number form works for any count. |
| `WebViewerWeb_SortDefault` | Registered Time | Date added | Same concept as GroupKey_RegisteredTime (登録日時); Title Case |

</details>

<details><summary>言語内の不統一・参照先との食い違い（37 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `NavMenu_About.Text` | About | About MediaDeck | Glossary term and window title are "About MediaDeck"; ja menu item also names the app |
| `ExecutionConfigPage_Name` | Execution programs | External programs | "Execution programs" is a calque; the page header and Config_Execution_Name say "External programs" |
| `SearchProperty_CreationTime` | Created | Date created | Same list mixes "Created", "Modified", "Date taken"; use Explorer terms consistently |
| `SearchProperty_ModifiedTime` | Modified | Date modified | Consistent with Explorer term and other date properties |
| `SearchProperty_LastAccessTime` | Last accessed | Date accessed | Consistent with Explorer term and other date properties |
| `SearchProperty_RegisteredTime` | Registered | Date added | Consistent date property naming; avoid "Registered" calque |
| `NewAlbumDialog_NamePlaceholder.PlaceholderText` | e.g. Travel | e.g. Hawaii | docs/localization.md: name example must not repeat the path example ("Travel/2024"); ja uses a destination name (北海道) |
| `RenameAlbumDialog_NamePlaceholder.PlaceholderText` | e.g. Travel | e.g. Hawaii | docs/localization.md: name example must not repeat the path example ("Travel/2024") |
| `PropertyComparisonDialog.Title` | Property Comparison Condition | Property search condition | Title Case; parallel with MetadataComparisonDialog.Title ("Metadata search condition") |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | e.g., 600, 10:00, 10m, 1h30m | e.g. 600, 10:00, 10m, 1h30m | Other placeholders use "e.g." without a comma (18 vs 3) |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | e.g., 1/250, 0.5, 2 | e.g. 1/250, 0.5, 2 | Other placeholders use "e.g." without a comma |
| `DuplicateDetector_WindowTitle` | Duplicate File Detector | Duplicate File Finder | Menu item that opens this window says "Duplicate File Finder"; same tool must have one name |
| `TagManager_DetailInput.PlaceholderText` | Enter detail | Enter description | Matches the renamed label "Description" / Same placeholder as the other tag/category description boxes (NewTagDialog_DescriptionInput, TagCategoryEditDialog_DetailInput: "Enter description"). |
| `TagManager_Ruby.Text` | Ruby | Reading | NewTagDialog_RubyLabel says "Reading"; "Ruby" means nothing to most English users (glossary allows Ruby / Reading) |
| `TagManager_RubyInput.PlaceholderText` | Enter ruby | Enter reading | Matches NewTagDialog_RubyInput |
| `TagManager_RubyInputShort.PlaceholderText` | Ruby | Reading | Same concept as TagManager_Ruby / NewTagDialog_RubyLabel |
| `EnvironmentConfigPage_SectionDescription.Text` | Select the application theme and system backdrop | Select the app theme and background effect | The control below is labeled "Background effect", not "system backdrop" (developer term) |
| `FileChangeFilter_Renamed` | Changed | Renamed | docs/localization.md: must match the card badge FileChangeType_Renamed ("Renamed") shown in the same window |
| `FilterCreator_Duration_Title` | Duration | Duration filter | Every other filter title ends in "filter" (ja source is also inconsistent here) |
| `BulkThumbnailRegeneration_HeaderTitle.Text` | Bulk Thumbnail Regeneration | Regenerate thumbnails | Same as window title |
| `Viewer_ContextRecreateThumbnail` | Recreate Thumbnail | Regenerate thumbnail | ja 再生成; the rest of the app says "Regenerate"/"regeneration" (BulkThumbnailRegeneration_*). Also sentence case |
| `FolderManager_AlreadyAdded_Message` | This folder is already registered.⏎{0} | The following folder has already been added.⏎{0} | ja 次のフォルダー… ; "This folder" does not introduce the path on the next line, and title says "added" while body says "registered" (glossary: Register = Add) |
| `TagManager_DeleteCategoryConfirmation_Content` | Tags in this category will be moved to 'Unset'. This action cannot be undone. | Tags in this category will be moved to "No category". This action cannot be undone. | Must match the actual name of the unassigned category (TagCategory_Unassigned_Name = "No category"); "Unset" never appears in the UI. Also use double quotes like the rest of the file |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | File change monitoring could not keep up. Please manually reload folders to reflect the latest changes. | File change monitoring could not keep up. To reflect the latest changes, rescan your folders manually. | The app has no "reload folders" command; the manual action is labeled Scan (FolderManager_ScanAll / ScanThisFolder) |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | Don't notify me about this version again. You can still update from About. | Don't notify me about this version again. You can still update from About MediaDeck. | ja バージョン情報の画面 = the About window, whose title is "About MediaDeck" (glossary); bare "About" reads as a fragment |
| `SortManager_EmptyConditionsDescription.Text` | Create reusable sort presets to quickly organize your media. | Save sort combinations you use often as sort conditions, and switch between them quickly. | "sort presets" is not used anywhere else; the UI calls them sort conditions (SortManager_SortConditionsTitle). Also "organize your media" is not in ja |
| ⚠ `Group_OpenSettingsMenu` | Group settings... | Grouping settings... | Match Group_Settings tooltip; "Group settings" reads as settings of one group |
| `NewTagDialog_AliasRubyInput.PlaceholderText` | Ruby | Reading | Same dialog labels the tag reading "Reading" (NewTagDialog_RubyLabel); "Ruby" is typographic jargon English users will not understand |
| ⚠ `Duplicate_IntroMessage.Text` | Choose a comparison method and select Start Detection. "First 1 MB" is faster but may occasionally group different files. | Choose a comparison method and select "Start detection". "First 1 MB" is faster but may occasionally group different files. | Button reference must match the button label once Duplicate_StartDetection is sentence-cased ("Start detection"); keep in step with part A / Quote the referenced button label like other messages ("Refresh", "Add", "Browse for image...") and the option name in the same sentence. |
| `ThumbnailPicker_Recreate.Text` (UI) | Recreate | Regenerate | ja 再生成; app-wide term is "Regenerate" (BulkThumbnailRegeneration_Execute) |
| `ThumbnailPicker_VideoPreviewHint.Text` (UI) | Seek to a frame and click Recreate (, . = 1 frame, Shift+←/→ = 1 s) | Seek to a frame and select "Regenerate" (, . = 1 frame, Shift+←/→ = 1 sec) | Must match the renamed button (ThumbnailPicker_Recreate → Regenerate); use "select" not "click" / Quote the referenced "Regenerate" button label; use the unit abbreviation "sec" used elsewhere in the app (Slideshow, video thumbnail settings) instead of "s". |
| `ThumbnailPicker_UnknownNotice.Text` (UI) | Automatic thumbnail generation is not supported for this file type. Use "Browse Image..." to select a custom image. | Automatic thumbnail generation is not supported for this file type. Use "Browse for image..." to select a custom image. | Must match the button label ThumbnailPicker_Browse |
| `Duplicate_ModifiedTime.Text` | Modified | Date modified | Same date field name as everywhere else (Sort, Details, Group, Search: "Date modified"); label row in the duplicate file card. |
| `TagManager_NoTagSelected.Text` | Select a tag, or choose Add to create a new one. | Select a tag, or select "Add" to create a new one. | Quote the referenced "Add" button and use "select" for UI elements, matching FolderManager_EmptyFoldersMessage (Select "Add" to add...). |
| `MetadataComparisonDialog_ExposureTimeValue.Header` | Shutter speed (sec) | Shutter speed (seconds) | Other field headers spell the unit out in parentheses ("Position (seconds)", "Interval (seconds)"). |
| `Config_Search_Description` | Settings for search and data loading performance | Configure search and data loading performance | Shown in the settings list next to other descriptions that all start with "Configure ..."; ja 検索やデータ読み込みのパフォーマンスを設定します. |
| `Details_ReadError_OpenFolder.Content` | Open folder | Open file location | The button runs the same Show-in-Explorer command as the context menu item Viewer_ContextOpenFolder (same ja フォルダを開く), which reads "Open file location". |

</details>

<details><summary>不自然・直訳調の表現（90 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Common_ReRun.ToolTipService.ToolTip` | Re-run | Run again | "Re-run" is hyphenated against Microsoft style; "Run again" is the plain tooltip for a retry icon button |
| `MapViewer_ShowItemsInView.AutomationProperties.Name` | List this area | List items in this area | "List this area" reads as listing the area itself; the button lists the items in it |
| `MapViewer_ShowItemsInViewText.Text` | List this area | List items in this area | Same as button name; the button lists the items in the area |
| `MapViewer_ShowItemsInViewMenu` | List this area | List items in this area | Keep identical to the button label |
| `MapViewer_LocationSetFormat` | Set the location of {0} item(s) | Location set for {0} item(s) | Notification; "Set the location of..." reads as an imperative command, not a completed action |
| `TagRepository_TagButton.ToolTipService.ToolTip` | Click to switch to this tag, Ctrl+click to add it with AND. Drop items here to tag them | Select to switch to this tag. Ctrl+click to add it as an AND condition. Drop items here to tag them. | "add it with AND" is unclear; split run-on into full sentences with periods / Use "Select" for the primary action, as in other tooltips; Ctrl+click stays because it is a mouse-specific modifier action. |
| `NavMenu_SyncNotification_ToolTipFormat` | Unprocessed file changes: {0}. Click to review. | Pending file changes: {0}. Select to review. | "Pending" is the idiomatic word for changes awaiting review; matches FileChangeSync_Header / "Select to ..." is used in the other notification tooltips (update button, log error indicator); avoid mouse-only "Click". |
| `Statistics_Error.Title` | Could not count | Could not calculate statistics | "Could not count" is unidiomatic and lacks an object / All other error titles use "Could not ..." (Could not send feedback, Could not move files, Could not load file). |
| `Statistics_Error.Message` | Please try Recount again later. | Wait a moment, then select "Refresh". | Avoid "Please"; reference the button by its actual label in quotes; "try Recount again" was awkward |
| `Statistics_Hint.Text` | Click an item to replace the current tab's search in the main window with it (use Back to return). | Select an item to replace the search in the current tab of the main window with that condition. Select "Back" to return to the previous search. | Original was hard to parse ("replace ... search ... with it"); split into two clear sentences / Use "Select" (not "Click") for activating UI elements, as in the rest of the file; quote the referenced "Back" button label. |
| ⚠ `Statistics_CleanupHeader.Text` | Organizing | Items to organize | "Organizing" alone is meaningless as a header for counts of untagged/unrated/missing items (ja 整理状況) |
| `About_Description` | A media management application for Windows (centralized management of images, videos, PDFs, archives, etc.). | A media management app for Windows that brings your images, videos, PDFs, archives, and more together in one place. | Nominal calque "(centralized management of ...)" is translationese; Microsoft style prefers "app" |
| `AppDescription` | A media management application for Windows (centralized management of images, videos, PDFs, archives, etc.). | A media management app for Windows that brings your images, videos, PDFs, archives, and more together in one place. | Same text as About_Description; avoid nominal calque, use "app" |
| `ScanConfigPage_TargetExtensionsHeader.Text` | Target Extensions | File extensions to scan | "Target Extensions" is a calque of 対象拡張子 and Title Case |
| `FolderRepository_EmptyNoFoldersDescription.Text` | Add folders to manage in Folder Manager. | Use Folder Manager to add the folders you want to manage. | "Add folders to manage in Folder Manager" is ambiguous (manage in Folder Manager?) |
| `AlbumRepository_SmartAlbumIcon.ToolTipService.ToolTip` | Smart album (searches with its saved conditions each time you open it) | Smart album (runs its saved search each time you open it) | "searches with its saved conditions" is awkward |
| `AlbumRepository_DeleteConfirmation_Content` | This action cannot be undone. The registered media files themselves will not be deleted. | This action cannot be undone. The media files in the album won't be deleted. | "The registered media files themselves" is a calque; clarify which files are kept / Use the same undo warning as the other delete confirmations (tag, category, folder): "This action cannot be undone." |
| `Sort_ToggleDirection.ToolTipService.ToolTip` | Toggle Ascending / Descending | Switch between ascending and descending | Title Case and slash construction; plain phrasing for a toggle tooltip |
| `Search_AddOrRow.ToolTipService.ToolTip` | Add an OR row (conditions in a row are ANDed, rows are ORed) | Add an OR row (conditions within a row are combined with AND; rows are combined with OR) | "ANDed/ORed" is jargon |
| ⚠ `SearchProperty_HealthStatus` | Read status | File read status | "Read status" suggests read/unread; this is whether the file could be read (values Normal / Read error) |
| `ExecConfig_Args.ToolTipService.ToolTip` | Startup arguments. If left empty, "{path}" (full file path) is passed automatically. | Optional startup arguments. If left empty, "{path}" (the full file path) is passed automatically. | ja says the field is optional (オプション); "Startup arguments." alone is a fragment |
| ⚠ `ExecConfig_ExecutionType.Header` | Execution Method | Open with | "Execution Method" is a calque; the choice is whether the folder group opens in an external program or inside MediaDeck |
| `Execution_Help_Intro.Text` | You can use the following placeholders in the startup arguments to dynamically inject file information at runtime. | You can use the following placeholders in the startup arguments to insert file information when the program starts. | "dynamically inject ... at runtime" is developer jargon |
| `RenameAlbumDialog_Error_EmptyName` | Please enter an album name. | Enter an album name. | Avoid "Please"; consistent with RenameFileDialog_Error_Empty ("Enter a file name.") |
| `RenameAlbumDialog_Error_UnderSource` | Cannot move an album under itself. | An album can't be moved into itself or one of its subalbums. | Clearer statement of the rule (ja: can't move under the source album) |
| `RenameAlbumDialog_Error_NotFound` | The target album could not be found. | The album couldn't be found. | "The target album" is a calque of 対象のアルバム |
| `Splash_CleaningUpStates` | Cleaning up application states... | Cleaning up app state... | "application states" (plural) is unidiomatic; Microsoft style prefers "app" |
| `App_StartupError_DatabaseTooNew` | The database was updated by a newer version of MediaDeck and cannot be opened by this version (database version: {0}, supported version: {1}). Please update MediaDeck to the latest version. | The database was updated by a newer version of MediaDeck and can't be opened by this version (database version: {0}, supported version: {1}). Update MediaDeck to the latest version. | Avoid "Please" in instructions; contraction |
| `Duplicate_StartDetection.Content` | Start Detection | Start detection | "Start Detection" is a calque (検出開始) in Title Case; a verb phrase naming the action is the Windows convention for buttons / Duplicate_IntroMessage tells users to select "Start detection" (ja 検出開始); the button label must match the instruction. |
| `TagManager_Category.Text` | Tag Category | Tag categories | Header above the list of categories; sentence case and plural |
| `TagManager_ParentTagHint.Text` | Searching by the parent tag also finds files with this tag. You can also drag a tag onto another tag in the list. | Searching by the parent tag also finds files with this tag. You can also change the parent by dragging a tag onto another tag in the list. | Second sentence omitted the purpose of dragging (付け替え = reassign parent) |
| `FolderManager_SelectFolderMessage.Text` | Please select a folder | Select a folder | Avoid "Please" on a simple prompt |
| `FolderManager_EmptyFoldersMessage.Text` | Please click the "Add" button to add a folder scan setting. | Select "Add" to add a folder to scan. | Avoid "Please click"; Microsoft style uses "Select"; "folder scan setting" is a calque. "Add" matches Common_Add |
| `Config_Thumbnail_Name` | Thumbnail | Thumbnails | Settings page names use plural nouns ("Thumbnails" like "External programs") |
| `ThumbnailConfigPage_ThumbnailSizeDesc.Text` | Specify the long side size of small thumbnails used in list and grid views. Changes apply to newly created thumbnails. | Specify the length of the longer side of small thumbnails used in list and grid views. Changes apply only to newly created thumbnails. | "long side size" is unidiomatic |
| `ThumbnailConfigPage_LargeThumbnailSizeDesc.Text` | Specify the maximum long side size of large thumbnails (or render size for PDFs). Changes apply to newly created thumbnails. | Specify the maximum length of the longer side of large thumbnails (for PDFs, the render size). Changes apply only to newly created thumbnails. | "maximum long side size" is unidiomatic |
| `SortManager_SortDirectionToggle.ToolTipService.ToolTip` | Toggle Ascending/Descending | Switch between ascending and descending | Title Case and slash; same wording as Sort_ToggleDirection |
| `FilterCreator_Exists_Title` | Exists Filter | File existence filter | "Exists Filter" is ungrammatical and Title Case |
| `FilterCreator_Location_Contains_True` | Contains coordinate information | Has coordinates | "Contains coordinate information" is wordy for a choice item |
| `FilterCreator_Location_Contains_False` | Does not contain coordinate information | Has no coordinates | Wordy; parallel with "Has coordinates" |
| `FilterItem_Location_Contains_True` | Contains coordinate information | Has coordinates | Consistent with FilterCreator_Location_Contains_True |
| `FilterItem_Location_Contains_False` | Does not contain coordinate information | Has no coordinates | Consistent with FilterCreator_Location_Contains_False |
| `FilterItem_Location_Range` | Within the range of [{0}] and [{1}] | Within the area from [{0}] to [{1}] | "Within the range of [A] and [B]" mixes "range of" with "between ... and" |
| `FilterItem_Duration_Range` | Duration is {0} - {1} | Duration is between {0} and {1} | Hyphen used as a range in running text |
| ⚠ `BulkThumbnailRegeneration_WindowTitle` | Bulk Thumbnail Regeneration | Regenerate thumbnails | "Bulk Thumbnail Regeneration" is a Title Case noun stack; a short verb phrase is the natural tool window title |
| ⚠ `ThumbnailPicker_WindowTitle` | Thumbnail Picker | Select thumbnail | Title Case; ja サムネイル選択 = select a thumbnail |
| `BulkThumbnailRegeneration_SettingsLockedHint.Text` | Settings cannot be changed while running | Settings can't be changed while regeneration is running | "while running" has no subject |
| ⚠ `FileChangeSync_Title` | File Sync Confirmation | Review file changes | "File Sync Confirmation" is a calque and Title Case; the menu tooltip says "Click to review" |
| `FileChangeSync_Header.Text` | Unprocessed File Changes | Pending file changes | Sentence case; "Pending" is idiomatic (also used in the menu tooltip) |
| `FileChangeSync_Description.Text` | External file moves or deletions were detected. | Files were moved or deleted outside MediaDeck. | "External file moves or deletions were detected" is a nominal calque |
| `FileChangeSync_FilterRadioButtons.Header` | Display Filter | Show | "Display Filter" is a calque in Title Case; RadioButtons header choosing which changes to show |
| `TagManager_DeleteTagConfirmation_Content` | This action cannot be undone. Tagging from associated files will also be removed. | This action cannot be undone. The tag will also be removed from all files it is assigned to. | "Tagging from associated files will also be removed" is a literal calque and unclear |
| `FileChangeMonitor_ApplyError_Title` | Sync Apply Error | Sync error | "Sync Apply Error" is a literal calque of 同期反映エラー and Title Case |
| `Feedback_ErrorInfoBar.Title` | Submission Error | Could not send feedback | "Submission Error" is Title Case and a noun-stack; Windows error titles state what failed |
| `Feedback_ContactTextBox.PlaceholderText` | Email address, X (Twitter), or GitHub username, etc. | Email address, X (Twitter) handle, GitHub username, etc. | "or ..., etc." is redundant; each item should be a noun of the same kind |
| `Feedback_SubmitSuccess_Message` | Your feedback has been sent. Thank you for your contribution. | Your feedback has been sent. Thank you for your help. | "Thank you for your contribution" sounds like a donation; ご協力ありがとうございます = thanks for your help |
| ⚠ `FilterCreator_Exists_ShortTitle` | Exists | File existence | Category name in a list of nouns (Tag, Rating, Resolution...); the verb "Exists" reads oddly as a category label |
| `FilterCreator_Tag_Description` | Filter files that include or exclude the specified tag. | Filter files that have (or do not have) the specified tag. | Files do not "include" tags; ja 付いている（または付いていない） |
| `FilterCreator_FilePath_Placeholder.PlaceholderText` | Enter text in file path... | Enter part of a path or file name... | "Enter text in file path" is unclear; ja パスやファイル名の一部を入力 |
| `FilterCreator_FolderGroup_OptionExclude` | Outside Folder Group | Not in a folder group | Sentence case; "Outside Folder Group" is a literal calque of 配下外 |
| `GroupManager_ListTitle.Text` | Group By Display Order | Display order of grouping options | "Group By Display Order" is a Title Case noun stack; ja グループ化項目の表示順 |
| `Viewer_RemoveFileDialog_Content` | The files themselves are not deleted. Tags, descriptions and other information registered in MediaDeck will be lost. | The files themselves are not deleted. Tags, descriptions, and other information added in MediaDeck will be lost. | "registered in MediaDeck" is a calque of 登録; Microsoft style uses the serial (Oxford) comma |
| `Viewer_RecycleFileDialog_Content` | You can restore the files from the Recycle Bin, but tags, descriptions and other information registered in MediaDeck will be lost. | You can restore the files from the Recycle Bin, but tags, descriptions, and other information added in MediaDeck will be lost. | "registered in MediaDeck" calque; serial comma |
| `FileReadProblem_Unreadable_Single` | Could not read "{0}". Registered with read error status. | Could not read the contents of "{0}", so it was added with a read error. | "Registered with read error status." is a fragment and a calque |
| `FileReadProblem_Unreadable_Multiple` | Could not read {0} files, including "{1}". Registered with read error status. | Could not read the contents of {0} files, including "{1}", so they were added with a read error. | "Registered with read error status." is a fragment and a calque |
| `VideoPlayer_SetPointAWithTime` | Set point A (now {0}) | Set point A (currently {0}) | 現在 here means the current value; "(now {0})" reads as if the point is being set to now |
| `VideoPlayer_SetPointBWithTime` | Set point B (now {0}) | Set point B (currently {0}) | Same as point A |
| `FileReanalyzer_SucceededSingle` | Reanalyzed the file and restored normal status. | The file was reanalyzed and is back to normal. | "restored normal status" is a calque of 正常な状態に復帰 |
| `FileReanalyzer_SucceededMultiple` | Reanalyzed {0} files and restored normal status. | {0} files were reanalyzed and are back to normal. | "restored normal status" calque |
| `UiConfigPage_ShowSortInToolbarLabel.Text` | Show sort in the toolbar | Show sorting in the toolbar | "sort" as a noun here is awkward; parallels "Show grouping" |
| `WebViewerWindow_ConnectStoppedHint.Text` | Start the server to show the QR code and URL for connecting here. | When you start the server, the QR code and URL for connecting appear here. | "to show ... for connecting here" is ambiguous (here modifies connecting) |
| `VideoBulkThumbnailConfig_Description.Text` (UI) | Select the method to specify thumbnail extraction position. | Choose how to specify the position to extract the thumbnail from. | "Select the method to specify thumbnail extraction position" is a literal noun stack, missing article |
| `VideoBulkThumbnailConfig_ModeSeconds.Content` (UI) | Specify seconds from start | Seconds from start | Radio option should be a noun phrase naming the mode; the "Specify" verb is a calque of 指定 |
| `VideoBulkThumbnailConfig_ModePercentage.Content` (UI) | Specify % of total length | Percentage of total length | Radio option noun phrase; "%" as a word is not used in running English |
| `ThumbnailPicker_Browse.Text` (UI) | Browse Image... | Browse for image... | "Browse Image" is Title Case and drops "for"; Windows phrasing is "Browse for ..." |
| `VideoPlayer_SkipBack.ToolTipService.ToolTip` (UI) | Back 10 seconds | Skip back 10 seconds | Standard media-player wording; "Back 10 seconds" is a fragment |
| `VideoPlayer_SkipBack.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (UI) | Back 10 seconds | Skip back 10 seconds | Keep in step with tooltip |
| `VideoPlayer_SkipForward.ToolTipService.ToolTip` (UI) | Forward 10 seconds | Skip forward 10 seconds | Standard media-player wording |
| `VideoPlayer_SkipForward.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (UI) | Forward 10 seconds | Skip forward 10 seconds | Keep in step with tooltip |
| `PropertyComparisonDialog_Error_SelectOperator` | Please select an operator. | Select an operator. | Microsoft style: no "please" in routine instructions; matches the other validation errors ("Enter a whole number.", "Select a date."). |
| `PropertyComparisonDialog_Error_EnterValue` | Please enter a value. | Enter a value. | Microsoft style: no "please" in routine instructions; matches other validation errors. |
| `FileChangeMonitor_ApplyError_Message` | Failed to apply some file changes to the database. If there are conflicting changes (such as deletions), please apply them together or verify the file state. | Failed to apply some file changes to the database. If there are conflicting changes (such as deletions), apply them together or verify the file state. | Remove "please" for consistency with the other error messages (Microsoft style). |
| `Feedback_SubmitError_Message` | Failed to send feedback. Please check your network connection and try again later. | Failed to send feedback. Check your network connection and try again later. | Remove "please" for consistency with the other error messages ("Check that the drive is connected...", "Try again"). |
| `UpdateNotification_Status_Failed` | Failed to install the update. Please try again later, or update manually from the download page. | Failed to install the update. Try again later, or update manually from the download page. | Remove "please" for consistency (Microsoft style); FailedDiskFull already says "Free up some space and try again." |
| `UpdateNotification_Status_FailedNetwork` | Failed to download the update. Please check your network connection and try again, or update manually from the download page. | Failed to download the update. Check your network connection and try again, or update manually from the download page. | Remove "please" for consistency with the sibling update error messages. |
| `UpdateResult_NotAppliedFormat` | The previous update (v{0}) could not be installed. Please try again from the update notification, or update manually from the download page. | The previous update (v{0}) could not be installed. Try again from the update notification, or update manually from the download page. | Remove "please" for consistency with the update error messages. |
| `About_UpdateStatus_Failed` | Failed to check for updates. Please check your network connection. | Failed to check for updates. Check your network connection. | Remove "please" for consistency with the other error messages. |
| `About_UpdateStatus_FailedUnknown` | Failed to check for updates. Please try again later. | Failed to check for updates. Try again later. | Remove "please" for consistency with the other error messages. |
| `Clipboard_CopyFailed_Message` | Could not copy to the clipboard. Another app may be using it. Please try again. | Could not copy to the clipboard. Another app may be using it. Try again. | Remove "please" for consistency with the other error messages. |
| `Clipboard_FileCopyFailed_Message` | The file could not be found or read, or another app may be using the clipboard. Please try again. | The file could not be found or read, or another app may be using the clipboard. Try again. | Remove "please" for consistency with the other error messages. |

</details>

<details><summary>大文字・小文字（167 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Common_OpenFile.ToolTipService.ToolTip` | Open File | Open file | Sentence case per Windows 11 UI guidelines |
| `NavMenu_SyncNotificationFormat` | File Changes ({0}) | File changes ({0}) | Sentence case per Windows 11 UI guidelines |
| `NavMenu_License.Text` | License Information | License information | Sentence case per Windows 11 UI guidelines |
| `NavMenu_Feedback.Text` | Send Feedback | Send feedback | Sentence case per Windows 11 UI guidelines (LogConsole_OpenFeedbackLink already uses "Send feedback") |
| `About_WebSiteLink.Content` | Official Website | Official website | Sentence case per Windows 11 UI guidelines |
| `About_SourceCodeLink.Content` | Source Code (GitHub) | Source code (GitHub) | Sentence case per Windows 11 UI guidelines |
| `About_DataManagementHeader.Text` | Data Management | Data management | Sentence case per Windows 11 UI guidelines |
| `LicenseWindow_Title` | License Information | License information | Sentence case per Windows 11 UI guidelines (window title) |
| `FolderRepository_ShowFolderGroupContents.Content` | Show Folder Group Contents | Show folder group contents | Sentence case per Windows 11 UI guidelines |
| `AlbumRepository_IncludeSubAlbums.Content` | Include Sub Albums | Include subalbums | Sentence case; "subalbums" as one word, matching SearchToken_IncludeSubAlbums |
| `AlbumRepository_CreateAlbum.Text` | Create Album | Create album | Sentence case per Windows 11 UI guidelines |
| `AlbumRepository_ContextCreateAlbum.Text` | Create New Album... | Create new album... | Sentence case per Windows 11 UI guidelines |
| `AlbumRepository_ContextDeleteAlbum.Text` | Delete Album... | Delete album... | Sentence case per Windows 11 UI guidelines |
| `Sort_Settings.ToolTipService.ToolTip` | Sort Settings | Sort settings | Sentence case per Windows 11 UI guidelines |
| `Sort_FilePath` | File Path | File path | Sentence case per Windows 11 UI guidelines |
| `Sort_UsageCount` | Usage Count | Usage count | Sentence case per Windows 11 UI guidelines |
| `Sort_FileSize` | File Size | File size | Sentence case per Windows 11 UI guidelines |
| `Filter_Settings.ToolTipService.ToolTip` | Filter Settings | Filter settings | Sentence case per Windows 11 UI guidelines |
| `Details_UsageCount.Text` | Usage Count | Usage count | Sentence case per Windows 11 UI guidelines |
| `Details_FilePath.Text` | File Path | File path | Sentence case per Windows 11 UI guidelines |
| `Details_CopyTagName.Text` | Copy Tag Name | Copy tag name | Sentence case per Windows 11 UI guidelines |
| `Details_Property_TakenTime` | Date Taken | Date taken | Sentence case per Windows 11 UI guidelines (Explorer: "Date taken") |
| `Details_Property_FileSize` | File Size | File size | Sentence case per Windows 11 UI guidelines |
| `StatusBar_LoadMore.ToolTipService.ToolTip` | Load More | Load more | Sentence case per Windows 11 UI guidelines |
| `Viewer_ColumnFileName.Text` | File Name | File name | Sentence case per Windows 11 UI guidelines |
| `Viewer_LoadMore.Content` | Load More | Load more | Sentence case per Windows 11 UI guidelines |
| `Viewer_LoadMoreText.Text` | Load More | Load more | Sentence case per Windows 11 UI guidelines |
| `Execution_Header.Text` | External Programs | External programs | Sentence case per Windows 11 UI guidelines |
| `Execution_AddProgramButton.Text` | Add Program | Add program | Sentence case per Windows 11 UI guidelines |
| `ExecConfig_ToolName.Header` | Tool Name | Tool name | Sentence case per Windows 11 UI guidelines |
| `ExecConfig_FilePath.Header` | Executable Path | Executable path | Sentence case per Windows 11 UI guidelines |
| `ExecConfig_Args.Header` | Startup Arguments | Startup arguments | Sentence case per Windows 11 UI guidelines |
| `ExecConfig_IsDefault.Header` | Default Tool | Default tool | Sentence case per Windows 11 UI guidelines |
| `Execution_Help_Expander.Header` | Startup Arguments Help | Startup arguments help | Sentence case per Windows 11 UI guidelines |
| `Config_Execution_Name` | External Programs | External programs | Sentence case per Windows 11 UI guidelines |
| `NewAlbumDialog.Title` | Create New Album | Create new album | Sentence case per Windows 11 UI guidelines |
| `NewAlbumDialog_NameLabel.Text` | Album Name (Required) | Album name (required) | Sentence case per Windows 11 UI guidelines |
| `NewAlbumDialog_PathLabel.Text` | Album Path (Optional. e.g. Travel/2024) | Album path (optional, e.g. Travel/2024) | Sentence case; comma instead of a period inside the parenthetical |
| `RenameAlbumDialog.Title` | Rename Album | Rename album | Sentence case per Windows 11 UI guidelines |
| `RenameAlbumDialog_NameLabel.Text` | Album Name (Required) | Album name (required) | Sentence case per Windows 11 UI guidelines |
| `RenameAlbumDialog_PathLabel.Text` | Album Path (Optional. e.g. Travel/2024) | Album path (optional, e.g. Travel/2024) | Sentence case; comma instead of a period inside the parenthetical |
| `TabRenameDialog.Title` | Rename Tab | Rename tab | Sentence case per Windows 11 UI guidelines |
| `TabRenameDialog_Name.Header` | New Tab Name | New tab name | Sentence case per Windows 11 UI guidelines |
| `CloseWindowDialog.Title` | Close Window | Close window | Sentence case per Windows 11 UI guidelines |
| `CloseWindowDialog.PrimaryButtonText` | Move to Another Window | Move to another window | Sentence case per Windows 11 UI guidelines |
| `CloseWindowDialog.SecondaryButtonText` | Close without Moving | Close without moving | Sentence case per Windows 11 UI guidelines |
| `CloseWindowDialog_TargetWindowHeader.Text` | Destination Window: | Destination window: | Sentence case per Windows 11 UI guidelines |
| `Duplicate_Groups.Text` | Duplicate Groups | Duplicate groups | Sentence case per Windows 11 UI guidelines |
| `TagManager_TagName.Text` | Tag Name | Tag name | Sentence case per Windows 11 UI guidelines |
| `TagManager_Aliases.Text` | Tag Aliases | Tag aliases | Sentence case per Windows 11 UI guidelines |
| `TagManager_AddAlias.Text` | Add Alias | Add alias | Sentence case per Windows 11 UI guidelines |
| `TagManager_DeleteTag.Text` | Delete Tag | Delete tag | Sentence case per Windows 11 UI guidelines |
| `FolderManager_ScanAll.Text` | Scan All | Scan all | Sentence case per Windows 11 UI guidelines |
| `FolderManager_FolderSettings.Text` | Folder Settings | Folder settings | Sentence case per Windows 11 UI guidelines |
| `FolderManager_GeneralSettings.Text` | General Settings | General settings | Sentence case per Windows 11 UI guidelines |
| `FolderManager_ScanStatus.Text` | Scan Status | Scan status | Sentence case per Windows 11 UI guidelines |
| `Config_Environment_AccentColor_MutedBlue` | Muted Blue | Muted blue | Sentence case per Windows 11 UI guidelines (color name is not a proper noun) |
| `Config_Environment_AccentColor_SageTeal` | Sage Teal | Sage teal | Sentence case per Windows 11 UI guidelines |
| `Config_Environment_AccentColor_SoftIndigo` | Soft Indigo | Soft indigo | Sentence case per Windows 11 UI guidelines |
| `ThumbnailConfigPage_Header.Text` | Thumbnail Settings | Thumbnail settings | Sentence case per Windows 11 UI guidelines |
| `ThumbnailConfigPage_ThumbnailSize.Text` | Small Thumbnail Creation Size (px) | Small thumbnail size (px) | Sentence case; "Creation Size" is a calque (作成サイズ) |
| `ThumbnailConfigPage_CreateLargeThumbnail.Text` | Create Large Thumbnails (Non-Image Media) | Create large thumbnails (non-image media) | Sentence case per Windows 11 UI guidelines |
| `ThumbnailConfigPage_LargeThumbnailSize.Text` | Large Thumbnail Creation Size (px) | Large thumbnail size (px) | Sentence case; drop calque "Creation" |
| `TabViewModel_NewWindow` | new window | New window | Stand-alone submenu item; must start with a capital letter |
| `TabViewModel_RenameTab` | Rename Tab | Rename tab | Sentence case per Windows 11 UI guidelines |
| `TabViewModel_CloseTab` | Close Tab | Close tab | Sentence case per Windows 11 UI guidelines (TabView_CloseButton already says "Close tab") |
| `SortManager_SortConditionsTitle.Text` | Sort Conditions | Sort conditions | Sentence case per Windows 11 UI guidelines |
| `SortManager_ConditionNameLabel.Text` | Condition Name | Condition name | Sentence case per Windows 11 UI guidelines |
| `SortManager_AddSortItemLabel.Text` | Add Sort Item | Add sort item | Sentence case per Windows 11 UI guidelines |
| `SortManager_ActiveSortItemsLabel.Text` | Active Sort Items | Active sort items | Sentence case per Windows 11 UI guidelines |
| `FilterManager_FilteringConditionsTitle.Text` | Filter Conditions | Filter conditions | Sentence case per Windows 11 UI guidelines |
| `FilterManager_ConditionNameLabel.Text` | Condition Name | Condition name | Sentence case per Windows 11 UI guidelines |
| `FilterManager_AddFilterItemLabel.Text` | Add Filter Item | Add filter item | Sentence case per Windows 11 UI guidelines |
| `FilterManager_ActiveFilterItemsLabel.Text` | Active Filter Items | Active filter items | Sentence case per Windows 11 UI guidelines |
| `SortItemKey_FilePath` | File Path | File path | Sentence case per Windows 11 UI guidelines |
| `SortItemKey_FileSize` | File Size | File size | Sentence case per Windows 11 UI guidelines |
| `SortItemKey_UsageCount` | Usage Count | Usage count | Sentence case per Windows 11 UI guidelines |
| `SortItemKey_TakenTime` | Date Taken | Date taken | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_FilePath_Title` | File Path Filter | File path filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_FolderGroup_Title` | Folder Group Filter | Folder group filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_Location_Title` | Location Filter | Location filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_MediaType_Title` | Media Type Filter | Media type filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_Resolution_Title` | Resolution Filter | Resolution filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_Tag_Title` | Tag Filter | Tag filter | Sentence case per Windows 11 UI guidelines |
| `FilterCreator_Comparison_GreaterThan` | greater than | Greater than | Stand-alone ComboBox item (sentence case); not concatenated into a sentence |
| `FilterCreator_Comparison_GreaterThanOrEqual` | greater than or equal to | Greater than or equal to | Stand-alone ComboBox item |
| `FilterCreator_Comparison_Equal` | equal to | Equal to | Stand-alone ComboBox item |
| `FilterCreator_Comparison_LessThanOrEqual` | less than or equal to | Less than or equal to | Stand-alone ComboBox item |
| `FilterCreator_Comparison_LessThan` | less than | Less than | Stand-alone ComboBox item |
| `FilterCreator_Comparison_Contains` | contains | Contains | Stand-alone ComboBox item (code appends " (Contains)") |
| `FilterCreator_AddFilter.Content` | Add Filter | Add filter | Sentence case per Windows 11 UI guidelines |
| `NewTagDialog.Title` | Create New Tag | Create new tag | Sentence case per Windows 11 UI guidelines |
| `NewTagDialog_TagNameLabel.Text` | Tag Name | Tag name | Sentence case per Windows 11 UI guidelines |
| `NewTagDialog_DescriptionLabel.Text` | Description (Optional) | Description (optional) | Sentence case per Windows 11 UI guidelines |
| `TagCategoryEditDialog_CreateTitle` | Add New Category | Add new category | Sentence case per Windows 11 UI guidelines |
| `TagCategoryEditDialog_EditTitle` | Edit Category | Edit category | Sentence case per Windows 11 UI guidelines |
| `TagCategoryEditDialog_NameLabel.Text` | Category Name | Category name | Sentence case per Windows 11 UI guidelines |
| `TagCategoryEditDialog_DetailLabel.Text` | Description (Optional) | Description (optional) | Sentence case per Windows 11 UI guidelines |
| `BulkThumbnailRegeneration_TargetFiles.Text` | Target Files | Target files | Sentence case per Windows 11 UI guidelines |
| `BulkThumbnailRegeneration_SettingsHeader.Text` | Settings by Media Type | Settings by media type | Sentence case per Windows 11 UI guidelines |
| `FileChangeSync_ApplyAllButton.Content` | Apply All Shown | Apply all shown | Sentence case per Windows 11 UI guidelines |
| `Viewer_ContextDefaultSuffix` |  (Default) |  (default) | Parenthetical qualifier should be lowercase in sentence case |
| `Viewer_ContextCopyFilePath` | Copy File Path | Copy file path | Title Case; Windows 11 uses sentence case |
| `Viewer_ContextCopyFile` | Copy File | Copy file | Title Case; Windows 11 uses sentence case |
| `Viewer_ContextCopyImage` | Copy Image | Copy image | Title Case; Windows 11 uses sentence case |
| `Viewer_ContextAddToAlbum` | Add to Album | Add to album | Title Case; Windows 11 uses sentence case |
| `Viewer_ContextUpdateMetadata` | Update Metadata | Update metadata | Title Case; Windows 11 uses sentence case |
| `Viewer_ContextRemoveFile` | Remove from Database | Remove from database | Title Case; Windows 11 uses sentence case |
| `Viewer_ExecuteError_Title` | Cannot Open File | Cannot open file | Title Case; Windows 11 uses sentence case |
| `FolderManager_AlreadyAdded_Title` | Folder Already Added | Folder already added | Title Case; Windows 11 uses sentence case |
| `FolderManager_ScanFailed_Title` | Some Folders Could Not Be Scanned | Some folders could not be scanned | Title Case; Windows 11 uses sentence case |
| `FileChangeMonitor_BufferOverflow_Title` | Monitoring Error | File monitoring error | Sentence case; "Monitoring error" alone does not say what was monitored |
| `ConfigStore_LoadError_Title` | Configuration Load Error | Settings load error | Sentence case; "settings" matches the message text (default settings) |
| `ConfigStore_SaveError_Title` | Save Error | Save error | Title Case; Windows 11 uses sentence case |
| `StateStore_LoadError_Title` | State Load Error | State load error | Title Case; Windows 11 uses sentence case |
| `StateStore_SaveError_Title` | Save Error | Save error | Title Case; Windows 11 uses sentence case |
| `FeedbackWindow_Title` | Send Feedback | Send feedback | Title Case; Windows 11 uses sentence case (matches LogConsole_OpenFeedbackLink "Send feedback") |
| `Feedback_Category_BugReport` | Bug Report | Bug report | Title Case; Windows 11 uses sentence case |
| `Feedback_Category_FeatureRequest` | Feature Request | Feature request | Title Case; Windows 11 uses sentence case |
| ⚠ `Feedback_Category_Other` | Question / Other | Question or other | Sentence case; slash with spaces between words is non-standard in English UI |
| `Feedback_ContactTextBox.Header` | Contact (Optional) | Contact (optional) | "(optional)" is lowercase in sentence case |
| `Feedback_ScreenshotLabel.Text` | Screenshot (Optional) | Screenshot (optional) | "(optional)" is lowercase in sentence case |
| `Feedback_PickScreenshotButton.Text` | Select Image | Select image | Title Case; Windows 11 uses sentence case |
| `Feedback_SubmitSuccess_Title` | Feedback Sent | Feedback sent | Title Case; Windows 11 uses sentence case |
| `UpdateNotificationWindow_Title` | Update Available | Update available | Title Case; Windows 11 uses sentence case; matches UpdateAvailableNotification_Title |
| `UpdateNotification_ReleaseNotesLabel.Text` | Release Notes | Release notes | Title Case; Windows 11 uses sentence case |
| `UpdateNotification_OpenDownloadPageButton.Text` | Open Download Page | Open download page | Title Case; Windows 11 uses sentence case |
| `UpdateNotification_ManualDownloadSubButton.Text` | Open Download Page | Open download page | Title Case; Windows 11 uses sentence case |
| `UpdateNotification_UpdateAndRestartButton.Text` | Update and Restart | Update and restart | Title Case; Windows 11 uses sentence case |
| `About_CheckForUpdates.Text` | Check for Updates | Check for updates | Title Case; Windows 11 uses sentence case |
| `About_ViewUpdateDetails.Text` | View Update Details | View update details | Title Case; Windows 11 uses sentence case |
| `Filter_CreateFilterButton.Text` | Create Filter | Create filter | Title Case; Windows 11 uses sentence case |
| `SortManager_ConditionSettingsHeader.Text` | Sort Condition Settings | Sort condition settings | Title Case; Windows 11 uses sentence case |
| `SortManager_DeleteConditionButton_Text.Text` | Delete Condition | Delete condition | Title Case; Windows 11 uses sentence case |
| `SortManager_CreateFirstCondition.Text` | Create New Sort Condition | Create new sort condition | Title Case; Windows 11 uses sentence case |
| `FilterManager_ConditionSettingsHeader.Text` | Filter Condition Settings | Filter condition settings | Title Case; Windows 11 uses sentence case |
| `FilterManager_DeleteConditionButton_Text.Text` | Delete Condition | Delete condition | Title Case; Windows 11 uses sentence case |
| `FilterManager_CreateFirstCondition.Text` | Create New Filter Condition | Create new filter condition | Title Case; Windows 11 uses sentence case |
| `FilterCreator_FilePath_ShortTitle` | File Path | File path | Title Case; Windows 11 uses sentence case |
| `FilterCreator_FolderGroup_ShortTitle` | Folder Group | Folder group | Title Case; Windows 11 uses sentence case |
| ⚠ `FilterCreator_Rate_SetZero.Content` | 0 (Unrated) | 0 (unrated) | Parenthetical qualifier lowercase in sentence case |
| `FilterCreator_FolderGroup_OptionInclude` | In Folder Group | In a folder group | Sentence case; article needed in an option phrase |
| `Group_Header.Text` | Group By | Group by | Title Case; Windows 11 uses sentence case |
| `Group_Settings.ToolTipService.ToolTip` | Group Settings | Grouping settings | Sentence case; "Group settings" reads as settings of one group |
| `GroupKey_MediaType` | Media Type | Media type | Title Case; Windows 11 uses sentence case |
| `GroupKey_FileSize` | File Size | File size | Title Case; Windows 11 uses sentence case |
| `GroupKey_TakenTime` | Date Taken | Date taken | Title Case; Windows 11 uses sentence case (matches SearchProperty_TakenTime, Statistics_NoTakenTime) |
| `Group_Folder_Unknown` | No Folder | No folder | Title Case; Windows 11 uses sentence case |
| `Group_MediaType_FolderGroup` | Folder Group | Folder group | Title Case; Windows 11 uses sentence case |
| `Group_Extension_None` | No Extension | No extension | Title Case; Windows 11 uses sentence case |
| `Group_Duration_None` | No Duration | No duration | Title Case; Windows 11 uses sentence case |
| `Group_TakenTime_None` | No Date Taken | No date taken | Title Case; Windows 11 uses sentence case (matches Statistics_NoTakenTime) |
| `GroupManager_ResetOrderButton_Text.Text` | Reset Order | Reset order | Title Case; Windows 11 uses sentence case |
| `NewTagDialog_AliasesLabel.Text` | Tag Aliases | Tag aliases | Title Case; Windows 11 uses sentence case |
| `NewTagDialog_AddAlias.Text` | Add Alias | Add alias | Title Case; Windows 11 uses sentence case |
| `NewTagDialog_NewCategoryTitle.Text` | New Tag Category | New tag category | Title Case; Windows 11 uses sentence case |
| `LogConsoleWindow_Title` | Log Console | Log console | Title Case; Windows 11 uses sentence case (other strings already say "Open log console") |
| `NavMenu_LogConsole.Text` | Log Console | Log console | Title Case; Windows 11 uses sentence case |
| `ExecConfig_ToolNameLabel.Text` (UI) | Tool Name | Tool name | Title Case; Windows 11 uses sentence case |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | Execution Type | Open with | Title Case; Windows 11 uses sentence case / Same ja (実行方法) as Main ExecConfig_ExecutionType.Header, which the A review set to "Open with"; "Execution type" is a calque. |
| `FolderGroupBulkThumbnailConfig_Title.Text` (UI) | Folder Group | Folder group | Title Case; Windows 11 uses sentence case |
| `VideoBulkThumbnailConfig_Mode.Header` (UI) | Extraction Method | Extraction method | Title Case; Windows 11 uses sentence case (matches VideoBulkThumbnailConfig_ModeLabel) |
| `ThumbnailPicker_CurrentThumbnail.Text` (UI) | Current Thumbnail | Current thumbnail | Title Case; Windows 11 uses sentence case |
| `ThumbnailPicker_CandidateThumbnail.Text` (UI) | New Thumbnail | New thumbnail | Title Case; Windows 11 uses sentence case |
| `ThumbnailPicker_VideoPreviewHeader.Text` (UI) | Video Preview | Video preview | Title Case; Windows 11 uses sentence case |
| `ThumbnailPicker_ArchiveEntriesHeader.Text` (UI) | Images in Archive | Images in archive | Title Case; Windows 11 uses sentence case |
| `ThumbnailPicker_FolderItemsHeader.Text` (UI) | Items in Folder | Items in folder | Title Case; Windows 11 uses sentence case |

</details>

<details><summary>記号・括弧・スペース（34 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Splash_Ready` | Ready... | Ready | An ellipsis after "Ready" reads as unfinished in English |
| `FolderManager_ScanCompleteSuffix.Text` |  items completed | items completed | Runs are on separate XAML lines, so a space is already inserted; the leading space produces a double space |
| `EnvironmentConfigPage_RestartNotice.Message` | Theme, accent color and background effect changes are applied immediately | Changes to the theme, accent color, and background effect are applied immediately. | Full sentence in an InfoBar needs a period; serial comma (Microsoft style) |
| `Viewer_ContextCreateNewAlbum` | Create New Album | Create new album... | Sentence case; command opens NewAlbumDialog to ask for a name, so Windows convention adds an ellipsis (matches AlbumRepository_ContextCreateAlbum) |
| `Viewer_ContextRenameFile` | Rename | Rename... | Command opens RenameFileDialog (more input needed) so Windows convention adds an ellipsis; matches AlbumRepository_ContextRenameAlbum "Rename..." |
| `FilterCreator_Duration_RangeSeparator.Text` | - | – | Ranges use an en dash (Microsoft style), as already done in WebViewerWindow_* strings |
| `FilterCreator_Duration_Preset1mTo10m.Content` | 1 - 10 min | 1–10 min | Use an en dash without spaces for ranges (Microsoft style); file already uses "1024–65535" |
| `FilterCreator_Duration_Preset10mTo30m.Content` | 10 - 30 min | 10–30 min | Use an en dash without spaces for ranges (Microsoft style); file already uses "1024–65535" |
| `FilterCreator_Duration_Preset30mTo1h.Content` | 30 min - 1 hr | 30 min–1 hr | Use an en dash without spaces for ranges (Microsoft style); file already uses "1024–65535" |
| `Group_FileSize_100KBTo1MB` | 100 KB - 1 MB | 100 KB–1 MB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_1MBTo10MB` | 1 MB - 10 MB | 1–10 MB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_10MBTo50MB` | 10 MB - 50 MB | 10–50 MB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_50MBTo100MB` | 50 MB - 100 MB | 50–100 MB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_100MBTo500MB` | 100 MB - 500 MB | 100–500 MB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_500MBTo1GB` | 500 MB - 1 GB | 500 MB–1 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_1GBTo5GB` | 1 GB - 5 GB | 1–5 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_5GBTo10GB` | 5 GB - 10 GB | 5–10 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_10GBTo20GB` | 10 GB - 20 GB | 10–20 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_20GBTo30GB` | 20 GB - 30 GB | 20–30 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_30GBTo40GB` | 30 GB - 40 GB | 30–40 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_FileSize_40GBTo50GB` | 40 GB - 50 GB | 40–50 GB | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_1MinTo5Min` | 1 - 5 min | 1–5 min | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_5MinTo10Min` | 5 - 10 min | 5–10 min | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_10MinTo30Min` | 10 - 30 min | 10–30 min | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_30MinTo1Hour` | 30 min - 1 hr | 30 min–1 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_1HourTo2Hours` | 1 - 2 hr | 1–2 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_2HoursTo3Hours` | 2 - 3 hr | 2–3 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_3HoursTo4Hours` | 3 - 4 hr | 3–4 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_4HoursTo6Hours` | 4 - 6 hr | 4–6 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_6HoursTo8Hours` | 6 - 8 hr | 6–8 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_8HoursTo12Hours` | 8 - 12 hr | 8–12 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `Group_Duration_12HoursTo24Hours` | 12 - 24 hr | 12–24 hr | Ranges use an en dash, not a spaced hyphen (Microsoft style); same-unit ranges state the unit once |
| `LogConsole_CopyFailed` | Could not copy to the clipboard. Please wait a moment and try again | Could not copy to the clipboard. Wait a moment and try again. | Two full sentences: the last one needs a period / Remove "please"; matches Statistics_Error.Message ("Wait a moment, then select...") and WebViewerWeb_LoginLocked. |
| `WebViewerWindow_HttpsDescription.Text` | Encrypts the connection. A certificate is required | Encrypts the connection. A certificate is required. | Two full sentences; the second one lacked its period (ja ends with 。). |

</details>

<details><summary>文法（14 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `SearchToken_ExcludedFormat` | Exclude: {0} | Excluded: {0} | Describes the state of an excluded condition, not a command |
| `Execution_Help_Ext.Text` | File extension including dot (e.g. .jpg) | File extension, including the dot (e.g. .jpg) | Missing article |
| `FilterItem_FilePath_Include` | \"{0}\" in file path includes | File path contains "{0}" | Garbled word order; also the resw value contains literal backslashes (\") that are displayed in the UI |
| `FilterItem_FilePath_Exclude` | \"{0}\" in file path does not include | File path doesn't contain "{0}" | Garbled word order; literal backslashes displayed in the UI |
| `FilterItem_Location_Text` | Includes \"{0}\" in place name | Place name contains "{0}" | Unnatural word order; literal backslashes displayed in the UI |
| `FilterItem_Tag_Include` | Tag \"{0}\" included | Has tag "{0}" | "Tag "x" included" is unnatural; literal backslashes displayed in the UI |
| `FilterItem_Tag_Exclude` | Tag \"{0}\" not included | Doesn't have tag "{0}" | Unnatural; literal backslashes displayed in the UI |
| `Viewer_ContextRemoveFileSingle` | Remove file from MediaDeck database? | Remove this file from the MediaDeck database? | Missing articles ("this file", "the MediaDeck database") |
| `Viewer_ContextRemoveFileMultiple` | Remove {0} files from MediaDeck database? | Remove {0} files from the MediaDeck database? | Missing article "the" |
| `FolderManager_ScanFailed_Message` | The following folders could not be scanned. Check that the drive is connected and the folder exists.⏎{0} | The following folders could not be scanned. Check that the drive is connected and that the folders exist.⏎{0} | Number agreement: "folders ... the folders exist" |
| `TagManager_DeleteCategoryConfirmation_Title` | Are you sure you want to delete category "{0}"? | Are you sure you want to delete the category "{0}"? | Missing article before the quoted name |
| `About_UpdateStatus_NotSupported` | Update check is not available in the current environment (e.g., development build). | Checking for updates is not available in the current environment (e.g. a development build). | "Update check is not available" lacks an article; reads as telegraphic / The rest of the file writes "e.g." without a following comma (e.g. .mp4, e.g. VLC, e.g. Hawaii). |
| `EnvironmentConfigPage_CheckForUpdatesOnStartupDescription.Text` | Check for the latest release at startup and every 6 hours while running, and let you know with a notification and a button in the title bar when a new version is available. Checking connects to GitHub (and the Microsoft Store for the Store version) and sends the app version. | Checks for the latest release at startup and every 6 hours while MediaDeck is running, and lets you know with a notification and a button in the title bar when a new version is available. Checking connects to GitHub (and the Microsoft Store for the Store version) and sends the app version. | Mixed person: imperative "Check" with "let you know" (the app is the subject). Setting descriptions describe what the option does: "Checks ... lets you know" |
| `UiConfigPage_ShowFilterInToolbarDescription.Text` | When off, they appear in the left pane. In the toolbar, open the list from the button and active filters are shown as chips. | When off, filters appear in the left pane. In the toolbar, a button opens the filter list, and active filters appear as chips. | Second sentence mixes an imperative and a passive clause ("open the list ... and active filters are shown"); unclear antecedent "they" |

</details>

<details><summary>数・複数形（11 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MoveFilesDialog_Description` | Choose where to move {0} files. You can choose a folder inside your registered folders. | Choose a destination folder for {0} file(s). You can choose any folder within your library folders. | "{0} files" breaks for 1; "registered folders" calque; consistent "library folders" |
| `TabViewModel_OtherTabsFormat` | {0} and {1} other tabs | {0} and {1} more | Code passes tabCount-1, which can be 1 ("and 1 other tabs"); "and {1} more" is correct for every count |
| `CloseWindowDialog_MessageFormat` | There are {0} tabs open in this window. Do you want to move these tabs to another window? If not, these tabs will be closed. | This window has {0} open tab(s). Do you want to move them to another window? If not, they will be closed. | The dialog is shown for 1 tab too ("There are 1 tabs ... these tabs"); wording now works for any count. |
| `DuplicateDetector_SummaryFormat` | {0} groups · {1} files · {2} reclaimable | Groups: {0} · Files: {1} · Reclaimable: {2} | "1 groups" when one duplicate group is found; label-colon form works for any count. |
| `FileRecycler_MovedToRecycleBin` | {0} files moved to the Recycle Bin | {0} file(s) moved to the Recycle Bin | Count can be 1 and the code has no singular variant; use "file(s)" as in MoveFilesDialog_Description. |
| `FileRecycler_MoveFailed_Message` | {0} files could not be moved to the Recycle Bin. Make sure they are not open in another app. | {0} file(s) could not be moved to the Recycle Bin. Make sure they are not open in another app. | Count can be 1; use "file(s)" as elsewhere in the file. |
| `FileRelocator_Moved` | {0} files moved | {0} file(s) moved | Count can be 1; use "file(s)" as in MoveFilesDialog_Description. |
| `FileRelocator_MoveSkipped_Message` | {0} files were not moved because a file with the same name exists in the destination, or they are already there. | Skipped {0} file(s) because a file with the same name already exists in the destination, or the file is already there. | Count can be 1; reworded to avoid "1 files were". |
| `FileRelocator_MoveFailed_Message` | {0} files could not be moved. Make sure they are not open in another app. | {0} file(s) could not be moved. Make sure they are not open in another app. | Count can be 1; use "file(s)". |
| `FileReanalyzer_PartialResult` | Reanalyzed {0} files, but {1} files still have read errors. | Reanalyzed {0} file(s), but read errors remain in {1} file(s). | Either count can be 1; reworded to avoid "1 files still have". |
| `LogConsole_CopiedFilteredFormat` | Copied {0} logs | Copied {0} log(s) | Count can be 1; same form as LogConsole_CopiedSelectedFormat. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 11 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingKeys.Text` | Loading keys… | Loading keys... |
| `MetadataComparisonDialog_LoadingValues.Text` | Loading value suggestions… | Loading value suggestions... |
| `PropertyComparisonDialog_Error_CannotParseValue` | Cannot interpret the value as {0}. | Could not interpret the value. Check the format and try again. |
| `Viewer_SearchingTitle.Text` | Searching… | Searching... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Remove |
| `StatusBar_Searching` | Searching… | Searching... |
| `StatusBar_SearchingItemCountFormat` | {0} items (searching…) | {0} items (searching...) |
| `Duplicate_Detecting.Text` | Detecting… | Detecting... |
| `WebViewerWeb_Loading` | Loading… | Loading... |
| `WebViewerWindow_ImportCertificateButton.Content` | Import… | Import... |
| `WebViewer_Status_Starting` | Starting… | Starting... |

</details>

<details><summary>見つけたが変えなかったもの（29 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `Config_Language_SystemDefault` | en value is Title Case "System Default" while LanguageConfigPage_SystemDefault is "System default" (sentence case is correct for en). | Language-route key: brief requires the English part to stay byte-identical, and CI checks other languages contain "System Default". Leave unless the route rule is changed for all languages. |
| `Config_Language_Description / LanguageConfigPage_Description` | Two different English wordings ("Switch the display language of the app" / "Switch the application's display language") for the same description; en has no line break while ja has one. | Language-route keys; en is not covered by the line-break test. Not a visible defect. |
| `NavMenu_TagManager / NavMenu_FolderManager / NavMenu_DuplicateDetector / SortManager_WindowTitle / FilterManager_WindowTitle / TagManager_WindowTitle / FolderManager_WindowTitle` | Title Case "Tag Manager", "Folder Manager", "Duplicate File Finder", "Sort Manager", "Filter Manager". | Kept on purpose: treated as proper names of tool windows (like Windows "Task Manager"/"Device Manager"), and they are referenced by name inside sentences ("in Folder Manager"). If the team prefers pure sentence case, change all occurrences together, including B-half references. |
| `GroupKey_CreationTime / GroupKey_ModifiedTime / GroupKey_RegisteredTime / GroupKey_TakenTime / Group_TakenTime_None / WebViewerWeb_SortDefault (B half)` | Still "Creation Time", "Modified Time", "Registered Time", "Date Taken", "No Date Taken". | Outside my half. For consistency with this change set use "Date created", "Date modified", "Date added", "Date taken", "No date taken". |
| `NewTagDialog_AliasRubyInput.PlaceholderText (B half)` | "Ruby" while this set changes all TagManager ruby fields to "Reading" (NewTagDialog_RubyLabel already says "Reading"). | Outside my half; should become "Reading". |
| `TagManager_DeleteCategoryConfirmation_Content (B half)` | Says tags move to 'Unset', but TagCategory_Unassigned_Name shows "No category" (glossary). | Outside my half; should reference "No category" with double quotes. |
| `FeedbackWindow_Title, FolderManager_AlreadyAdded_Title/Message (B half)` | "Send Feedback" / "Folder Already Added" Title Case; "already registered". | Outside my half; NavMenu_Feedback is changed to "Send feedback" here. |
| `ExecConfig_ToolNameLabel / ExecConfig_ExecutionTypeLabel (B half)` | Title Case "Tool Name", "Execution Type". | Outside my half; align with Main ExecConfig_* changes ("Tool name", "Open with"). |
| `SearchToken_Kind_Word` | "Keyword" would be more natural English for a free-text search token. | Glossary fixes en as "Word"; acceptable, not changed. |
| `Archive_FilesCountFormat / Pdf_PagesCountFormat` | "{0} files" / "{0} pages" read "1 files" / "1 pages" for a count of 1. | No plural mechanism; docs/localization.md accepts fixed plural for English-like languages. A proper fix needs plural-aware code. |
| `ExecConfig_Args.Header and related "startup arguments" strings` | "Command-line arguments" is the more common Windows term. | "Startup arguments" is understandable and used consistently across 6+ strings; not worth the churn. |
| `(file-wide) ellipsis` | Mix of three dots "..." (33) and the "…" character (9). | Mirrors the ja source exactly; both acceptable in Windows UI. Normalize only as a separate cleanup. |
| `FilterCreator_FilePath_Prefix/Suffix, FilterCreator_FolderGroup_Prefix/Suffix, FilterCreator_Tag_Prefix/Suffix, FilterCreator_FolderGroup_Include/Exclude, FilterCreator_Rate_Prefix` | Fragment strings that would not combine into grammatical English (e.g. "File path contains " + "Include"). | No usage found in XAML/C# (apparently dead keys); recommend deleting them in all languages rather than retranslating. |
| `FilterCreator_Duration_Title (ja source)` | ja is "再生時間" while every other filter title ends in "フィルター". | Source inconsistency; en changed to "Duration filter"; ja reviewer may want "再生時間フィルター". |
| `ViewerType_Detail` | "Detail" (ja 詳細) names the single-item large viewer (slideshow, wheel navigation). English users read "Details" as Explorer's details/table view, so the label is misleading. Better: "Preview" or "Single item". | Product naming decision; also used as the view switcher label, needs owner choice |
| `(all) "..." vs "…"` | English file mixes three-dot "..." (33 strings) and the ellipsis character "…" (9 strings), mirroring the ja source. | Typographic only; unify in one pass across both halves rather than per string (recommend "…" or "..." consistently) |
| `(many) "Please ..."` | Microsoft style reserves "please" for inconvenient requests; many messages use "Please try again", "Please select an operator" etc., while others say "Try again". | Acceptable in English; changing all is taste-level. Could be unified later |
| `Group_Date_YearMonthFormat` | "{0}-{1:D2}" shows "2026-03" as a group header; en-US users expect "March 2026". | Needs code change (format via culture month name, e.g. DateTime "MMMM yyyy") |
| `FileRelocator_Moved / FileRecycler_MovedToRecycleBin / StatusBar_ItemCountFormat / LogConsole_CopiedFilteredFormat / Details_ReadError_MultipleFormat / StatusBar_LogErrors_ToolTipFormat` | Fixed plural produces "1 files moved", "1 items", "1 errors were logged" when the count is 1. | Allowed by docs/localization.md for en; a real fix needs plural-aware formatting in code |
| `FileChangeMonitor_ApplyError_Message` | "If there are conflicting changes (such as deletions), please apply them together or verify the file state." is vague in ja too; users cannot "apply changes together". | Source meaning unclear; needs the ja author to clarify the intended user action |
| `WebViewerWindow_CertificateValidityLabel.Text` | Label "Valid" followed by "{0} – {1}" reads tersely; "Valid from" or "Validity period" would be clearer. | Acceptable as is; minor |
| `Details_ReadError_OpenFolder.Content` | If this button also calls ShowInExplorer, it should match Viewer_ContextOpenFolder ("Open file location"). | Did not verify the handler; check before aligning |
| `Archive_FilesCountFormat / Pdf_PagesCountFormat / StatusBar_ItemCountFormat / StatusBar_SearchingItemCountFormat / WebViewerWeb_ResultCountFormat / BulkThumbnailRegeneration_ItemCountFormat / Statistics_Summary` | Fixed plural shows "1 pages", "1 items" for a count of 1 (a 1-page PDF badge is common). | Compact counters and thumbnail badges have no natural wording that works for 1 in English ("Pages: 1" in a badge reads worse). Needs plural-aware formatting in code (e.g. separate _One/_Other keys). |
| `(file-wide) contractions` | Body text mixes contractions ("can't", "won't", "doesn't") and full forms ("cannot", "could not", "does not"). | Both registers are acceptable in Microsoft style and both earlier halves used both; unifying would touch ~60 strings for no user-visible gain. Only parallel strings (delete confirmations, error titles) were aligned. |
| `Feedback_HeaderDescription.Text / Shutdown_Description.Text` | Still use "Please". | Kept on purpose: Microsoft style allows "please" when asking the user for a favor (sending feedback) and in "Please wait". All other "please" in instructions and errors were removed. |
| `TagRepository_TagButton / Details_TagToolTip_Hint` | Mouse-specific verbs remain (Ctrl+click, Double-click, Right-click). | These describe mouse gestures that have no "select" equivalent; generic activation elsewhere now uses "Select". |
| `UpdateAvailableNotification_Message / UpdateAvailableNotification_MessageFormat` | Refers to "the update button in the title bar" while the button label is "Update" (ja quotes 「アップデート」). | Lower-case descriptive reference is accurate and natural; quoting "Update" would not improve clarity. |
| `Config_Language_SystemDefault / Config_Language_Description` | Title Case "System Default" and a different description wording than LanguageConfigPage_* (the ja English part is "Switch display language"). | Language-route keys: English part must stay byte-identical across languages and is CI-checked; change only together with all languages and the test. |
| `ViewerType_Detail` | "Detail" for the single-item viewer can be read as Explorer's Details view. | Product naming decision (raised by the B review); not a consistency issue. |

</details>

## 簡体字中国語 (`zh-Hans`)

修正 174 件（うちネイティブ確認推奨 46 件、⚠ 印）。

<details><summary>誤訳・文脈違い（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `FolderManager_DeleteConfirmation_Title` | 是否删除此文件夹？此操作无法撤消。 | 是否移除此文件夹？此操作无法撤消。 | The action only unregisters the folder from MediaDeck (code: RemoveFolderCommand, "管理対象から外す"); "删除此文件夹" makes users think the folder is deleted from disk. Use 移除 (Microsoft: Remove). |
| `FileReanalyzer_PartialResult` | 已重新分析 {0} 个文件，其中 {1} 个文件仍有错误。 | 已成功重新分析 {0} 个文件，另有 {1} 个文件仍有错误。 | Code passes succeededCount and failedCount as separate counts; "其中" wrongly says {1} is a subset of {0}. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（20 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `DialogButton_OK` | OK | 确定 | Windows zh-CN dialog OK button is 确定, not Latin "OK" |
| `TabRenameDialog.PrimaryButtonText` | OK | 确定 | Windows zh-CN dialog OK button is 确定, not Latin "OK" |
| `MetadataComparisonDialog.PrimaryButtonText` | OK | 确定 | Windows zh-CN dialog OK button is 确定, not Latin "OK" |
| `ScanConfigPage_RemoveExtension.ToolTipService.ToolTip` | 删除此扩展名 | 移除此扩展名 | Removing an item from a list is 移除 in Microsoft zh-CN; 删除 suggests destroying data |
| `Execution_RemoveProgram.ToolTipService.ToolTip` | 删除此程序 | 移除此程序 | 删除此程序 reads like deleting/uninstalling the program; it only removes the entry from the list (移除) |
| `FolderManager_RemoveFolder.Text` | 删除此文件夹 | 移除此文件夹 | 删除此文件夹 implies deleting the folder from disk; it only unregisters it from the library (移除). (B-half FolderManager_DeleteConfirmation_Title 是否删除此文件夹 should match: 是否移除此文件夹) |
| `FolderRepository_IncludeSubDirectories.Content` | 包含子目录 | 包含子文件夹 | Windows zh-CN uses 子文件夹; 子目录 is a developer term and inconsistent with SearchToken_IncludeSubFolders |
| `GroupJump_CollapseButton.ToolTipService.ToolTip` | 关闭组列表 | 收起组列表 | The button collapses the side pane (en: Collapse); "收起" is the standard term, "关闭" suggests closing a window. |
| `WebViewerWindow_CertificateNamesLabel.Text` | 适用于 | 颁发给 | Windows certificate UI uses "颁发给" for the names a certificate is issued for; "适用于" is vague. |
| `WebViewerWindow_GenerateCertificateDescription.Text` | 为这台电脑的名称、域名和当前 IP 地址创建自签名证书。由于是自签名证书，除非在设备上将其安装为受信任证书，否则浏览器会显示警告。若要避免警告，请导入为您的域名签发的证书。如果 IP 地址或域名发生变化，请重新创建。 | 为这台电脑的名称、域名和当前 IP 地址创建自签名证书。由于是自签名证书，除非在设备上将其安装为受信任证书，否则浏览器会显示警告。若要避免警告，请导入为您的域名颁发的证书。如果 IP 地址或域名发生变化，请重新创建。 | Use "颁发" (Windows certificate terminology), consistent with the "颁发给" label. |
| `Details_DeleteTag.Text` | 删除 | 移除标签 | Context-menu item removes the tag from the selected files (ja タグを外す, en Remove tag), not deleting the tag; 移除 per list-removal convention (cf. TagManager_ClearParentTag 移除父标签). Object added because the menu has sibling items 复制标签名称 / 打开标签管理 |
| `About_Description` | 适用于 Windows 的媒体管理应用程序（集中管理图像、视频、PDF、压缩文件等）。 | 适用于 Windows 的媒体管理应用（集中管理图像、视频、PDF、压缩文件等）。 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `AppDescription` | 适用于 Windows 的媒体管理应用程序（集中管理图像、视频、PDF、压缩文件等）。 | 适用于 Windows 的媒体管理应用（集中管理图像、视频、PDF、压缩文件等）。 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序; kept identical to About_Description |
| `Splash_CleaningUpStates` | 正在清理应用程序状态... | 正在清理应用状态... | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `App_StartupError_Message` | 启动过程中发生错误，应用程序将关闭：{0} | 启动过程中发生错误，应用将关闭：{0} | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `EnvironmentConfigPage_AppDataDirectoryLabel.Text` | 应用程序数据： | 应用数据： | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `ConfigStore_LoadError_Corrupted` | 应用程序设置文件已损坏。将使用默认设置。 | 应用设置文件已损坏。将使用默认设置。 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `ConfigStore_LoadError_CorruptedWithBackup` | 应用程序设置文件已损坏。将使用默认设置。原始文件已备份到 {0}。 | 应用设置文件已损坏。将使用默认设置。原始文件已备份到 {0}。 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `ConfigStore_SaveError_Message` | 无法保存应用程序设置。 | 无法保存应用设置。 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |
| `EnvironmentConfigPage_UpdateSectionDescription.Text` | 设置应用程序更新检查相关选项 | 设置应用更新检查相关选项 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序 |

</details>

<details><summary>言語内の不統一・参照先との食い違い（43 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Details_Property_ModifiedTime` | 编辑时间 | 修改时间 | Same property is 修改时间 in Sort_ModifiedTime, SearchProperty_ModifiedTime, SortItemKey_ModifiedTime; Windows uses 修改日期/时间 |
| `FileChangeFilter_Renamed` | 已更改 | 已重命名 | Filter radio button filters FileChangeType.Renamed; must match the card badge FileChangeType_Renamed 已重命名 on the same screen (docs rule) |
| `SearchToken_IncludeSubFolders` | （包括子文件夹） | （包含子文件夹） | Use 包含 as in the Include Subfolders/Sub Albums checkboxes (包含子相册) |
| `SearchToken_IncludeSubAlbums` | （包括子相册） | （包含子相册） | Match AlbumRepository_IncludeSubAlbums 包含子相册 |
| `SearchToken_IncludeSubAreas` | （包括下级地区） | （包含下级地区） | Same wording as the other include-sub tokens (包含) |
| ⚠ `Config_Ui_Name` | UI | 界面 | Settings page names are all Chinese (扫描/搜索/缩略图) and its description already says 界面相关选项; bare "UI" is unlocalized |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | 不再通知此版本。仍可从“关于”页面进行更新。 | 不再通知此版本。仍可从“关于 MediaDeck”窗口进行更新。 | Reference must match the actual window/menu label "关于 MediaDeck" (AboutWindow_Title / NavMenu_About); it is a window, not a page. |
| ⚠ `UiConfigPage_ShowFilterInToolbarDescription.Text` | 关闭后显示在左窗格中。在工具栏中，可通过按钮打开列表进行选择，已应用的筛选器以标签块形式显示。 | 关闭后显示在左窗格中。在工具栏中，可通过按钮打开列表进行选择，已应用的筛选器以胶囊形式显示。 | "标签块" clashes with 标签 (= Tag) used throughout the app, so users may think filters become tags; use a neutral term for UI chips. |
| `LogConsole_SearchTextBox.PlaceholderText` | 按关键字筛选 | 按关键词筛选 | The rest of the language uses 关键词 (SearchToken_Kind_Word, WebViewerWeb_SearchPlaceholder). |
| `LogConsole_SearchTextBox.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | 按关键字筛选 | 按关键词筛选 | Same as the placeholder; 关键词 is the term used elsewhere. |
| `ExecConfig_InternalDescription.Text` (UI) | 在 MediaDeck 的库视图中打开此文件夹。 | 在 MediaDeck 的媒体库视图中打开此文件夹。 | The library is called 媒体库 elsewhere (WebViewer notices); bare "库视图" is unclear. |
| `Viewer_DropToRegister_Caption` | 添加到库 | 添加到媒体库 | Glossary decision: 'library' is 媒体库 everywhere (WebViewer notices, [UI] ExecConfig_InternalDescription); bare 库 is unclear |
| `Viewer_AddFolderDialog_Title` | 是否将文件夹添加到库？ | 是否将文件夹添加到媒体库？ | Glossary decision: 'library' is 媒体库 everywhere (WebViewer notices, [UI] ExecConfig_InternalDescription); bare 库 is unclear |
| `Viewer_AddFolderDialog_Content` | 这些位置不在库中，将添加并扫描以下文件夹。⏎⏎{0} | 这些位置不在媒体库中，将添加并扫描以下文件夹。⏎⏎{0} | Glossary decision: 'library' is 媒体库 everywhere (WebViewer notices, [UI] ExecConfig_InternalDescription); bare 库 is unclear |
| `ExecConfig_InternalDescription.Text` | 在 MediaDeck 的库视图中打开此文件夹。 | 在 MediaDeck 的媒体库视图中打开此文件夹。 | [Main] and [UI] copies of ExecConfig_InternalDescription must be identical; [UI] already uses 媒体库 |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | 执行类型 | 执行方式 | Label sits next to the ExecConfig_ExecutionType combo box (Main header 执行方式); ja is 実行方法 for both, so the [UI] label must match |
| `ExecutionConfigPage_Name` | 执行程序 | 外部程序 | Same page is shown as Config_Execution_Name / Execution_Header 外部程序; 执行程序 is a calque of 実行プログラム (key currently unused, aligned so it cannot diverge if used) |
| `Details_Property_TakenTime` | 拍摄日期 | 拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `SearchProperty_TakenTime` | 拍摄日期 | 拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `SortItemKey_TakenTime` | 拍摄日期 | 拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `GroupKey_TakenTime` | 拍摄日期 | 拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `Statistics_NoTakenTime` | 无拍摄日期 | 无拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `Group_TakenTime_None` | 无拍摄日期 | 无拍摄时间 | Date-field names: ja uses 日時 for all date properties and zh uses 时间 for 创建/修改/上次访问/添加; 拍摄日期 was the only outlier |
| `SortItemKey_Location` | 坐标 | 位置信息 | ja uses 位置情報 for the location sort key, filter title and filter short title; zh mixed 坐标 / 位置信息 on the same screens |
| `FilterCreator_Location_Title` | 坐标筛选器 | 位置信息筛选器 | ja uses 位置情報 for the location sort key, filter title and filter short title; zh mixed 坐标 / 位置信息 on the same screens (FilterCreator_Location_ShortTitle is 位置信息) |
| `NavMenu_DuplicateDetector.Text` | 重复文件查找 | 重复文件检测 | Opens the window titled DuplicateDetector_WindowTitle 重复文件检测; ja (重複ファイル検出) and en (Duplicate File Finder) are now identical for both keys, so zh must match too (the earlier ja difference noted by the A reviewer no longer exists) |
| `FilterCreator_Duration_Title` | 时长 | 时长筛选器 | All sibling titles end in 筛选器 (ja 再生時間フィルター); bare 时长 breaks the list |
| `FilterCreator_Exists_ShortTitle` | 存在 | 文件是否存在 | ja ファイルの有無; bare 存在 is not a noun label and clashes with the A-half title change 文件存在筛选器; 文件存在 alone would equal the option value FilterCreator_Exists_True |
| `TagManager_Detail.Text` | 详细信息 | 说明 | ja 説明 / en Description; same field is 说明 in NewTagDialog_DescriptionLabel, TagCategoryEditDialog_DetailLabel, Details_Description |
| `TagManager_DetailInput.PlaceholderText` | 输入详细信息 | 输入说明 | ja 説明を入力; matches NewTagDialog_DescriptionInput / TagCategoryEditDialog_DetailInput 输入说明 |
| ⚠ `Config_Environment_Theme_Default` | 跟随系统设置 | 使用 Windows 设置 | ja uses the same string Windows の設定に従う for theme and accent color on the same page; accent option is 使用 Windows 设置 |
| `EnvironmentConfigPage_SectionDescription.Text` | 选择应用程序的主题和系统背景 | 选择应用的主题和背景效果 | Terminology: zh uses 应用 for the app in most strings (重启应用, 其他应用, 应用版本); Microsoft modern zh-CN uses 应用, not 应用程序; also 系统背景 → 背景效果 to match the label EnvironmentConfigPage_SystemBackdropLabel 背景效果： and the restart notice |
| `Group_Duration_1MinTo5Min` | 1 分钟 ～ 5 分钟 | 1～5 分钟 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_5MinTo10Min` | 5 分钟 ～ 10 分钟 | 5～10 分钟 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_10MinTo30Min` | 10 分钟 ～ 30 分钟 | 10～30 分钟 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_30MinTo1Hour` | 30 分钟 ～ 1 小时 | 30 分钟～1 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_1HourTo2Hours` | 1 小时 ～ 2 小时 | 1～2 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_2HoursTo3Hours` | 2 小时 ～ 3 小时 | 2～3 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_3HoursTo4Hours` | 3 小时 ～ 4 小时 | 3～4 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_4HoursTo6Hours` | 4 小时 ～ 6 小时 | 4～6 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_6HoursTo8Hours` | 6 小时 ～ 8 小时 | 6～8 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_8HoursTo12Hours` | 8 小时 ～ 12 小时 | 8～12 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |
| `Group_Duration_12HoursTo24Hours` | 12 小时 ～ 24 小时 | 12～24 小时 | ja uses the same form as the duration filter presets (1～5分, 30分～1時間); zh presets use 1～10 分钟, so group headers follow that form without spaced ～ |

</details>

<details><summary>不自然・直訳調の表現（57 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `MapViewer_ShowItemsInView.AutomationProperties.Name` | 列出此范围 | 列出此范围内的项目 | 列出此范围 ("list this area") is ungrammatical; 列出 needs the items as object. Button is on a map overlay with auto width |
| ⚠ `MapViewer_ShowItemsInViewText.Text` | 列出此范围 | 列出此范围内的项目 | 列出此范围 ("list this area") is ungrammatical; 列出 needs the items as object. Button is on a map overlay with auto width |
| ⚠ `MapViewer_ShowItemsInViewMenu` | 列出此范围 | 列出此范围内的项目 | 列出此范围 ("list this area") is ungrammatical; 列出 needs the items as object. Button is on a map overlay with auto width |
| ⚠ `TagRepository_TagButton.ToolTipService.ToolTip` | 单击切换到此标签，按 Ctrl+单击以 AND 条件添加。将项目拖放到此处可添加标签 | 单击可切换到此标签，Ctrl+单击可将其添加为 AND 条件。将项目拖放到此处可为其添加此标签。 | "按 Ctrl+单击" is redundant and "以 AND 条件添加" is a calque; standard MS phrasing "Ctrl+单击可…" / Multi-sentence string: first sentence ends with 。 but the last does not; full sentences end with 。 |
| ⚠ `FilterCreator_Exists_Title` | 存在筛选器 | 文件存在筛选器 | 存在筛选器 ("existence filter") is unclear on its own; filter is about whether the file exists (cf. 文件路径筛选器) |
| ⚠ `FilterCreator_FolderGroup_Include` | 之内 | 文件夹组内 | Shown alone as a Segmented option; 之内/之外 are connective forms that cannot stand alone (docs rule on option wording) |
| ⚠ `FilterCreator_FolderGroup_Exclude` | 之外 | 文件夹组外 | Shown alone as a Segmented option; 之外 cannot stand alone |
| ⚠ `FileChangeSync_Description.Text` | 检测到外部的文件移动或删除。 | 检测到文件在外部被移动或删除。 | 外部的文件移动或删除 is a literal calque of 外部でのファイル移動 |
| ⚠ `FilterItem_Rate_GreaterThan` | 评分大于“{0}” | 评分大于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Rate_GreaterThanOrEqual` | 评分大于或等于“{0}” | 评分大于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Rate_Equal` | 评分等于“{0}” | 评分等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Rate_LessThanOrEqual` | 评分小于或等于“{0}” | 评分小于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Rate_LessThan` | 评分小于“{0}” | 评分小于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Width_GreaterThan` | 宽度大于“{0}” | 宽度大于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Width_GreaterThanOrEqual` | 宽度大于或等于“{0}” | 宽度大于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Width_Equal` | 宽度等于“{0}” | 宽度等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Width_LessThanOrEqual` | 宽度小于或等于“{0}” | 宽度小于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Width_LessThan` | 宽度小于“{0}” | 宽度小于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Height_GreaterThan` | 高度大于“{0}” | 高度大于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Height_GreaterThanOrEqual` | 高度大于或等于“{0}” | 高度大于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Height_Equal` | 高度等于“{0}” | 高度等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Height_LessThanOrEqual` | 高度小于或等于“{0}” | 高度小于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Height_LessThan` | 高度小于“{0}” | 高度小于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Area_GreaterThan` | 分辨率大于“{0}” | 分辨率大于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Area_GreaterThanOrEqual` | 分辨率大于或等于“{0}” | 分辨率大于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Area_Equal` | 分辨率等于“{0}” | 分辨率等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Area_LessThanOrEqual` | 分辨率小于或等于“{0}” | 分辨率小于或等于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| ⚠ `FilterItem_Resolution_Area_LessThan` | 分辨率小于“{0}” | 分辨率小于 {0} | Numeric value wrapped in “” (copied from Japanese 「」) is unnatural in Chinese; Duration items already show the number unquoted |
| `Shutdown_Description.Text` | 正在停止后台处理，请稍候。 | 正在停止后台任务，请稍候。 | "后台处理" is a calque of バックグラウンド処理; "后台任务" is the natural term. |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | 文件更改监视未能跟上。若要反映最新状态，请手动重新加载文件夹。 | 文件更改监视无法及时处理所有更改。若要反映最新状态，请手动重新加载文件夹。 | "监视未能跟上" is a literal calque of 追いつかない; rephrased to state that not all changes could be processed in time. |
| ⚠ `FileChangeMonitor_ApplyError_Title` | 同步应用错误 | 更改同步错误 | "同步应用错误" is unclear (reads like "sync application error"); title now says the change-sync failed. |
| `Feedback_ErrorInfoBar.Title` | 发送错误 | 发送失败 | "发送错误" can be read as "sent by mistake"; InfoBar title for a send failure is "发送失败". |
| `Feedback_TitleTextBox.PlaceholderText` | 请简要输入概要 | 请输入简要概述 | "简要输入概要" is redundant (简要 + 概要). |
| `UpdateNotification_Status_Failed` | 更新应用失败。请稍后重试，或从下载页面手动更新。 | 应用更新失败。请稍后重试，或从下载页面手动更新。 | "更新应用失败" is ambiguous ("updating the app failed" vs "applying the update failed"); verb-object order fixes it. |
| `About_UpdateStatus_Initial` | 可以检查是否有更新的版本。 | 检查是否有新版本可用。 | "可以检查是否有更新的版本" is literal and "更新的版本" is ambiguous; concise status hint. |
| ⚠ `Common_AndMoreCount` | 另外 {0} 项 | 及其他 {0} 项 | Appended after an item name ("{text} {more}"); "名称 另外 2 项" is unnatural, "名称 及其他 2 项" reads correctly. |
| ⚠ `FilterCreator_Exists_Description` | 按实际文件是否存在于磁盘上（如链接失效）筛选文件。 | 按实际文件是否存在于磁盘上筛选文件（如查找链接失效的文件）。 | The parenthetical "(如链接失效)" was attached to the wrong phrase; moved and clarified. |
| `FilterCreator_Duration_PresetUnder1m.Content` | ～1 分钟 | 1 分钟以内 | A leading "～" for "up to" is a Japanese convention, not used in Chinese; matches the "1 小时以上" style of the sibling preset. |
| `Group_Duration_Under1Min` | ～1 分钟 | 1 分钟以内 | Leading "～" for "up to" is Japanese-only; consistent with "24 小时以上". |
| `Group_FileSize_Under100KB` | ～100 KB | 100 KB 以内 | Leading "～" for "up to" is Japanese-only; consistent with "50 GB 以上". |
| ⚠ `FileReadProblem_Unreadable_Single` | 无法读取“{0}”的内容，已以错误状态添加。 | 无法读取“{0}”的内容，已将其添加并标记为读取错误。 | "已以错误状态添加" is stilted translationese. |
| ⚠ `FileReadProblem_Unreadable_Multiple` | 无法读取“{1}”等 {0} 个文件的内容，已以错误状态添加。 | 无法读取“{1}”等 {0} 个文件的内容，已将这些文件添加并标记为读取错误。 | "已以错误状态添加" is stilted translationese. |
| ⚠ `VideoPlayer_SnapshotSaved` | 已保存静止图像：{0} | 已保存截图：{0} | "静止图像" is a calque of 静止画; Chinese video players call a saved frame "截图". |
| ⚠ `VideoPlayer_SnapshotFailed` | 无法保存静止图像 | 无法保存截图 | Same as VideoPlayer_SnapshotSaved / SaveSnapshot. |
| `WebViewerWeb_CopyExternalUrl` | 复制外部播放器用的 URL | 复制用于外部播放器的 URL | "外部播放器用的" is a Japanese-style "～用" construction. |
| `WebViewerWeb_UnsupportedFile` | 此文件无法在这里显示。请打开或下载。 | 无法在浏览器中显示此文件。请打开或下载该文件。 | "无法在这里显示" is vague; source says "in the browser". Object added to the imperative. |
| `WebViewerWeb_RemoveFilter` | 移除筛选“{0}” | 移除筛选条件“{0}” | "移除筛选“{0}”" is missing the noun; aria-label should read "remove filter condition X". |
| ⚠ `WebViewerWindow_StartOnLaunchLabel.Text` | MediaDeck 启动时启动服务器 | 随 MediaDeck 一起启动 | "MediaDeck 启动时启动服务器" repeats 启动; the label sits in the Server section so the subject is clear. |
| ⚠ `WebViewerWindow_HostNameDescription.Text` | 如果您通过自建 DNS 服务器或 hosts 文件为这台电脑命名，输入该名称后会用它生成 URL 和二维码 | 如果您通过自己的 DNS 服务器或 hosts 文件为这台电脑设置了名称，请在此输入，URL 和二维码将使用该名称 | "输入该名称后会用它生成…" is subject-less and colloquial; rephrased as an instruction. |
| `WebViewerWindow_CertificateMismatchNotice.Title` | 证书不适用于二维码的地址 | 证书与二维码中的地址不匹配 | "证书不适用于二维码的地址" is literal; "与…不匹配" is the natural phrasing for a certificate/address mismatch. |
| `WebViewerWindow_QrCodeDescription.Text` | 需要 PIN 时，扫描后会以已登录状态打开。请勿给他人看。 | 需要 PIN 时，扫描后会以已登录状态打开。请勿向他人展示。 | "请勿给他人看" is too colloquial for UI text. |
| `FolderGroupBulkThumbnailConfig_OrderHint.Text` (UI) | 文件夹组会在其他媒体项目更新后自动最后处理。 | 文件夹组会在其他媒体项目更新完成后自动放在最后处理。 | "更新后自动最后处理" is awkward word order. |
| `PdfBulkThumbnailConfig_PageNumberHint.Text` (UI) | 从 1 开始指定 | 页码从 1 开始 | "从 1 开始指定" is a literal calque of 1 始まりで指定します. |
| ⚠ `VideoBulkThumbnailConfig_ModeSeconds.Content` (UI) | 指定从开头算起的秒数 | 按从开头算起的秒数指定 | ComboBox option: "按…指定" form reads as a method; parallels the percentage option. |
| ⚠ `VideoBulkThumbnailConfig_ModePercentage.Content` (UI) | 指定占总时长的 % | 按占总时长的百分比指定 | "指定占总时长的 %" is awkward; spell out 百分比 and parallel the seconds option. |
| `ThumbnailPicker_NoCurrentThumbnail.Text` (UI) | 没有当前缩略图 | 当前没有缩略图 | "没有当前缩略图" is a word-for-word calque; natural order is "当前没有缩略图". |
| ⚠ `VideoPlayer_SaveSnapshot.Text` (UI) | 保存静止图像 | 保存截图 | "保存静止图像" is a calque of 静止画を保存; "截图" is the usual video-player term (consistent with VideoPlayer_SnapshotSaved/Failed). |

</details>

<details><summary>記号・括弧・スペース（40 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Execution_Help_Note.Text` | ※ 如果启动参数留空，将自动按指定了 "{path}" 的方式运行。 | 注：如果启动参数留空，将自动传入 "{path}"。 | ※ is a Japanese reference mark not used in Chinese (use 注：); "按指定了…的方式运行" is a literal calque |
| `NewAlbumDialog_PathLabel.Text` | 相册路径（可选。例如：旅行/2024） | 相册路径（可选，例如：旅行/2024） | Japanese-style 。 inside parentheses; Chinese uses a comma here |
| `RenameAlbumDialog_PathLabel.Text` | 相册路径（可选。例如：旅行/2024） | 相册路径（可选，例如：旅行/2024） | Japanese-style 。 inside parentheses; Chinese uses a comma here |
| `Execution_Help_Ext.Text` | 文件扩展名（包含点。例如：.jpg） | 文件扩展名（包含点，例如：.jpg） | Japanese-style 。 inside parentheses; Chinese uses a comma here |
| `NavMenu_SyncNotificationFormat` | 文件更改 ({0}) | 文件更改（{0}） | docs table: zh-Hans supplementary brackets are full-width （）; not a shortcut/key exception |
| `About_SourceCodeLink.Content` | 源代码 (GitHub) | 源代码（GitHub） | docs table: zh-Hans supplementary brackets full-width （） |
| ⚠ `ThumbnailConfigPage_ThumbnailSize.Text` | 小缩略图生成尺寸 (px) | 小缩略图生成尺寸（px） | Unit bracket should be full-width like 显示间隔（秒）/快门速度（秒） (docs table). B-half FilterCreator_Resolution_*Placeholder / VideoBulkThumbnailConfig_Percentage use the same pattern and should follow |
| ⚠ `ThumbnailConfigPage_LargeThumbnailSize.Text` | 大缩略图生成尺寸 (px) | 大缩略图生成尺寸（px） | Same as ThumbnailConfigPage_ThumbnailSize |
| `Feedback_ContactTextBox.PlaceholderText` | 电子邮件地址、X (Twitter) 或 GitHub 帐户等 | 电子邮件地址、X（Twitter）或 GitHub 帐户等 | Supplementary parentheses must be full-width in zh-Hans per docs/localization.md. |
| `NavMenu_UpdateAvailableFormat` | 更新 (v{0}) | 更新（v{0}） | Full-width parentheses per zh-Hans punctuation rule. |
| `NavMenu_UpdateNotification_ToolTipFormat` | 新版本 (v{0}) 可用。单击查看详细信息。 | 有新版本（v{0}）可用。单击查看详细信息。 | Full-width parentheses; "有新版本…可用" matches About_UpdateStatus_Available wording. |
| `UpdateNotification_Status_DownloadingFormat` | 正在下载更新... ({0}%) | 正在下载更新...（{0}%） | Full-width parentheses per zh-Hans punctuation rule. |
| `About_UpdateStatus_AvailableFormat` | 新版本 (v{0}) 可用。 | 有新版本（v{0}）可用。 | Full-width parentheses; aligned with About_UpdateStatus_Available. |
| `FilterCreator_Resolution_WidthPlaceholder.PlaceholderText` | 宽度 (px) | 宽度（px） | Full-width parentheses per zh-Hans rule (other unit labels in the same file use （）). |
| `FilterCreator_Resolution_HeightPlaceholder.PlaceholderText` | 高度 (px) | 高度（px） | Full-width parentheses per zh-Hans rule. |
| `ArchiveBulkThumbnailConfig_Title.Text` (UI) | 压缩文件 (Archive) | 压缩文件（Archive） | Full-width parentheses per zh-Hans rule (key currently appears unused in XAML/C#). |
| `FolderGroupBulkThumbnailConfig_Title.Text` (UI) | 文件夹组 (FolderGroup) | 文件夹组（FolderGroup） | Full-width parentheses per zh-Hans rule (key currently appears unused in XAML/C#). |
| `ImageBulkThumbnailConfig_Title.Text` (UI) | 图像 (Image) | 图像（Image） | Full-width parentheses per zh-Hans rule (key currently appears unused in XAML/C#). |
| `VideoBulkThumbnailConfig_Title.Text` (UI) | 视频 (Video) | 视频（Video） | Full-width parentheses per zh-Hans rule (key currently appears unused in XAML/C#). |
| `VideoBulkThumbnailConfig_Percentage.Header` (UI) | 位置 (%) | 位置（%） | Full-width parentheses per zh-Hans rule (key currently appears unused in XAML/C#). |
| `Viewer_ContextCreateNewAlbum` | 新建相册 | 新建相册... | ja master has '...' (command opens a dialog/window); same command elsewhere already has it (AlbumRepository_Context*); must match AlbumRepository_ContextCreateAlbum 新建相册... |
| `Viewer_ContextRenameFile` | 重命名 | 重命名... | ja master has '...' (command opens a dialog/window); same command elsewhere already has it (AlbumRepository_Context*); must match AlbumRepository_ContextRenameAlbum 重命名... |
| `Viewer_ContextRecreateThumbnail` | 重新生成缩略图 | 重新生成缩略图... | ja master has '...' (opens the thumbnail picker window); global rule: use ... where ja does |
| `StatusBar_LogErrors_ToolTipFormat` | 已记录 {0} 个错误。单击打开日志控制台 | 已记录 {0} 个错误。单击打开日志控制台。 | Multi-sentence string: first sentence ends with 。 but the last does not; full sentences end with 。 |
| `WebViewerWindow_HttpsDescription.Text` | 加密通信。需要证书 | 加密通信。需要证书。 | Multi-sentence string: first sentence ends with 。 but the last does not; full sentences end with 。 (other two-sentence descriptions in this window end with 。) |
| `Group_FileSize_100KBTo1MB` | 100 KB ～ 1 MB | 100 KB～1 MB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_1MBTo10MB` | 1 MB ～ 10 MB | 1 MB～10 MB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_10MBTo50MB` | 10 MB ～ 50 MB | 10 MB～50 MB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_50MBTo100MB` | 50 MB ～ 100 MB | 50 MB～100 MB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_100MBTo500MB` | 100 MB ～ 500 MB | 100 MB～500 MB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_500MBTo1GB` | 500 MB ～ 1 GB | 500 MB～1 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_1GBTo5GB` | 1 GB ～ 5 GB | 1 GB～5 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_5GBTo10GB` | 5 GB ～ 10 GB | 5 GB～10 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_10GBTo20GB` | 10 GB ～ 20 GB | 10 GB～20 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_20GBTo30GB` | 20 GB ～ 30 GB | 20 GB～30 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_30GBTo40GB` | 30 GB ～ 40 GB | 30 GB～40 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `Group_FileSize_40GBTo50GB` | 40 GB ～ 50 GB | 40 GB～50 GB | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `FilterItem_Location_Range` | 在 [{0}] ～ [{1}] 范围内 | 在 [{0}]～[{1}] 范围内 | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `FilterItem_Duration_Range` | 时长为 {0} ～ {1} | 时长为 {0}～{1} | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |
| `WebViewerWindow_CertificateValidityFormat` | {0} ～ {1} | {0}～{1} | Range punctuation: full-width ～ takes no surrounding spaces in Chinese, as already in the presets and port ranges (1～10 分钟, {0}～{1}) |

</details>

<details><summary>文法（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `LogConsole_CopyFailed` | 无法复制到剪贴板。请稍候再试 | 无法复制到剪贴板。请稍后再试。 | "请稍候再试" misuses 稍候 (= please hold on); the idiom is "请稍后再试". / Multi-sentence string: first sentence ends with 。 but the last does not; full sentences end with 。 |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 11 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | 正在加载候选值… | 正在加载候选值... |
| `MetadataComparisonDialog_LoadingKeys.Text` | 正在加载键列表… | 正在加载键列表... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | 移除 |
| `PropertyComparisonDialog_Error_CannotParseValue` | 无法将该值解析为 {0}。 | 无法解析该值。请检查输入格式。 |
| `Viewer_SearchingTitle.Text` | 正在搜索… | 正在搜索... |
| `StatusBar_Searching` | 正在搜索… | 正在搜索... |
| `StatusBar_SearchingItemCountFormat` | {0} 项（正在搜索…） | {0} 项（正在搜索...） |
| `Duplicate_Detecting.Text` | 正在检测… | 正在检测... |
| `WebViewerWeb_Loading` | 正在加载… | 正在加载... |
| `WebViewerWindow_ImportCertificateButton.Content` | 导入… | 导入... |
| `WebViewer_Status_Starting` | 正在启动… | 正在启动... |

</details>

<details><summary>見つけたが変えなかったもの（24 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `ExecutionConfigPage_Name` | 执行程序 is a calque of 実行プログラム and differs from the visible page name Config_Execution_Name 外部程序 | Key appears unused (page uses Config_Execution_Name); if it becomes used, change to 外部程序 |
| `FilterCreator_FilePath_Prefix.Text / _Suffix / FolderGroup_Prefix / _Suffix / Rate_Prefix / Tag_Prefix / Tag_Suffix` | Sentence fragments (文件路径中 … ：) only make sense in a specific control order | Keys are not referenced by any XAML/C#; left as is |
| `(file-wide) ...` | Ellipsis is mixed: "..." (31) and "…" (9) | Mirrors the Japanese source mix; should be unified in ja first, then all languages |
| `Repository_Header.Text` | 存储库 is a developer/VCS term for the Folder/Album/Tag source pane | Understandable and consistent; alternatives (来源/浏览) change meaning; needs product decision |
| `DuplicateDetector_WindowTitle / NavMenu_DuplicateDetector.Text` | 重复文件检测 vs 重复文件查找 for the same tool | Japanese source also differs (重複ファイル検出 / 重複ファイル検索); fix in source first |
| `FilterItem_Duration_Min / FilterItem_Duration_Max` | 时长为 {0} 及以上/及以下 differs in style from 大于或等于 used for rating/size | Grammatical and natural; Japanese also differs (以上 vs 以上). Taste-level |
| `Search_RemoveOrRow.*` | Remove this row = 删除此行 | Removing a search-condition row; 删除 is acceptable here and not ambiguous |
| `(register)` | Address form: file uses 您 6 times and 你 0 times. Microsoft modern zh-CN style prefers 你. | Kept 您 per file majority and brief (consistent within language); switching would be a language-wide style change. |
| `(ellipsis)` | Mix of "..." (31) and "…" (9) across the language. | Mirrors the Japanese source exactly; brief says keep consistent with source usage. Recommend unifying in ja first. |
| `ThumbnailConfigPage_ThumbnailSize.Text / ThumbnailConfigPage_LargeThumbnailSize.Text` | Half-width "(px)" — should become "（px）" to match my changes to FilterCreator_Resolution_*Placeholder. | In the A half (not my input); flagging for the A reviewer / merger. |
| `FolderManager_RemoveFolder.Text` | "删除此文件夹" for unregistering a folder; should be "移除此文件夹" to match my fix of FolderManager_DeleteConfirmation_Title. | In the A half; flagging for consistency at merge. |
| `Details_Property_ModifiedTime` | "编辑时间" while every other place uses 修改时间. | In the A half; flagging. |
| `TabViewModel_OtherTabsFormat` | "{0} 和其他 {1} 个选项卡" vs my Common_AndMoreCount "及其他 {0} 项"; both fine, could be aligned. | A half; both acceptable. |
| `WebViewerWeb_TypeImage / WebViewerWeb_ImageLoadFailed` | Web viewer uses 图片 while the desktop app uses 图像. | Mobile web context where 图片 is more natural; internally consistent within the web viewer. |
| `VideoPlayer_ClearAB.Text` | "清除 A-B 重复" — many Chinese players say "A-B 循环". | Current wording is understandable and in use; needs native preference check. |
| `Feedback_SubmitButton.Text` | en is Submit; "提交" is the common form-submit verb. | "发送" is consistent with window title 发送反馈 and status 正在发送; acceptable. |
| `FolderManager_DeleteConfirmation_Title` | Dialog primary button uses DialogButton_Delete ("删除") while the message now says 移除. | Needs a code change (use a Remove button string); see code_issues. |
| `(rule) ASCII-only bracket content` | B asked for full-width （） around ASCII-only content such as (px), (%). | Decided: zh-Hans uses full-width （） for every supplementary bracket, including ASCII-only content ((px), (%), (GitHub), (Twitter), (Archive), (v{0}), ({0}%)); half-width () stays only for keyboard-shortcut hints after a label ((F5), (Space), (Esc), (,), (.)) per the docs exemption. Already applied in the current files (ThumbnailConfigPage_*Size, FilterCreator_Resolution_*Placeholder, VideoBulkThumbnailConfig_Percentage, etc.); a full scan found no remaining violations. |
| `(check) 编辑时间 / 关键字 / 静止图像` | Cross-half notes: 修改时间, 关键词, 截图 everywhere. | Full scan: no 编辑时间, 关键字 or 静止 left. Feedback_ScreenshotLabel 屏幕截图 is a screen capture (different concept), kept. |
| `Search_RemoveOrRow.* / SortManager_RemoveSortItemButton / FilterManager_RemoveFilterItemButton / Common_Delete_ToolTip` | 删除 for removing rows/items. | These delete a search row, a sort/filter rule or a tag alias (the item itself ceases to exist; ja/en Delete or 削除). 移除 is used where something is taken off a list but kept elsewhere (folder unregister, extension, program, tag from files, screenshot attachment, file from database). |
| `Repository_Header.Text` | 存储库 is a developer term. | Product decision (A reviewer); unchanged. |
| `FileChangeSync_FilterRadioButtons.Header` | 显示筛选器 (literal 表示フィルター) can be read as the verb phrase 'show filters'. | Understandable as a header above the radio buttons; possible alternative 显示 or 筛选 needs native preference check. |
| `(register) 您` | 6 occurrences of 您, 0 of 你. | Consistent across both halves; kept. |
| `TabViewModel_OtherTabsFormat / Common_AndMoreCount` | 和其他 vs 及其他. | Different contexts, both natural. |

</details>

## 繁体字中国語 (`zh-Hant`)

修正 118 件（うちネイティブ確認推奨 26 件、⚠ 印）。

<details><summary>誤訳・文脈違い（3 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Feedback_Category_Other` | 問題/其他 | 疑問/其他 | 問題 reads as "problem" in zh-TW, overlapping with the 錯誤回報 option; 疑問 clearly means "question" |
| `VideoPlayer_ClearAB.Text` (UI) | 清除 A-B 重複 | 清除 A-B 重複播放 | "A-B 重複" alone reads as "A-B duplicate" (重複 is used for duplicate detection in this app); A-B repeat is 重複播放 |
| `WebViewerWeb_LoginDescription` | 請輸入電腦上 MediaDeck 設定（Web 檢視器）中顯示的 6 位數 PIN。 | 請輸入電腦上 MediaDeck「Web 檢視器」視窗中顯示的 6 位數 PIN。 | The PIN is shown in the Web viewer window (ja 「Web ビューア」ウィンドウ; window title WebViewerWindow_Title = Web 檢視器), not in MediaDeck settings (the en source is wrong here). Window names are quoted with 「」 like 「關於 MediaDeck」視窗. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（11 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `DialogButton_OK` | OK | 確定 | Windows zh-TW dialog OK button is 確定, not the English "OK" (Microsoft zh-TW terminology). |
| `TabRenameDialog.PrimaryButtonText` | OK | 確定 | Windows zh-TW dialog OK button is 確定, not the English "OK" (Microsoft zh-TW terminology). |
| `MetadataComparisonDialog.PrimaryButtonText` | OK | 確定 | Windows zh-TW dialog OK button is 確定, not the English "OK" (Microsoft zh-TW terminology). |
| `FolderRepository_IncludeSubDirectories.Content` | 包含子目錄 | 包含子資料夾 | Windows UI says 子資料夾; app uses 子資料夾 elsewhere (SearchToken_IncludeSubFolders, FolderManager_GroupSubfolders). 子目錄 is developer jargon. |
| `Config_Environment_Theme_Default` | 依照系統設定 | 使用系統設定 | Windows/Microsoft apps in zh-TW label the follow-system theme option 使用系統設定; also parallels 使用 Windows 設定 for accent color. |
| ⚠ `FilterCreator_Resolution_PresetLabel.Text` | 預設: | 預設集: | 預設 means "default" elsewhere in this app (e.g. （預設）, 預設工具) and in Windows; a label "預設:" before preset buttons reads as "Default:". 預設集 is the common zh-TW term for presets |
| ⚠ `FilterCreator_Duration_PresetLabel.Text` | 預設: | 預設集: | Same as FilterCreator_Resolution_PresetLabel: avoid reading as "Default:" |
| `BackgroundTask_StatusIdle` | 等待中 | 閒置 | Idle status is 閒置 in Microsoft zh-TW; 等待中 implies the task is queued/waiting |
| ⚠ `StatusBar_DisplayOptions.ToolTipService.ToolTip` | 疊加在縮圖上的資訊 | 覆疊在縮圖上的資訊 | Overlay is 覆疊 in Microsoft zh-TW terminology; 疊加 is mainland-leaning. Kept consistent with the Overlay menu item |
| ⚠ `StatusBar_OverlayMenuItem.Text` | 疊加 | 覆疊 | Overlay is 覆疊 in Microsoft zh-TW terminology (e.g. Xbox Game Bar 覆疊); 疊加 is mainland-leaning |
| ⚠ `UiConfigPage_ShowFilterInToolbarDescription.Text` | 關閉時會顯示在左窗格中。在工具列中，可從按鈕開啟清單進行選擇，套用中的篩選會以標籤片顯示。 | 關閉時會顯示在左窗格中。在工具列中，可從按鈕開啟清單進行選擇，套用中的篩選會以方塊顯示。 | 標籤片 is not a real term and collides with 標籤 (Tag), a core concept of this app; chips are rendered 方塊 (cf. Google zh-TW 資訊方塊) |

</details>

<details><summary>言語内の不統一・参照先との食い違い（12 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `EnvironmentConfigPage_SectionDescription.Text` | 選擇應用程式的佈景主題與系統背景材質 | 選擇應用程式的佈景主題與背景效果 | The setting below is labelled 背景效果 (EnvironmentConfigPage_SystemBackdropLabel); "系統背景材質" names the same thing differently. |
| `TagManager_Detail.Text` | 詳細資料 | 描述 | This is the tag description field (XAML comment 詳細説明); NewTagDialog and Details pane call the same field 描述. "詳細資料" is the Windows term for the Details pane. |
| `TagManager_DetailInput.PlaceholderText` | 輸入詳細資料 | 輸入描述 | Match TagManager_Detail and NewTagDialog_DescriptionInput (輸入描述). |
| `FileChangeFilter_Renamed` | 已變更 | 已重新命名 | Filter radio button must match the card badge FileChangeType_Renamed (已重新命名) per localization.md; Renamed = same-volume relocation (FileRelocator.cs:267). |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | 檔案變更監視無法跟上。若要反映最新狀態，請手動重新載入資料夾。 | 部分檔案變更未能即時偵測。若要反映最新狀態，請手動掃描資料夾。 | "檔案變更監視無法跟上" is a literal rendering; also the folder reload action in the UI is labeled 掃描 (FolderManager_ScanThisFolder/ScanAll), not 重新載入 |
| `WebViewerWeb_TypeArchive` | 壓縮檔 | 封存檔 | Glossary and all other strings (Group_MediaType_Archive, About_Description, thumbnail settings) use 封存檔; same media-type filter must not switch to 壓縮檔 in the web viewer |
| `WebViewerWindow_Notice.Message` | 可以從智慧型手機或平板電腦的瀏覽器瀏覽媒體庫。請僅在家用網路等可信任的網路中使用。只有同一區域網路內的裝置才能連線。 | 可以從智慧型手機或平板電腦的瀏覽器瀏覽媒體櫃。請僅在家用網路等可信任的網路中使用。只有同一區域網路內的裝置才能連線。 | "Library" is 媒體櫃 elsewhere (Viewer_DropToRegister_Caption, Viewer_AddFolderDialog_*, ExecConfig_InternalDescription; also Microsoft zh-TW term) |
| `WebViewerWindow_NoPinNotice.Message` | 同一區域網路內知道 URL 的任何人都可以瀏覽您的媒體庫。 | 同一區域網路內知道 URL 的任何人都可以瀏覽您的媒體櫃。 | "Library" is 媒體櫃 elsewhere in zh-Hant |
| `LogConsole_CopyFailed` | 無法複製到剪貼簿。請稍候再試一次 | 無法複製到剪貼簿。請稍後再試一次。 | 稍候 (wait a moment) vs 稍後 (later): every other retry message in zh-Hant uses 請稍後再試一次; also missing the final 。 after an internal 。. |
| `FilterCreator_Duration_Title` | 播放時間 | 播放時間篩選 | All other FilterCreator_*_Title values end with 篩選 (解析度篩選, 標籤篩選…); ja 再生時間フィルター, en Duration filter. |
| `FilterCreator_Location_Title` | 座標篩選 | 位置資訊篩選 | Same filter's ShortTitle (FilterCreator_Location_ShortTitle) is 位置資訊; ja 位置情報フィルター. Title and short title of one filter category should name the same concept. |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | 執行類型 | 執行方式 | ja uses 実行方法 for both this label and [Main] ExecConfig_ExecutionType.Header (執行方式); same field should not switch between 執行方式 and 執行類型. |

</details>

<details><summary>不自然・直訳調の表現（39 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Viewer_AddFolderDialog_Content` | 這些項目不在媒體櫃的位置中，將新增並掃描下列資料夾。⏎⏎{0} | 這些項目位於媒體櫃以外的位置，因此將新增並掃描下列資料夾。⏎⏎{0} | "不在媒體櫃的位置中" is literal/awkward; state the cause (outside the library) and consequence naturally. |
| ⚠ `Statistics_CleanupHeader.Text` | 整理狀況 | 整理狀態 | "整理狀況" is a Japanese calque (整理状況); 狀態 is the usual word for a status section header in Taiwan UI. |
| ⚠ `About_OpenAppDataDirectory.Text` | 開啟資料資料夾 | 開啟資料儲存位置 | "開啟資料資料夾" repeats 資料 and reads like a typo; "資料儲存位置" is natural and still clearly opens the data folder. |
| ⚠ `EnvironmentConfigPage_OpenAppDataDirectory.Text` | 開啟資料資料夾 | 開啟資料儲存位置 | Same as About_OpenAppDataDirectory: avoid the stuttering "資料資料夾"; keep both buttons identical. |
| ⚠ `CloseWindowDialog.SecondaryButtonText` | 不移動並關閉 | 直接關閉 | "不移動並關閉" is a literal rendering; "直接關閉" is the natural button label next to 移至其他視窗 / 取消. |
| ⚠ `Config_Environment_Description` | 進行佈景主題等應用程式環境設定 | 設定佈景主題等應用程式環境 | "進行…設定" is translationese from 〜設定を行います; Settings descriptions in zh-TW start with the verb 設定. |
| ⚠ `Config_Ui_Description` | 進行索引標籤操作與顯示等 UI 相關設定 | 設定索引標籤的操作與顯示等 UI 相關選項 | "進行…設定" is translationese from 〜設定を行います; use the verb 設定 directly. |
| ⚠ `UiConfigPage_TabSectionDescription.Text` | 進行索引標籤顯示與關閉操作的相關設定 | 設定索引標籤的顯示與關閉方式 | "進行…的相關設定" is translationese; direct, concise wording. |
| ⚠ `UiConfigPage_ShowTabCloseButtonDescription.Text` | 關閉後會隱藏索引標籤的關閉按鈕，可避免誤關索引標籤（仍可從右鍵選單關閉） | 關閉此選項會隱藏索引標籤上的關閉按鈕，以免誤關索引標籤（仍可從右鍵選單關閉） | "關閉後會隱藏…關閉按鈕" is ambiguous (關閉 what?); make it clear the toggle is being turned off. |
| ⚠ `FilterCreator_Exists_Title` | 存在篩選 | 檔案存在篩選 | "存在篩選" is unclear on its own (exists what?); the filter tests whether the file exists. |
| ⚠ `ThumbnailConfigPage_CreateLargeThumbnail.Text` | 建立大型縮圖（圖片以外） | 建立大型縮圖（圖片除外） | "圖片以外" is a calque of 画像以外; "圖片除外" is the natural way to say non-image media only. |
| ⚠ `BulkThumbnailRegeneration_RunStatus_Ready` | 已可執行 | 準備就緒 | "已可執行" is stiff; 準備就緒 is the standard ready status in zh-TW UI. |
| ⚠ `BulkThumbnailRegeneration_RunStatus_Completed` | 已全部重新產生完成 | 已完成所有重新產生作業 | "已全部重新產生完成" is ungrammatical (redundant 已…完成 with 全部 misplaced). |
| ⚠ `FileChangeSync_Description.Text` | 偵測到外部的檔案移動或刪除。 | 偵測到在外部移動或刪除的檔案。 | "偵測到外部的檔案移動或刪除" is a literal noun-stack; rephrase naturally. |
| `UpdateNotification_Heading.Text` | 有新版本的 MediaDeck 可用 | MediaDeck 有新版本可用 | "有新版本的 MediaDeck 可用" is translationese; natural word order puts the product first |
| `UpdateAvailableNotification_Message` | 有新版本的 MediaDeck 可用。可從標題列的更新按鈕進行更新。 | MediaDeck 有新版本可用。可從標題列的更新按鈕進行更新。 | Same translationese as UpdateNotification_Heading; aligned wording |
| `UpdateNotification_Status_FailedNotWritable` | 由於無法寫入 MediaDeck 的資料夾，因此無法套用更新。請將其移至可寫入的資料夾，或從下載頁面手動更新。 | 由於無法寫入 MediaDeck 的資料夾，因此無法套用更新。請將 MediaDeck 移至可寫入的資料夾，或從下載頁面手動更新。 | "請將其移至" has an ambiguous referent (could read as the folder); name MediaDeck explicitly as the source does |
| `EnvironmentConfigPage_UpdateSectionDescription.Text` | 進行應用程式更新檢查的相關設定 | 設定應用程式的更新檢查 | "進行…的相關設定" is a wordy literal rendering of 設定を行います; a native description just says what you configure |
| ⚠ `Common_AndMoreCount` | 其他 {0} 個 | 及其他 {0} 項 | Appended to a filter/sort summary ("圖片 其他 1 個" reads broken); "及其他 N 項" is the natural "+N more" with the right classifier for rules/items |
| `Filter_EmptyMessage.Text` | 尚未登錄任何篩選條件 | 尚未建立任何篩選條件 | 登錄 (register/log in) is unnatural for filter conditions, which users create (button: 建立篩選) |
| `FilterCreator_Duration_PresetUnder1m.Content` | ～1 分鐘 | 1 分鐘以內 | Leading "～1 分鐘" for "up to 1 minute" is a Japanese convention; in Chinese ～ is only a range separator |
| `FilterCreator_Duration_Preset1hPlus.Content` | 1 小時～ | 1 小時以上 | Trailing "1 小時～" for "1 hour or more" is a Japanese convention; Chinese uses 以上 |
| ⚠ `FilterCreator_Exists_ShortTitle` | 存在 | 檔案存在 | A bare 存在 as a filter category name reads oddly; the category filters on whether the file exists on disk |
| `Group_FileSize_Under100KB` | ～100 KB | 未滿 100 KB | Leading ～ for "under" is Japanese convention; matches 未滿 used in Group_Resolution_Tiny |
| `Group_FileSize_50GBPlus` | 50 GB～ | 50 GB 以上 | Trailing ～ for "or more" is Japanese convention; Chinese uses 以上 |
| `Group_Resolution_SD` | SD (480p～) | SD（480p 以上） | "(480p～)" uses the Japanese trailing-tilde convention for "or more"; Chinese uses 以上 (full-width parentheses then apply since the content contains Chinese) |
| `Group_Resolution_HD` | HD (720p～) | HD（720p 以上） | "(480p～)" uses the Japanese trailing-tilde convention for "or more"; Chinese uses 以上 (full-width parentheses then apply since the content contains Chinese) |
| `Group_Resolution_FullHD` | Full HD (1080p～) | Full HD（1080p 以上） | "(480p～)" uses the Japanese trailing-tilde convention for "or more"; Chinese uses 以上 (full-width parentheses then apply since the content contains Chinese) |
| `Group_Resolution_WQHD` | WQHD (1440p～) | WQHD（1440p 以上） | "(480p～)" uses the Japanese trailing-tilde convention for "or more"; Chinese uses 以上 (full-width parentheses then apply since the content contains Chinese) |
| `Group_Resolution_4K` | 4K (2160p～) | 4K（2160p 以上） | "(480p～)" uses the Japanese trailing-tilde convention for "or more"; Chinese uses 以上 (full-width parentheses then apply since the content contains Chinese) |
| `Group_Resolution_8K` | 8K 以上 (4320p～) | 8K（4320p 以上） | Trailing ～ for "or more" is a Japanese convention; using 以上 inside the parentheses avoids the redundant "8K 以上 (…以上)" |
| `Group_Duration_Under1Min` | ～1 分鐘 | 未滿 1 分鐘 | Leading ～ for "under" is Japanese convention; Chinese uses 未滿 |
| `Group_Duration_24HoursPlus` | 24 小時～ | 24 小時以上 | Trailing ～ for "or more" is Japanese convention; Chinese uses 以上 |
| `FileReadProblem_Unreadable_Single` | 無法讀取「{0}」的內容，因此已以錯誤狀態登錄。 | 無法讀取「{0}」的內容，因此已將其登錄為錯誤狀態。 | "因此已以錯誤狀態登錄" (已以) is awkward literal phrasing |
| `FileReadProblem_Unreadable_Multiple` | 無法讀取「{1}」等 {0} 個檔案的內容，因此已以錯誤狀態登錄。 | 無法讀取「{1}」等 {0} 個檔案的內容，因此已將這些檔案登錄為錯誤狀態。 | "因此已以錯誤狀態登錄" (已以) is awkward literal phrasing |
| `FileRelocator_MoveFailed_Title` | 無法移動 | 無法移動檔案 | A bare 無法移動 as a dialog title lacks an object; en "Could not move files" |
| `LogConsole_DetailTextBox.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | 選取之記錄的詳細資料 | 所選記錄的詳細資料 | "選取之記錄" uses stiff classical 之; 所選記錄 is the natural UI phrasing |
| `WebViewerWeb_CopyExternalUrl` | 複製外部播放器用的 URL | 複製供外部播放器使用的 URL | "外部播放器用的" mirrors Japanese 用; natural Chinese is 供…使用的 |
| `WebViewerWindow_QrCodeDescription.Text` | 需要 PIN 時，掃描後會以已登入狀態開啟。請勿給他人看。 | 需要 PIN 時，掃描後會以已登入狀態開啟。請勿讓他人看到此 QR 碼。 | "請勿給他人看" is colloquial and object-less; state what must not be shown |

</details>

<details><summary>記号・括弧・スペース（42 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `NavMenu_SyncNotificationFormat` | 檔案變更 ({0}) | 檔案變更（{0}） | Supplementary parentheses are full-width in zh-Hant per localization.md table (half-width only for shortcut keys such as (F5)). |
| `About_SourceCodeLink.Content` | 原始程式碼 (GitHub) | 原始程式碼（GitHub） | Supplementary parentheses are full-width in zh-Hant per localization.md table. |
| ⚠ `Details_MultipleValues.Text` | (多個值) | （多個值） | Supplementary parentheses are full-width in zh-Hant per localization.md table. |
| `ExecConfig_ToolName.PlaceholderText` | 工具名稱 (例如: VLC) | 工具名稱（例如: VLC） | Full-width supplementary parentheses per doc table; matches NewAlbumDialog_PathLabel style （選填。例如: …）. The [UI] duplicate key of the same name should get the same value. |
| `ThumbnailConfigPage_ThumbnailSize.Text` | 小型縮圖建立大小 (px) | 小型縮圖建立大小（px） | Full-width supplementary parentheses per doc table; matches 顯示間隔（秒）. |
| `ThumbnailConfigPage_LargeThumbnailSize.Text` | 大型縮圖建立大小 (px) | 大型縮圖建立大小（px） | Full-width supplementary parentheses per doc table; matches 顯示間隔（秒）. |
| `FolderRepository_EmptyNoFoldersDescription.Text` | 請從資料夾管理新增要管理的資料夾。 | 請從「資料夾管理」新增要管理的資料夾。 | Window/screen names are quoted with 「」 in zh-Hant per doc table; without quotes the window name blends into the sentence. |
| `FolderRepository_EmptyNoMediaDescription.Text` | 請從資料夾管理掃描已登錄的資料夾。 | 請從「資料夾管理」掃描已登錄的資料夾。 | Window/screen names are quoted with 「」 in zh-Hant per doc table. |
| `FileChangeSync_OldPathLabel.Text` | 變更前： | 變更前: | zh-Hant uses half-width colon per doc table; other labels (顯示中:, 目的地視窗:) use half-width. |
| `FileChangeSync_NewPathLabel.Text` | 變更後： | 變更後: | zh-Hant uses half-width colon per doc table. |
| `Viewer_ContextDefaultSuffix` |  (預設) | （預設） | zh-Hant supplementary parentheses are full-width per docs table; no space needed before full-width parenthesis in Chinese |
| `FilterCreator_Duration_MinPlaceholder.PlaceholderText` | 最小 (例如: 1:00) | 最小（例如: 1:00） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `FilterCreator_Duration_MaxPlaceholder.PlaceholderText` | 最大 (例如: 10:00) | 最大（例如: 10:00） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `FilterCreator_Rate_SetZero.Content` | 0 (未評等) | 0（未評等） | Full-width parentheses per docs table; also matches its own tooltip 將評等設為 0（未評等） |
| `Group_Resolution_Tiny` | 極小 (未滿 480p) | 極小（未滿 480p） | Full-width parentheses for supplementary text containing Chinese per docs table |
| `ExecConfig_ToolName.PlaceholderText` (UI) | 工具名稱 (例如: VLC) | 工具名稱（例如: VLC） | Supplementary parentheses containing Chinese text are full-width per docs table ([Main] copy of this key should match) |
| `ArchiveBulkThumbnailConfig_EntryIndex.Header` (UI) | 項目編號 (從 1 開始) | 項目編號（從 1 開始） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `FolderGroupBulkThumbnailConfig_ItemIndex.Header` (UI) | 項目編號 (從 1 開始) | 項目編號（從 1 開始） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `PdfBulkThumbnailConfig_PageNumber.Header` (UI) | 頁碼 (從 1 開始) | 頁碼（從 1 開始） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `VideoBulkThumbnailConfig_Seconds.Header` (UI) | 位置 (秒) | 位置（秒） | Supplementary parentheses containing Chinese text are full-width per docs table |
| `Feedback_ContactTextBox.PlaceholderText` | 電子郵件地址、X (Twitter)/GitHub 帳戶等 | 電子郵件地址、X（Twitter）/GitHub 帳戶等 | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `NavMenu_UpdateAvailableFormat` | 更新 (v{0}) | 更新（v{0}） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `NavMenu_UpdateNotification_ToolTipFormat` | 有新版本 (v{0}) 可用。按一下即可查看詳細資料。 | 有新版本（v{0}）可用。按一下即可查看詳細資料。 | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `UpdateNotification_Status_DownloadingFormat` | 正在下載更新... ({0}%) | 正在下載更新...（{0}%） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `UpdateResult_NotAppliedFormat` | 無法套用上次的更新 (v{0})。請從更新通知再試一次，或從下載頁面手動更新。 | 無法套用上次的更新（v{0}）。請從更新通知再試一次，或從下載頁面手動更新。 | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `About_UpdateStatus_AvailableFormat` | 有新版本 (v{0}) 可用。 | 有新版本（v{0}）可用。 | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `FilterCreator_Rate_Unrated` | 未評等 (0) | 未評等（0） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `Group_Rate_Unrated` | 未評等 (0) | 未評等（0） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `FilterCreator_Resolution_WidthPlaceholder.PlaceholderText` | 寬度 (px) | 寬度（px） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `FilterCreator_Resolution_HeightPlaceholder.PlaceholderText` | 高度 (px) | 高度（px） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `ArchiveBulkThumbnailConfig_Title.Text` (UI) | 封存檔 (Archive) | 封存檔（Archive） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `FolderGroupBulkThumbnailConfig_Title.Text` (UI) | 資料夾群組 (FolderGroup) | 資料夾群組（FolderGroup） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `ImageBulkThumbnailConfig_Title.Text` (UI) | 圖片 (Image) | 圖片（Image） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `VideoBulkThumbnailConfig_Title.Text` (UI) | 影片 (Video) | 影片（Video） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `VideoBulkThumbnailConfig_Percentage.Header` (UI) | 位置 (%) | 位置（%） | Cross-half: one parenthesis rule for the whole language per docs/localization.md: full-width （） for all supplementary asides, also when the content is ASCII-only (units, version numbers, English glosses) - matches A-half （px）/（GitHub）/（GPL-3.0-only） and zh-Hans; half-width kept only for keyboard shortcuts such as (F5)/(Space)/(,). |
| `NewAlbumDialog_PathLabel.Text` | 相簿路徑（選填。例如: 旅行/2024） | 相簿路徑（選填，例如: 旅行/2024） | A Japanese-style full stop inside a short parenthetical label (ja 「任意。例: …」); Chinese separates the parts of an aside with a comma (zh-Hans also uses ，). |
| `RenameAlbumDialog_PathLabel.Text` | 相簿路徑（選填。例如: 旅行/2024） | 相簿路徑（選填，例如: 旅行/2024） | A Japanese-style full stop inside a short parenthetical label (ja 「任意。例: …」); Chinese separates the parts of an aside with a comma (zh-Hans also uses ，). Kept identical to NewAlbumDialog_PathLabel. |
| `Execution_Help_Ext.Text` | 副檔名（含點號。例如: .jpg） | 副檔名（含點號，例如: .jpg） | A Japanese-style full stop inside a short parenthetical label (ja 「任意。例: …」); Chinese separates the parts of an aside with a comma (zh-Hans also uses ，). |
| `TagRepository_TagButton.ToolTipService.ToolTip` | 按一下可切換至此標籤，Ctrl+按一下可加入 AND 條件。將項目拖放到這裡即可加上標籤 | 按一下可切換至此標籤，Ctrl+按一下可加入 AND 條件。將項目拖放到這裡即可加上標籤。 | Multi-sentence string has internal 。 but no final 。 (ja ends with 。); other multi-sentence messages in zh-Hant end with 。. |
| `StatusBar_LogErrors_ToolTipFormat` | 已記錄 {0} 個錯誤。按一下即可開啟記錄主控台 | 已記錄 {0} 個錯誤。按一下即可開啟記錄主控台。 | Multi-sentence string has internal 。 but no final 。 (ja ends with 。); other multi-sentence messages in zh-Hant end with 。. Also matches NavMenu_SyncNotification_ToolTipFormat (…按一下即可查看。). |
| `WebViewerWindow_HttpsDescription.Text` | 加密通訊。需要憑證 | 加密通訊。需要憑證。 | Multi-sentence string has internal 。 but no final 。 (ja ends with 。); other multi-sentence messages in zh-Hant end with 。. |
| `EnvironmentConfigPage_RestartNotice.Message` | 佈景主題、輔色與背景效果的變更會立即套用 | 佈景主題、輔色與背景效果的變更會立即套用。 | InfoBar message is a full sentence (ja ends with 。); other InfoBar messages in zh-Hant end with 。. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 11 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | 正在載入候選值… | 正在載入候選值... |
| `MetadataComparisonDialog_LoadingKeys.Text` | 正在載入索引鍵清單… | 正在載入索引鍵清單... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | 移除 |
| `PropertyComparisonDialog_Error_CannotParseValue` | 無法將值解譯為 {0}。 | 無法解譯此值。請檢查輸入格式。 |
| `Viewer_SearchingTitle.Text` | 正在搜尋… | 正在搜尋... |
| `StatusBar_Searching` | 正在搜尋… | 正在搜尋... |
| `StatusBar_SearchingItemCountFormat` | {0} 個項目（正在搜尋…） | {0} 個項目（正在搜尋...） |
| `Duplicate_Detecting.Text` | 正在偵測… | 正在偵測... |
| `WebViewerWeb_Loading` | 正在載入… | 正在載入... |
| `WebViewerWindow_ImportCertificateButton.Content` | 匯入… | 匯入... |
| `WebViewer_Status_Starting` | 正在啟動… | 正在啟動... |

</details>

<details><summary>見つけたが変えなかったもの（22 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `FilterCreator_FilePath_Prefix.Text / FilterCreator_FilePath_Suffix.Text / FilterCreator_Tag_Prefix.Text / FilterCreator_Tag_Suffix.Text / FilterCreator_FolderGroup_Prefix.Text / FilterCreator_FolderGroup_Suffix.Text / FilterCreator_Rate_Prefix.Text / FilterCreator_FolderGroup_Include / FilterCreator_FolderGroup_Exclude` | Prefix/suffix fragments (e.g. suffix "：" with full-width colon, "檔案路徑 … ：") would read oddly if shown. | No usage found in XAML/C# (legacy keys); layout unknown, so not worth retranslating. Consider deleting the keys. |
| `RenameAlbumDialog.PrimaryButtonText / RenameFileDialog.PrimaryButtonText` | Button says 變更 (from ja 変更) while the dialog title is 重新命名…; Microsoft would usually label it 重新命名. | 變更 is acceptable and matches the source; taste-level. |
| `RenameAlbumDialog_Error_UnderSource` | "無法將相簿移至其本身之下。" is slightly stiff. | Understandable and accurate; no clearly better standard phrasing. |
| `AlbumRepository_ContextCreateAlbum.Text / NewAlbumDialog.Title vs AlbumRepository_CreateAlbum.Text` | Menu/dialog use 新增相簿 while empty-state button uses 建立相簿. | Menu item and the dialog it opens match each other; both verbs are acceptable in zh-TW. |
| `FolderManager_ScanCompleteSuffix.Text / FolderManager_ItemCountSuffix.Text` | Leading space in value plus XAML Run whitespace/Margin may give a double gap; "3/10 個已完成" word order is not ideal (Chinese would prefer 已完成 3/10). | Needs real-device check; word order cannot change without XAML change. |
| `ExecConfig_ToolName.PlaceholderText ([UI] duplicate) and other [UI]/second-half keys with half-width supplementary parentheses` | Second half and [UI] project still use half-width "( )" for supplementary text (e.g. Viewer_ContextDefaultSuffix, FilterCreator_*Placeholder, Group_Resolution_*, *BulkThumbnailConfig_*). | Outside this file (B half); should be converted the same way for consistency. |
| `WebViewerWindow_Notice.Message / WebViewerWindow_NoPinNotice.Message (B half)` | Use 媒體庫 while all other strings use 媒體櫃 for "library". | Outside this file (B half); should be unified to 媒體櫃. |
| `Repository_Header.Text` | "存放庫" is the Microsoft term for a code repository; here it labels the side pane of sources (folders/albums/tags). | Matches source term リポジトリ and MS glossary; a rename (e.g. 來源) would be a product decision. |
| `FilterCreator_Resolution_WidthPlaceholder.PlaceholderText / HeightPlaceholder, Group_Rate_Unrated, FilterCreator_Rate_Unrated, VideoBulkThumbnailConfig_Percentage.Header, ArchiveBulkThumbnailConfig_Title etc.` | Half-width parentheses | Content inside is ASCII only (px, %, 0, Archive, v{0}); kept half-width like other code/unit notations, consistent with existing majority. Only parentheses containing Chinese text were converted to full-width. |
| `WebViewerWindow_HostNameMismatch` | 反向代理 vs Microsoft zh-TW "反向 Proxy" | 反向代理 is widely used and understood by Taiwanese tech users; acceptable either way. |
| `ThumbnailPicker_ErrorInfoBar.Message and other "詳細資訊請查看記錄。" strings` | Could be phrased in Microsoft style "如需詳細資訊，請查看記錄。" | Current phrasing is natural enough and used consistently across many keys; taste-level. |
| `WebViewerWindow_StartOnLaunchLabel.Text` | "MediaDeck 啟動時啟動伺服器" repeats 啟動 | Understandable and accurate; alternatives are not clearly better. |
| `Viewer_ContextCreateNewAlbum` | 新增相簿 next to 新增至相簿 in the same menu | 新增相簿 is the established term in this language (NewAlbumDialog.Title, AlbumRepository_ContextCreateAlbum); changing needs a language-wide decision. |
| `Group_Duration_1MinTo5Min etc. / Group_FileSize ranges` | Spaces around ～ ("1 分鐘 ～ 5 分鐘") while FilterCreator presets have none ("1～10 分鐘") | Mirrors the Japanese source spacing in each list; each list is internally consistent. |
| `ExecConfig_* ([Main] vs [UI])` | Cross-half note: [Main] and [UI] copies must match. | Verified: all seven shared ExecConfig_* keys (ToolName/FilePath/Args PlaceholderText and ToolTip, InternalDescription) are byte-identical in [Main] and [UI]; ExecConfig_ToolName.PlaceholderText is 工具名稱（例如: VLC） in both. No change needed. |
| `(whole language) 媒體庫 / 子目錄 / OK / 描述 / 預設集 / ～` | Cross-half glossary checks. | Verified across all 1,321 values: no 媒體庫 left (媒體櫃 everywhere), no 子目錄 (子資料夾 everywhere), OK buttons are 確定, tag/category description field is 描述 everywhere, 預設集 only on the two preset labels and 預設 only for default, and every remaining ～ is a true range (1～10 分鐘, 100 KB ～ 1 MB, {0} ～ {1}, 1024～65535) - no Japanese leading/trailing ～ for under/or-more remains. No 你, no full-width colon except in unused keys, no CJK/Latin spacing violations. |
| `DetailViewer_StartSlideshow / Slideshow_* / VideoPlayer_FramePrev / VideoPlayer_FrameNext tooltips` | Half-width (F5)/(Space)/(Esc)/(,)/(.) | Keyboard-shortcut annotations stay half-width per the note under the docs punctuation table. |
| `FilterCreator_FilePath_Suffix.Text / FilterCreator_Tag_Suffix.Text` | Full-width colon ： contrary to the zh-Hant half-width colon rule. | Keys have no usage in XAML/C# (dead keys, as reviewer A noted); layout of the suffix unknown. Fix or delete when the keys are cleaned up. |
| `FilterItem_Location_Range` | [{0}] ～ [{1}] uses square brackets, which zh-Hant otherwise reserves for button names. | Mirrors the source notation for coordinate pairs (code-like value); changing to 「」 is not clearly better. |
| `ExecConfig_Args.ToolTipService.ToolTip / Execution_Help_Expander.Header / Execution_Help_Intro.Text (選用) vs other labels (選填)` | Two words for 'optional'. | The Japanese source also distinguishes オプション (arguments) from 任意 (form fields); both words are standard in zh-TW. Taste-level. |
| `Group_Duration_* / Group_FileSize_* vs FilterCreator_Duration_Preset*` | Spaces around ～ in group labels but not in presets. | Each list mirrors its source spacing and is internally consistent (as reviewer B decided). |
| `SortItemKey_Location` | 座標 while FilterCreator_Location_ShortTitle is 位置資訊 (ja 位置情報 for both). | Different screen (sort keys); for sorting, 座標 is accurate. Left as is. |

</details>

## 韓国語 (`ko`)

修正 151 件（うちネイティブ確認推奨 19 件、⚠ 印）。

<details><summary>誤訳・文脈違い（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `FolderManager_RemoveFolder.Text` | 이 폴더 삭제 | 이 폴더 제거 | The command only removes the folder from MediaDeck's managed list (FolderManagerView.xaml.cs: 管理対象から外します); "삭제" suggests deleting the folder from disk. Microsoft Korean uses 제거 for removing an item from a list (cf. 데이터베이스에서 제거). |
| ⚠ `ViewerType_Detail` | 자세히 | 상세 보기 | In Windows Explorer '자세히' is the columned Details list view, which here corresponds to ViewerType_List; the Detail viewer is a single large item preview, so '자세히' misleads |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（21 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Details_Property_LastAccessTime` | 마지막 액세스 날짜 | 액세스한 날짜 | Windows Explorer's Korean property name for Date accessed is "액세스한 날짜"; also parallels the app's "수정한 날짜"/"만든 날짜" (Explorer terms). |
| `SearchProperty_LastAccessTime` | 마지막 액세스 날짜 | 액세스한 날짜 | Windows Explorer's Korean property name for Date accessed is "액세스한 날짜"; also parallels the app's "수정한 날짜"/"만든 날짜" (Explorer terms). |
| `SortItemKey_LastAccessTime` | 마지막 액세스 날짜 | 액세스한 날짜 | Windows Explorer's Korean property name for Date accessed is "액세스한 날짜"; also parallels the app's "수정한 날짜"/"만든 날짜" (Explorer terms). |
| `RenameAlbumDialog.PrimaryButtonText` | 바꾸기 | 이름 바꾸기 | Bare "바꾸기" is Microsoft's Korean term for Replace; the Rename dialog's commit button should read "이름 바꾸기" (Microsoft term for Rename), matching the dialog title. |
| `RenameFileDialog.PrimaryButtonText` | 바꾸기 | 이름 바꾸기 | Bare "바꾸기" is Microsoft's Korean term for Replace; the Rename dialog's commit button should read "이름 바꾸기" (Microsoft term for Rename), matching the dialog title. |
| `FilterCreator_Resolution_PresetLabel.Text` | 기본 설정: | 사전 설정: | '기본 설정' means default settings/preferences in Microsoft Korean (and is used that way elsewhere in this app); preset is '사전 설정' |
| `FilterCreator_Duration_PresetLabel.Text` | 기본 설정: | 사전 설정: | '기본 설정' means default settings/preferences; preset is '사전 설정' |
| ⚠ `VideoPlayer_SnapshotSaved` | 정지 이미지를 저장했습니다: {0} | 스냅샷을 저장했습니다: {0} | '정지 이미지' is a calque of 静止画; Korean video players call a saved frame '스냅샷' (kept consistent with VideoPlayer_SaveSnapshot) |
| ⚠ `VideoPlayer_SnapshotFailed` | 정지 이미지를 저장할 수 없습니다 | 스냅샷을 저장할 수 없습니다 | Same term change as VideoPlayer_SaveSnapshot |
| ⚠ `VideoPlayer_SaveSnapshot.Text` (UI) | 정지 이미지 저장 | 스냅샷 저장 | '정지 이미지' is a calque of 静止画; '스냅샷' is the usual Korean video-player term |
| `WebViewerWeb_SuggestionsLabel` | 검색 추천 | 검색 제안 | Search suggestions are '검색 제안' in Microsoft/web Korean UI |
| `WebViewerWindow_CertificateNamesLabel.Text` | 대상 | 발급 대상 | Windows certificate UI uses '발급 대상' for 'Issued to/for'; bare '대상' is vague |
| `Details_Property_TakenTime` | 촬영 날짜 | 찍은 날짜 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `SearchProperty_TakenTime` | 촬영 날짜 | 찍은 날짜 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `SortItemKey_TakenTime` | 촬영 날짜 | 찍은 날짜 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `GroupKey_TakenTime` | 촬영 날짜 | 찍은 날짜 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `Group_TakenTime_None` | 촬영 날짜 없음 | 찍은 날짜 없음 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `Statistics_NoTakenTime` | 촬영 날짜 없음 | 찍은 날짜 없음 | Date taken: use the Windows Explorer Korean property name "찍은 날짜", the same rule already applied to 만든 날짜 / 수정한 날짜 / 액세스한 날짜 in this language (A half). Applied to every Date-taken field name. |
| `DialogButton_OK` | OK | 확인 | Microsoft Korean terminology for the OK button is 확인 (Windows Korean dialogs show [확인] [취소]); "OK" is a carry-over from ja/en. No message references [OK]. |
| `TabRenameDialog.PrimaryButtonText` | OK | 확인 | Microsoft Korean terminology for the OK button is 확인 (Windows Korean dialogs show [확인] [취소]); "OK" is a carry-over from ja/en. No message references [OK]. |
| `MetadataComparisonDialog.PrimaryButtonText` | OK | 확인 | Microsoft Korean terminology for the OK button is 확인 (Windows Korean dialogs show [확인] [취소]); "OK" is a carry-over from ja/en. No message references [OK]. |

</details>

<details><summary>言語内の不統一・参照先との食い違い（15 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `NewAlbumDialog_NamePlaceholder.PlaceholderText` | 예: 여행 | 예: 제주도 | Name example "여행" duplicates the path example "여행/2024" right below it, which docs/localization.md explicitly forbids; use a place name like the ja master (北海道). |
| `RenameAlbumDialog_NamePlaceholder.PlaceholderText` | 예: 여행 | 예: 제주도 | Name example "여행" duplicates the path example "여행/2024" right below it, which docs/localization.md explicitly forbids; use a place name like the ja master (北海道). |
| ⚠ `DuplicateDetector_WindowTitle` | 중복 파일 검출 | 중복 파일 찾기 | The window opened from the menu item "중복 파일 찾기" (NavMenu_DuplicateDetector) should carry the same name; "검출" in a window title reads as a calque of 検出. |
| `TagManager_AddTag.ToolTipService.ToolTip` | 새 태그를 추가합니다 | 새 태그 추가 | Single-action tooltips in ko use noun/command form (e.g. 새 태그 범주 추가, 선택한 태그 범주 삭제); this one was a sentence. |
| `TagManager_DeleteTag.ToolTipService.ToolTip` | 이 태그를 삭제합니다 | 이 태그 삭제 | Single-action tooltips in ko use noun/command form; aligns with the button label 태그 삭제 and siblings. |
| `FileChangeFilter_Renamed` | 변경됨 | 이름 변경됨 | Filter radio button and the card badge FileChangeType_Renamed ("이름 변경됨") on the same window must use the same word (docs/localization.md rule); the enum value is Renamed. |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | 이 버전에 대한 알림을 더 이상 표시하지 않습니다. 정보 화면에서는 계속 업데이트할 수 있습니다. | 이 버전에 대한 알림을 더 이상 표시하지 않습니다. 'MediaDeck 정보' 창에서는 계속 업데이트할 수 있습니다. | Refers to the About window, whose actual title is 'MediaDeck 정보' (it is a separate window, not a 화면) |
| `FilterCreator_FolderGroup_OptionExclude` | 폴더 그룹 하위 외 | 폴더 그룹 하위 제외 | "하위 외" is unidiomatic; A changed the chip FilterItem_FolderGroup_Exclude to "폴더 그룹 하위 제외", so the dropdown option must read the same. |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | 크기를 '400MB', '1.5GB'와 같이 입력하세요(단위가 없으면 바이트). | 크기를 '400MB', '1.5GB'처럼 입력하세요(단위가 없으면 바이트). | A changed the sibling duration error to the particle-invariant 처럼; use the same pattern here. |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | 셔터 속도를 '1/250', '0.5', '2'와 같이 입력하세요. | 셔터 속도를 '1/250', '0.5', '2'처럼 입력하세요. | Same pattern as the other parse-error messages (처럼, particle-invariant). |
| `FilterManager_NoFilterItemsSummary` | 규칙 없음 | 필터 항목 없음 | ja says フィルター項目; the same window labels these items "필터 항목" (필터 항목 추가, 적용 중인 필터 항목), and the sort counterpart is "정렬 항목 없음". "규칙" came from en. |
| `FilterManager_EmptyFilterItemsMessage.Text` | 아직 규칙이 없습니다. 위쪽 범주에서 조건을 추가하세요. | 아직 필터 항목이 없습니다. 위쪽에서 범주를 선택하여 추가하세요. | Same term as the labels ("필터 항목"); also follows ja (choose a category above, then add). |
| `FilterCreator_Duration_Title` | 재생 시간 | 재생 시간 필터 | All other filter titles end with "필터" (ja 再生時間フィルター). |
| `FilterCreator_Location_Title` | 좌표 필터 | 위치 정보 필터 | ja 位置情報フィルター; matches FilterCreator_Location_ShortTitle "위치 정보" shown for the same filter. |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | 실행 유형 | 실행 방법 | Same concept as [Main] ExecConfig_ExecutionType.Header "실행 방법" (ja 実行方法 for both). |

</details>

<details><summary>不自然・直訳調の表現（24 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `AlbumRepository_SmartAlbumDuplicate` | '{0}' 이름의 앨범이 이미 있습니다. | 이름이 '{0}'인 앨범이 이미 있습니다. | "'{0}' 이름의 앨범" is a literal calque; standard Korean is "이름이 '{0}'인 앨범" (copula 인 works for any value). |
| ⚠ `Sort_Random` | 임의 | 임의 순서 | Bare "임의" (arbitrary) is not a natural sort-order label; use "임의 순서", matching Slideshow_RandomButton. |
| ⚠ `SortItemKey_Random` | 임의 | 임의 순서 | Bare "임의" (arbitrary) is not a natural sort-order label; use "임의 순서", matching Slideshow_RandomButton. |
| ⚠ `Execution_Help_Note.Text` | ※ 시작 인수를 비워 두면 "{path}"가 지정된 것으로 자동 실행됩니다. | ※ 시작 인수를 비워 두면 "{path}"를 지정한 것으로 간주하여 실행합니다. | "지정된 것으로 자동 실행됩니다" reads as 'auto-runs' (자동 실행 = autorun); rephrased to 'treated as if "{path}" were specified'. |
| ⚠ `FilterCreator_Exists_Title` | 존재 필터 | 파일 존재 여부 필터 | "존재 필터" is a literal calque of 存在フィルター and unclear; the filter tests whether the file exists (options 파일 있음/파일 없음). |
| ⚠ `FilterItem_FolderGroup_Exclude` | 폴더 그룹 하위 외 | 폴더 그룹 하위 제외 | "하위 외" is not idiomatic Korean for 配下外; "하위 제외" clearly means 'excluding files under folder groups'. |
| ⚠ `FilterCreator_FolderGroup_Exclude` | 하위 외 | 하위 제외 | Same as FilterItem_FolderGroup_Exclude: "하위 외" is unidiomatic; key currently has no usage but kept consistent. |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | 파일 변경 모니터링이 따라가지 못했습니다. 최신 상태를 반영하려면 폴더를 수동으로 다시 로드하세요. | 파일 변경 사항이 너무 많아 일부를 감지하지 못했습니다. 최신 상태를 반영하려면 폴더를 수동으로 다시 스캔하세요. | '모니터링이 따라가지 못했습니다' is a literal calque; there is no 'reload' command in the UI, the user-facing action is scanning (이 폴더 스캔 / 모두 스캔) |
| `Feedback_ErrorInfoBar.Title` | 보내기 오류 | 전송 오류 | '보내기' is the button verb; as an error-title noun '전송 오류' is the natural Korean term |
| `Feedback_SubmitSuccess_Title` | 보내기 완료 | 전송 완료 | '보내기 완료' is button-label form glued to 완료; '전송 완료' is the natural status title |
| `Feedback_SubmitSuccess_Message` | 피드백을 보냈습니다. 협조해 주셔서 감사합니다. | 피드백을 보냈습니다. 소중한 의견을 보내 주셔서 감사합니다. | '협조해 주셔서' is a calque of ご協力; Korean apps thank users for their 의견 |
| `Feedback_SubmitError_Message` | 피드백을 보내지 못했습니다. 네트워크 연결을 확인한 후 잠시 후에 다시 시도하세요. | 피드백을 보내지 못했습니다. 네트워크 연결을 확인하고 잠시 후 다시 시도하세요. | Repeated '후 … 후에' is clumsy |
| ⚠ `SortManager_PriorityHint.Text` | 위에서부터 순서대로 우선하여 정렬합니다 | 위에 있는 항목부터 우선 적용하여 정렬합니다 | '위에서부터 순서대로 우선하여' is a word-for-word calque; clarify that upper items take priority |
| `FilterCreator_Exists_ShortTitle` | 존재 | 존재 여부 | Category title for 'file exists on disk' filter; bare '존재' reads oddly as a label, '존재 여부' is the natural Korean form |
| `WebViewerWeb_LoginLocked` | 잘못된 입력이 계속되어 잠시 받지 않습니다. 1분 정도 기다린 후 다시 시도하세요. | 잘못된 PIN을 여러 번 입력하여 잠시 입력할 수 없습니다. 1분 정도 기다린 후 다시 시도하세요. | '잠시 받지 않습니다' is a literal calque of 受け付けません and sounds unnatural |
| `WebViewerWindow_CertificateMismatchNotice.Title` | 인증서가 QR 코드 주소에 해당하지 않습니다 | 인증서가 QR 코드 주소와 일치하지 않습니다 | '해당하지 않습니다' is a calque of 対応していません; '일치하지 않습니다' is the natural wording |
| `WebViewerWindow_QrCodeDescription.Text` | PIN이 필요한 경우 읽으면 로그인된 상태로 열립니다. 다른 사람에게 보여 주지 마세요. | PIN이 필요한 경우에도 QR 코드를 읽으면 로그인된 상태로 열립니다. 다른 사람에게 보여 주지 마세요. | Object of 읽으면 was dropped (Japanese-style ellipsis), making the sentence unclear |
| `VideoBulkThumbnailConfig_ModeSeconds.Content` (UI) | 시작부터의 초 지정 | 시작부터 초 단위로 지정 | '시작부터의 초 지정' is a noun-stacked calque; ComboBox item reworded naturally and in parallel with the percentage option |
| `VideoBulkThumbnailConfig_ModePercentage.Content` (UI) | 전체 길이의 % 지정 | 전체 길이의 비율(%)로 지정 | Parallel phrasing with the seconds option; '% 지정' alone is terse/unnatural |
| `ThumbnailPicker_UnknownNotice.Text` (UI) | 이 파일 형식은 자동 생성을 지원하지 않습니다. [다른 이미지 찾아보기...]에서 원하는 이미지를 선택하여 썸네일을 설정할 수 있습니다. | 이 파일 형식은 썸네일 자동 생성을 지원하지 않습니다. [다른 이미지 찾아보기...]를 눌러 원하는 이미지를 선택하면 썸네일을 설정할 수 있습니다. | '[button]에서' treats a button as a place; '…를 눌러' is the normal instruction form. Also clarify what is auto-generated |
| `ArchiveBulkThumbnailConfig_Title.Text` (UI) | 압축 파일 (Archive) | 압축 파일 | The added English in parentheses is an internal type name (e.g. "FolderGroup") not in ja/en; the Korean media-type name alone matches Group_MediaType_* and the PDF section title. Also removes a space-before-parenthesis case. |
| `FolderGroupBulkThumbnailConfig_Title.Text` (UI) | 폴더 그룹 (FolderGroup) | 폴더 그룹 | The added English in parentheses is an internal type name (e.g. "FolderGroup") not in ja/en; the Korean media-type name alone matches Group_MediaType_* and the PDF section title. Also removes a space-before-parenthesis case. |
| `ImageBulkThumbnailConfig_Title.Text` (UI) | 이미지 (Image) | 이미지 | The added English in parentheses is an internal type name (e.g. "FolderGroup") not in ja/en; the Korean media-type name alone matches Group_MediaType_* and the PDF section title. Also removes a space-before-parenthesis case. |
| `VideoBulkThumbnailConfig_Title.Text` (UI) | 동영상 (Video) | 동영상 | The added English in parentheses is an internal type name (e.g. "FolderGroup") not in ja/en; the Korean media-type name alone matches Group_MediaType_* and the PDF section title. Also removes a space-before-parenthesis case. |

</details>

<details><summary>記号・括弧・スペース（64 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `UpdateAvailableNotification_Message` | 새 버전의 MediaDeck을 사용할 수 있습니다. 제목 표시줄의 업데이트 단추를 눌러 업데이트할 수 있습니다. | 새 버전의 MediaDeck을 사용할 수 있습니다. 제목 표시줄의 [업데이트] 단추를 눌러 업데이트할 수 있습니다. | Button names are enclosed in [ ] in Korean per docs/localization.md; the button label is NavMenu_UpdateAvailable '업데이트' |
| `WebViewerWeb_RemoveFilter` | "{0}" 필터 제거 | '{0}' 필터 제거 | Korean values/option names use '…' per docs/localization.md, not ASCII double quotes |
| `DetailViewer_StartSlideshow.ToolTipService.ToolTip` | 슬라이드 쇼 (F5) | 슬라이드 쇼(F5) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Slideshow_PauseButton.ToolTipService.ToolTip` | 일시 중지 (Space) | 일시 중지(Space) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Slideshow_ResumeButton.ToolTipService.ToolTip` | 다시 시작 (Space) | 다시 시작(Space) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Slideshow_CloseButton.ToolTipService.ToolTip` | 슬라이드 쇼 끝내기 (Esc) | 슬라이드 쇼 끝내기(Esc) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `NavMenu_SyncNotificationFormat` | 파일 변경 ({0}개) | 파일 변경({0}개) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `About_SourceCodeLink.Content` | 소스 코드 (GitHub) | 소스 코드(GitHub) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `ExecConfig_ToolName.PlaceholderText` | 도구 이름 (예: VLC) | 도구 이름(예: VLC) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Viewer_ContextDefaultSuffix` |  (기본값) | (기본값) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). Appended directly to the menu text (ViewerPaneBase.cs:362), giving "VLC에서 열기(기본값)". |
| `NavMenu_UpdateAvailableFormat` | 업데이트 (v{0}) | 업데이트(v{0}) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `UpdateNotification_Status_DownloadingFormat` | 업데이트를 다운로드하는 중... ({0}%) | 업데이트를 다운로드하는 중...({0}%) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Rate_Unrated` | 등급 없음 (0) | 등급 없음(0) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Rate_SetZero.Content` | 0 (등급 없음) | 0(등급 없음) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Resolution_WidthPlaceholder.PlaceholderText` | 너비 (px) | 너비(px) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Resolution_HeightPlaceholder.PlaceholderText` | 높이 (px) | 높이(px) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Duration_MinPlaceholder.PlaceholderText` | 최소 (예: 1:00) | 최소(예: 1:00) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `FilterCreator_Duration_MaxPlaceholder.PlaceholderText` | 최대 (예: 10:00) | 최대(예: 10:00) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Group_Rate_Unrated` | 등급 없음 (0) | 등급 없음(0) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Group_Resolution_Tiny` | 매우 작음 (480p 미만) | 매우 작음(480p 미만) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `ExecConfig_ToolName.PlaceholderText` (UI) | 도구 이름 (예: VLC) | 도구 이름(예: VLC) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). Keeps the [UI] copy identical to the [Main] copy. |
| `VideoPlayer_FramePrev.ToolTipService.ToolTip` (UI) | 이전 프레임 (,) | 이전 프레임(,) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `VideoPlayer_FrameNext.ToolTipService.ToolTip` (UI) | 다음 프레임 (.) | 다음 프레임(.) | Parenthesis spacing rule for ko (decided language-wide): a half-width parenthesis attaches to the preceding word with no space, as in Korean orthography and Microsoft Korean UI (e.g. 복사(Ctrl+C)); the language already mostly wrote 파일 이름(예: photo.jpg), 표시 간격(초). |
| `Group_Resolution_SD` | SD (480p~) | SD(480p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). |
| `Group_Resolution_HD` | HD (720p~) | HD(720p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). |
| `Group_Resolution_FullHD` | Full HD (1080p~) | Full HD(1080p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). |
| `Group_Resolution_WQHD` | WQHD (1440p~) | WQHD(1440p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). |
| `Group_Resolution_4K` | 4K (2160p~) | 4K(2160p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). |
| `Group_Resolution_8K` | 8K 이상 (4320p~) | 8K(4320p 이상) | Open-ended ranges (decided language-wide): write "N 이상"/"N 미만" instead of a leading/trailing tilde, which is ambiguous in Korean and sits next to "매우 작음(480p 미만)"; bucket is area >= lower bound (GroupKeyHelper.cs). Also attaches the parenthesis (no space). "8K 이상(4320p 이상)" would say 이상 twice; "8K(4320p 이상)" matches the sibling buckets. |
| `Group_FileSize_Under100KB` | ~100 KB | 100KB 미만 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_100KBTo1MB` | 100 KB ~ 1 MB | 100KB~1MB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_1MBTo10MB` | 1 MB ~ 10 MB | 1~10MB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_10MBTo50MB` | 10 MB ~ 50 MB | 10~50MB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_50MBTo100MB` | 50 MB ~ 100 MB | 50~100MB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_100MBTo500MB` | 100 MB ~ 500 MB | 100~500MB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_500MBTo1GB` | 500 MB ~ 1 GB | 500MB~1GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_1GBTo5GB` | 1 GB ~ 5 GB | 1~5GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_5GBTo10GB` | 5 GB ~ 10 GB | 5~10GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_10GBTo20GB` | 10 GB ~ 20 GB | 10~20GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_20GBTo30GB` | 20 GB ~ 30 GB | 20~30GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_30GBTo40GB` | 30 GB ~ 40 GB | 30~40GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_40GBTo50GB` | 40 GB ~ 50 GB | 40~50GB | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_FileSize_50GBPlus` | 50 GB~ | 50GB 이상 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_Under1Min` | ~1분 | 1분 미만 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_1MinTo5Min` | 1분 ~ 5분 | 1~5분 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_5MinTo10Min` | 5분 ~ 10분 | 5~10분 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_10MinTo30Min` | 10분 ~ 30분 | 10~30분 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_30MinTo1Hour` | 30분 ~ 1시간 | 30분~1시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_1HourTo2Hours` | 1시간 ~ 2시간 | 1~2시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_2HoursTo3Hours` | 2시간 ~ 3시간 | 2~3시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_3HoursTo4Hours` | 3시간 ~ 4시간 | 3~4시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_4HoursTo6Hours` | 4시간 ~ 6시간 | 4~6시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_6HoursTo8Hours` | 6시간 ~ 8시간 | 6~8시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_8HoursTo12Hours` | 8시간 ~ 12시간 | 8~12시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_12HoursTo24Hours` | 12시간 ~ 24시간 | 12~24시간 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| `Group_Duration_24HoursPlus` | 24시간~ | 24시간 이상 | Tilde ranges (decided language-wide): no spaces around "~", unit attached to the number and written once when both ends share it (matches the duration presets "1~10분" and Microsoft/Explorer Korean "12KB" style). Open-ended ends use 미만/이상 per the bucket boundary in GroupKeyHelper.cs (value < threshold). |
| ⚠ `Group_FileSize_Empty` | 0 B | 0B | Number and unit attached, consistent with the other file-size buckets (100KB~1MB) and 1MB/400MB elsewhere in ko. |
| `FilterCreator_Duration_PresetUnder1m.Content` | ~1분 | 1분 이하 | Open-ended preset: replace the leading tilde with explicit wording; the preset sets max = 1:00, shown as "재생 시간이 1:00 이하" (DurationFilterCreatorViewModel.cs), so 이하 is exact. |
| `FilterCreator_Duration_Preset1hPlus.Content` | 1시간~ | 1시간 이상 | Open-ended preset: replace the trailing tilde; the preset sets min = 1:00:00, shown as "재생 시간이 … 이상". |
| `TagRepository_TagButton.ToolTipService.ToolTip` | 클릭하면 이 태그로 전환하고, Ctrl+클릭하면 AND 조건에 추가합니다. 항목을 끌어다 놓으면 태그를 지정합니다 | 클릭하면 이 태그로 전환하고, Ctrl+클릭하면 AND 조건에 추가합니다. 항목을 끌어다 놓으면 태그를 지정합니다. | Full sentence(s) without the final period although ja ends with 。 (and multi-sentence strings already have internal periods). |
| `LogConsole_CopyFailed` | 클립보드에 복사할 수 없습니다. 잠시 기다린 후 다시 시도하세요 | 클립보드에 복사할 수 없습니다. 잠시 기다린 후 다시 시도하세요. | Full sentence(s) without the final period although ja ends with 。 (and multi-sentence strings already have internal periods). |
| `StatusBar_LogErrors_ToolTipFormat` | 오류가 {0}개 기록되었습니다. 클릭하면 로그 콘솔이 열립니다 | 오류가 {0}개 기록되었습니다. 클릭하면 로그 콘솔이 열립니다. | Full sentence(s) without the final period although ja ends with 。 (and multi-sentence strings already have internal periods). |
| `WebViewerWindow_HttpsDescription.Text` | 통신을 암호화합니다. 인증서가 필요합니다 | 통신을 암호화합니다. 인증서가 필요합니다. | Full sentence(s) without the final period although ja ends with 。 (and multi-sentence strings already have internal periods). |
| `EnvironmentConfigPage_RestartNotice.Message` | 테마, 강조 색, 배경 효과 변경 내용은 즉시 적용됩니다 | 테마, 강조 색, 배경 효과 변경 내용은 즉시 적용됩니다. | Full sentence(s) without the final period although ja ends with 。 (and multi-sentence strings already have internal periods). |

</details>

<details><summary>文法（8 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `PropertyComparisonDialog_Error_CannotParseDuration` | 시간을 '600', '10:00', '10m', '1h30m'과 같이 입력하세요(단위가 없으면 초). | 시간을 '600', '10:00', '10m', '1h30m'처럼 입력하세요(단위가 없으면 초). | Particle 과 after '1h30m' depends on how the literal is read (분 vs 엠); 처럼 is particle-invariant and natural. |
| `BulkThumbnailRegeneration_RunStatus_Completed` | 모든 다시 생성이 완료되었습니다 | 다시 생성이 모두 완료되었습니다 | "모든 다시 생성이" is ungrammatical (모든 cannot modify the verb phrase 다시 생성); use the adverb 모두. |
| `ThumbnailPicker_VideoPreviewHint.Text` (UI) | 재생 위치를 선택하고 [다시 생성]을 누르세요(, . 로 1프레임, Shift+←→ 로 1초) | 재생 위치를 선택하고 [다시 생성]을 누르세요(, 또는 . 키: 1프레임, Shift+←→: 1초) | Particle '로' detached from the key symbols by a space reads broken; use 'key: amount' notation |
| ⚠ `FilterItem_Rate_Equal` | 등급이 '{0}'과(와) 같음 | 등급이 '{0}'임 | No hedge particles after placeholders (B-half rule, applied language-wide): the copula form "임" reads correctly after any value and matches the noun-ending style of sibling chips (이상/미만/같음). |
| ⚠ `FilterItem_Resolution_Width_Equal` | 너비가 '{0}'과(와) 같음 | 너비가 '{0}'임 | No hedge particles after placeholders (B-half rule, applied language-wide): the copula form "임" reads correctly after any value and matches the noun-ending style of sibling chips (이상/미만/같음). |
| ⚠ `FilterItem_Resolution_Height_Equal` | 높이가 '{0}'과(와) 같음 | 높이가 '{0}'임 | No hedge particles after placeholders (B-half rule, applied language-wide): the copula form "임" reads correctly after any value and matches the noun-ending style of sibling chips (이상/미만/같음). |
| ⚠ `FilterItem_Resolution_Area_Equal` | 해상도가 '{0}'과(와) 같음 | 해상도가 '{0}'임 | No hedge particles after placeholders (B-half rule, applied language-wide): the copula form "임" reads correctly after any value and matches the noun-ending style of sibling chips (이상/미만/같음). |
| `SearchToken_TagMatchedFormat` | '{0}'과(와) 일치 | '{0}'에 일치 | No hedge particles after placeholders (B-half rule, applied language-wide): 일치하다 also takes 에, which is invariant for any alias/reading text (SearchConditionDisplayHelper.cs:60). |

</details>

<details><summary>プレースホルダーの使い方（6 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Viewer_ContextOpenWithFormat` | {0}(으)로 열기 | {0}에서 열기 | Avoid (으)로 particle choice after an arbitrary program name; '{0}에서 열기' is the common Microsoft Korean pattern (e.g. 'Edge에서 열기') |
| `PropertyComparisonDialog_Error_CannotParseValue` | 값을 {0}(으)로 해석할 수 없습니다. | 값을 해석할 수 없습니다. 입력 형식을 확인하세요. | {0} is a type name (e.g. Int32, DateTime); adding 형식 removes the (으)로 particle hack and reads naturally |
| `UpdateResult_AppliedFormat` | MediaDeck을 v{0}(으)로 업데이트했습니다. | MediaDeck을 업데이트했습니다(v{0}). | Version numbers end in digits whose reading decides 로/으로; restructure so any version reads correctly |
| `UpdateAvailableNotification_MessageFormat` | MediaDeck v{0}을(를) 사용할 수 있습니다. 제목 표시줄의 업데이트 단추를 눌러 업데이트할 수 있습니다. | MediaDeck 새 버전(v{0})을 사용할 수 있습니다. 제목 표시줄의 [업데이트] 단추를 눌러 업데이트할 수 있습니다. | Remove 을(를) after a version number (restructured like the tooltip text); button name in [ ] per doc punctuation rule |
| `FileReadProblem_RegistrationFailed_Single` | '{0}'을(를) 등록할 수 없습니다. 자세한 내용은 로그를 확인하세요. | '{0}' 파일을 등록할 수 없습니다. 자세한 내용은 로그를 확인하세요. | Avoid the 을(를) hack after an arbitrary file name; adding 파일 gives a fixed particle |
| `WebViewer_Error_PortUnavailable` | 포트 {0}은(는) 다른 앱이 사용 중이거나 Windows에 예약되어 있습니다. 다른 포트 번호를 지정하세요. | {0}번 포트는 다른 앱이 사용 중이거나 Windows에서 예약되어 있습니다. 다른 포트 번호를 지정하세요. | Avoid 은(는) after a number; '{0}번 포트는' reads correctly for any port. '예약되어' takes 에서 (by Windows) |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 11 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | 값 후보를 불러오는 중… | 값 후보를 불러오는 중... |
| `MetadataComparisonDialog_LoadingKeys.Text` | 키 목록을 불러오는 중… | 키 목록을 불러오는 중... |
| `FolderManager_DeleteConfirmation_Title` | 이 폴더를 삭제하시겠습니까? 이 작업은 실행 취소할 수 없습니다. | 이 폴더를 목록에서 제거하시겠습니까? 이 작업은 실행 취소할 수 없습니다. |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | 제거 |
| `Viewer_SearchingTitle.Text` | 검색하는 중… | 검색하는 중... |
| `StatusBar_Searching` | 검색하는 중… | 검색하는 중... |
| `StatusBar_SearchingItemCountFormat` | {0}개(검색하는 중…) | {0}개(검색하는 중...) |
| `Duplicate_Detecting.Text` | 검출하는 중… | 검출하는 중... |
| `WebViewerWeb_Loading` | 불러오는 중… | 불러오는 중... |
| `WebViewerWindow_ImportCertificateButton.Content` | 가져오기… | 가져오기... |
| `WebViewer_Status_Starting` | 시작하는 중… | 시작하는 중... |

</details>

<details><summary>見つけたが変えなかったもの（24 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `Slideshow_ResumeButton.ToolTipService.ToolTip` | "다시 시작" is also used in this app for app restart; "계속" or "재개" would be less ambiguous for slideshow resume. | Microsoft Korean terminology does use 다시 시작 for Resume, and the (Space) hint beside Pause makes it clear; two acceptable options. |
| `Config_Thumbnail_Name (and all 썸네일 occurrences)` | Microsoft Windows Korean terminology for thumbnail is "축소판 그림", while the project glossary uses "썸네일". | 썸네일 is the term Korean users expect in media apps and is fixed in the glossary; changing it would touch dozens of keys across both halves without strong benefit. |
| `FilterItem_Rate_Equal / FilterItem_Resolution_*_Equal / SearchToken_TagMatchedFormat` | Use 과(와) after a placeholder ('{0}'과(와) 같음 / 일치). | This is the accepted Microsoft Korean convention for variable text in non-option strings; values are numbers/free text so a fixed particle is impossible and these are not ComboBox options. |
| `NavMenu_SyncNotificationFormat / About_SourceCodeLink.Content / ExecConfig_ToolName.PlaceholderText` | Space before a supplementary parenthesis (e.g. "도구 이름 (예: VLC)") while most ko strings attach it ("파일 이름(예: photo.jpg)"). | Mirrors the ja master's own mix and is also present in the B half and [UI] project; a language-wide spacing sweep should be done in one pass, not piecemeal. |
| `ScanConfigPage_RemoveExtension / Execution_RemoveProgram / Search_RemoveOrRow` | en says Remove; ko uses 삭제. | Deleting a list row/entry with 삭제 is standard (cf. Excel 행 삭제), and "프로그램 제거" would read as uninstall in Windows; only the folder case was changed because it is genuinely misleading. |
| `Duplicate_StartDetection.Content` | "검출 시작" is a slightly technical calque of 検出開始; "찾기 시작" would match the menu name. | The B-half key Duplicate_IntroMessage.Text references the label as [검출 시작] and other B strings use 검출; changing only here would break the cross-reference. |
| `FolderManager_DeleteConfirmation_Title (B half)` | After FolderManager_RemoveFolder.Text became "이 폴더 제거", the confirmation (B half) still says "이 폴더를 삭제하시겠습니까?". | Not in my input file; the B reviewer/merger should change it to e.g. "이 폴더를 목록에서 제거하시겠습니까? 이 작업은 실행 취소할 수 없습니다." (folder on disk is not deleted). |
| `About_License.Text` | "…으로 공개되어 있습니다" is a mild calque of 公開しています; "…에 따라 배포됩니다" is more idiomatic for licenses. | Current text is grammatical and clear; taste-level. |
| `MetadataComparisonDialog_LoadingValues.Text` | "값 후보" is a calque of 候補; "추천 값" may be more natural. | Understandable as is; needs native judgment. |
| `TagManager_ParentCategory.Text` | "소속 범주" (所属) is a calque; "범주" or "상위 범주" might be more natural. | Acceptable and understandable; taste-level. |
| `FilterCreator_FolderGroup_OptionExclude` | '폴더 그룹 하위 외' is clunky; '폴더 그룹 외부' (paired with '폴더 그룹 하위' or '폴더 그룹 내부') would read better | The same wording is used by FilterCreator_FolderGroup_Exclude ('하위 외') and FilterItem_FolderGroup_Exclude in the other half (ko-A). Change all of them together or none, so the dropdown and the chip stay identical |
| `FolderManager_DeleteConfirmation_Title` | '이 폴더를 삭제하시겠습니까?' can be read as deleting the folder from disk, but the action only unregisters it from the library (en says 'remove') | The primary button is DialogButton_Delete '삭제' and the ja master says 削除. To change it, the title and the button need to change together (e.g. '라이브러리에서 이 폴더를 제거하시겠습니까?' + a '제거' button). That needs a code or key decision |
| `(glossary) 썸네일` | Microsoft Korean terminology uses '축소판 그림' for thumbnail | The project glossary sets 썸네일, which is used consistently (37 times) and is the more common term in modern Korean apps. No strong reason to change it |
| `GroupKey_TakenTime / Group_TakenTime_None (+ Sort/Search/Details keys)` | Windows Explorer calls 'Date taken' '찍은 날짜'; the app uses '촬영 날짜' | '촬영 날짜' is natural and is consistent across all keys in the language. Changing it is a matter of taste |
| `ExecConfig_IsDefaultLabel.Text` | '기본값' (default value) is the label of a toggle meaning 'use this tool as default'; '기본으로 사용' would be more explicit | '기본값' is widely accepted in Korean UIs for this, and it is consistent with Viewer_ContextDefaultSuffix '(기본값)' |
| `FilterCreator_Duration_PresetUnder1m / Preset1hPlus / Group_Duration_Under1Min / Group_Duration_24HoursPlus / Group_FileSize_Under100KB / Group_FileSize_50GBPlus` | Open-ended ranges with a tilde ('~1분', '1시간~') could be written '1분 미만' / '1시간 이상' | The tilde form is understood in Korean and matches the ja master and the neighbouring '1~10분' style. Changing it would also require checking whether each boundary is inclusive or exclusive |
| `NavMenu_UpdateAvailableFormat, FilterCreator_Rate_Unrated, Group_Rate_Unrated, FilterCreator_Resolution_*Placeholder, Group_Resolution_*` | Inconsistent space before half-width parentheses ('업데이트 (v{0})' vs '새 버전(v{0})'). Korean normally attaches the parenthesis | About 30 strings mirror the ja spacing. A whole-language sweep would be a style decision for the maintainer, not a localization error |
| `Feedback_ContactTextBox.PlaceholderText` | '전자 메일' is the older Microsoft term; current Microsoft/Outlook Korean often uses '메일' or '이메일' | '전자 메일' is still valid Microsoft terminology |
| `FilterItem_Location_Range / FilterItem_Duration_Range / WebViewerWindow_CertificateValidityFormat` | Spaced tilde "{0} ~ {1}" while fixed labels now use "1~5분". | Kept: the rule chosen is no spaces in fixed numeric labels, spaces between placeholder values (coordinates, durations, culture dates), where the values can be long or contain separators. |
| `Statistics_YearHeader.Text` | "촬영 연도별 개수" uses 촬영 while Date-taken fields are now 찍은 날짜. | Year taken is not an Explorer field name and "찍은 연도별" reads awkwardly; 촬영 연도 is natural. |
| `FilterCreator_FilePath_Suffix.Text / FilterCreator_Tag_Suffix.Text` | Hedge particle 을(를). | No usage in the repo (dead keys) and they follow user input, not a placeholder. |
| `FilterItem_Duration_*` | Rate/resolution chips quote the value ('{0}') but duration chips do not. | Mirrors ja; numeric/duration values read fine without quotes; taste-level. |
| `Slideshow_ResumeButton / ExecConfig_IsDefaultLabel / Feedback_ContactTextBox / Duplicate_StartDetection / 썸네일 glossary` | Items the A/B reviewers left with reasons. | Re-checked; reasons still hold, no cross-half conflict. |
| `VideoPlayer_PlayPause ("재생 / 일시 중지") vs "오름차순/내림차순"` | Slash spacing differs. | Korean orthography allows spaces around a slash when a side has more than one word (일시 중지); acceptable. |

</details>

## ドイツ語 (`de`)

修正 131 件（うちネイティブ確認推奨 36 件、⚠ 印）。

<details><summary>誤訳・文脈違い（13 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Statistics_CleanupHeader.Text` | Organisation | Noch nicht organisiert | "Organisation" means an organization/institution in German; the section lists items not yet organized (no tags, no rating, missing file, no date) |
| ⚠ `Details_TagToolTip_AssignedCountFormat` | Ausgewählt: {0} / {1} Elemente | Zugewiesen: {0} von {1} ausgewählten Elementen | Shown only for multi-selection: {0} = selected items that have this tag, {1} = selected items. "Ausgewählt: 2 / 5 Elemente" reads as "2 of 5 items selected" |
| `FileChangeSync_DiscardItemButton.Content` | Verwerfen | Ignorieren | ja 無視 = ignore the detected change; "Verwerfen" suggests discarding the file itself, which is alarming next to "Übernehmen" |
| `FileChangeSync_DiscardAllButton.Content` | Alle angezeigten verwerfen | Alle angezeigten ignorieren | Consistent with the per-item "Ignorieren" button |
| `TagManager_ParentTagHint.Text` | Bei der Suche nach dem übergeordneten Tag werden auch Dateien mit diesem Tag gefunden. Sie können einen Tag in der Liste auch auf einen anderen Tag ziehen. | Bei der Suche nach dem übergeordneten Tag werden auch Dateien mit diesem Tag gefunden. Sie können die Zuordnung auch ändern, indem Sie einen Tag in der Liste auf einen anderen Tag ziehen. | Second sentence lost its point (ja: 付け替えられます = you can reassign the parent by dragging); as written it only says you can drag |
| `SortManager_EmptyConditionsDescription.Text` | Erstellen Sie wiederverwendbare Sortiervorlagen, um Ihre Medien schnell zu ordnen. | Erstellen Sie häufig verwendete Sortierkombinationen, um schnell zwischen ihnen zu wechseln. | Source says "create frequently used sort combinations and switch between them quickly"; "Sortiervorlagen ... ordnen" introduces a term ("Vorlage") used nowhere else for sort conditions and changes the meaning. |
| `UpdateResult_NotAppliedFormat` | Das letzte Update (v{0}) konnte nicht installiert werden. Versuchen Sie es erneut über die Update-Benachrichtigung, oder aktualisieren Sie manuell über die Downloadseite. | Das vorherige Update (v{0}) konnte nicht installiert werden. Versuchen Sie es erneut über die Update-Benachrichtigung, oder aktualisieren Sie manuell über die Downloadseite. | "letzte" is ambiguous (last vs. latest); the source means the previous update attempt ("前回"). |
| ⚠ `FilterCreator_Exists_Description` | Dateien danach filtern, ob die Datei auf dem Datenträger vorhanden ist (z. B. fehlende Verknüpfungen). | Dateien danach filtern, ob die Datei auf dem Datenträger tatsächlich vorhanden ist (z. B. um verwaiste Einträge zu finden). | "fehlende Verknüpfungen" means missing shortcuts (.lnk); the source "リンク切れ" refers to library entries whose file no longer exists. |
| `ThumbnailPicker_ErrorInfoBar.Title` | Fehler bei der Miniaturansicht | Miniaturansicht konnte nicht erstellt werden | Source title says "the thumbnail could not be created"; "Fehler bei der Miniaturansicht" is vague and reads like an error in the image itself. Matches style of other error titles. |
| `WebViewerWindow_Notice.Message` | Durchsuchen Sie Ihre Bibliothek im Browser eines Smartphones oder Tablets. Verwenden Sie diese Funktion nur in einem vertrauenswürdigen Netzwerk, z. B. zu Hause. Nur Geräte im selben LAN können sich verbinden. | Sehen Sie sich Ihre Bibliothek im Browser eines Smartphones oder Tablets an. Verwenden Sie diese Funktion nur in einem vertrauenswürdigen Netzwerk, z. B. zu Hause. Nur Geräte im selben LAN können sich verbinden. | "Durchsuchen" means to search; the source "閲覧" means view/browse. Other web viewer strings already use "ansehen". |
| `ThumbnailPicker_Browse.Text` (UI) | Bild durchsuchen... | Anderes Bild auswählen... | "Bild durchsuchen" means to search inside an image; the button opens a file picker to choose another image (source: 別の画像を参照). |
| `Details_DeleteTag.Text` | Löschen | Tag entfernen | ja タグを外す / en Remove tag: removes the tag from the selected items. "Löschen" suggests deleting the tag itself (that is TagManager_DeleteTag "Tag löschen"); doc rule: do not mix up remove and delete |
| `RenameAlbumDialog_Error_UnderSource` | Ein Album kann nicht in sich selbst verschoben werden. | Ein Album kann nicht in sich selbst oder eines seiner Unteralben verschoben werden. | ja 自身の配下 = into itself or below itself; de dropped the subalbum case, which is the usual trigger of this error |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（12 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Slideshow_PauseButton.ToolTipService.ToolTip` | Anhalten (Space) | Anhalten (Leertaste) | German keyboards/Microsoft German call the space bar "Leertaste"; de already localizes Strg/Umschalt, so keep key names consistent |
| `Slideshow_ResumeButton.ToolTipService.ToolTip` | Fortsetzen (Space) | Fortsetzen (Leertaste) | Same as pause tooltip: "Leertaste" instead of English "Space" |
| ⚠ `FilterCreator_Resolution_PresetLabel.Text` | Vorlagen: | Voreinstellungen: | "Vorlage" is Microsoft German for "template"; "preset" is "Voreinstellung". The label sits in a WrapPanel, so the longer word does not overflow. |
| ⚠ `FilterCreator_Duration_PresetLabel.Text` | Vorlagen: | Voreinstellungen: | Same as FilterCreator_Resolution_PresetLabel: "preset" = "Voreinstellung" in Microsoft terminology. |
| ⚠ `WebViewerWeb_Previous` | Zurück | Vorheriges | For the previous/next item buttons of a media viewer, "Zurück" suggests back navigation; viewers use "Vorheriges/Nächstes". |
| ⚠ `WebViewerWeb_Next` | Weiter | Nächstes | Pair with WebViewerWeb_Previous; "Weiter" is the wizard term. |
| `WebViewerWindow_StopButton.Content` | Anhalten | Beenden | For stopping a server/service, Windows (Services console) uses "Beenden"; "Anhalten" is "Pause". |
| `WebViewer_Status_Stopped` | Angehalten | Beendet | Status that matches the stop button ("Beenden"); Windows Services shows "Beendet". "Angehalten" means paused. |
| ⚠ `WebViewerWindow_RegenerateLabel.Text` | QR-Code und PIN neu ausstellen | QR-Code und PIN neu generieren | "ausstellen" (issue) fits certificates/documents, not a PIN or QR code; "neu generieren" is the common term. |
| ⚠ `WebViewerWindow_RegenerateButton.Content` | Neu ausstellen | Neu generieren | Same as WebViewerWindow_RegenerateLabel. |
| `VideoPlayer_Mute.ToolTipService.ToolTip` (UI) | Stumm | Stummschalten | Microsoft media players use "Stummschalten" for the mute button; "Stumm" alone is an adjective. |
| `VideoPlayer_Mute.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (UI) | Stumm | Stummschalten | Same as the tooltip; accessible name should be the action. |

</details>

<details><summary>言語内の不統一・参照先との食い違い（20 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Statistics_Error.Message` | Bitte klicken Sie später erneut auf „Neu zählen“. | Klicken Sie später erneut auf „Neu berechnen“. | Must reference the refresh button label (now "Neu berechnen"); also drop unnecessary "Bitte" |
| `ExecutionConfigPage_Name` | Ausführungsprogramme | Externe Programme | "Ausführungsprogramme" is unidiomatic; the visible settings page/header for this concept is "Externe Programme" (Config_Execution_Name, Execution_Header) |
| `ExecutionConfigPage_Description` | Standard-Apps für jeden Medientyp konfigurieren | Externe Programme zum Öffnen von Medien konfigurieren | The page configures external programs, not Windows default apps ("Standard-Apps" is a different Windows concept); align with Config_Execution_Description |
| `TagManager_Detail.Text` | Details | Beschreibung | Same field (Tag.Detail) is labelled "Beschreibung" in NewTagDialog; "Details" is also the name of the detail pane. Use one label |
| `TagManager_DetailInput.PlaceholderText` | Details eingeben | Beschreibung eingeben | Match label "Beschreibung" and NewTagDialog_DescriptionInput |
| `EnvironmentConfigPage_SectionDescription.Text` | Design und Systemhintergrund der Anwendung auswählen | Design und Hintergrundeffekt der Anwendung auswählen | The setting below is labelled "Hintergrundeffekt"; "Systemhintergrund" names the same thing differently |
| `Viewer_ShortcutDeleteKey` | Delete | Entf | German keyboards label this key "Entf"; the language already localizes modifier keys (Strg/Umschalt), so the accelerator hint should be Entf, as in German Windows/Office menus. |
| ⚠ `UpdateNotification_VersionTransitionUnknownLatestFormat` | Aktuell: v{0}  →  Neueste Version verfügbar | Aktuelle Version: v{0}  →  Neue Version verfügbar | Keep parallel with UpdateNotification_VersionTransitionFormat. |
| `FilterCreator_FolderGroup_OptionExclude` | Außerhalb von Ordnergruppen | Nicht in Ordnergruppe | Options in the same ComboBox should be parallel; "In Ordnergruppe" (singular) vs. "Außerhalb von Ordnergruppen" (plural) mismatch. "Nicht in Ordnergruppe" is parallel and shorter. |
| ⚠ `Duplicate_IntroMessage.Text` | Wählen Sie eine Vergleichsmethode aus, und klicken Sie auf „Suche starten“. „Erstes 1 MB“ ist schneller, kann aber gelegentlich unterschiedliche Dateien gruppieren. | Wählen Sie eine Vergleichsmethode aus, und klicken Sie auf „Suche starten“. „Erste 1 MB“ ist schneller, kann aber gelegentlich unterschiedliche Dateien gruppieren. | Must quote the actual option label of DuplicateDetector_HashType_Pre (changed to "Erste 1 MB"). |
| `WebViewerWindow_HostNameBox.PlaceholderText` | Beispiel: mediadeck.home | z. B. mediadeck.home | Every other example placeholder uses "z. B." (e.g. ExecConfig_FilePath, duration placeholders). |
| ⚠ `WebViewerWindow_RegenerateDescription.Text` | Alle verbundenen Geräte werden abgemeldet. QR-Code und PIN werden auch bei jedem Neustart der App neu ausgestellt. | Alle verbundenen Geräte werden abgemeldet. QR-Code und PIN werden auch bei jedem Neustart der App neu generiert. | Follow the label/button change from "neu ausstellen" to "neu generieren". |
| ⚠ `WebViewer_Error_CertificateFileTooLarge` | Die Datei ist zu groß. Wählen Sie eine Zertifikatsdatei. | Die Datei ist zu groß. Wählen Sie eine Zertifikatdatei aus. | Microsoft German writes certificate compounds without linking s (Zertifikatspeicher is used in this file, Zertifikatdatei in Windows); "auswählen ... aus" matches the rest of the file. |
| `ThumbnailPicker_UnknownNotice.Text` (UI) | Für diesen Dateityp wird die automatische Erstellung von Miniaturansichten nicht unterstützt. Wählen Sie über „Bild durchsuchen...“ ein eigenes Bild aus. | Für diesen Dateityp wird die automatische Erstellung von Miniaturansichten nicht unterstützt. Über „Anderes Bild auswählen...“ können Sie ein beliebiges Bild als Miniaturansicht festlegen. | Must reference the actual button label (ThumbnailPicker_Browse), now "Anderes Bild auswählen...". |
| `ExecConfig_InternalDescription.Text` (UI) | Diesen Ordner in der Bibliotheksansicht von MediaDeck öffnen. | Öffnet diesen Ordner in der Bibliotheksansicht von MediaDeck. | [UI] copy must match [Main] (A changed Main to a 3rd-person description; same ja source) |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | Ausführungstyp | Ausführungsmethode | Same ja 実行方法 as the ComboBox header ExecConfig_ExecutionType.Header ("Ausführungsmethode") shown right next to it in FolderGroupExecutionConfigView; use one term |
| `FilterItem_FolderGroup_Exclude` | Außerhalb von Ordnergruppen | Nicht in Ordnergruppe | Text of an active filter must match the option it was created from; B changed FilterCreator_FolderGroup_OptionExclude to "Nicht in Ordnergruppe" (include side is already "In Ordnergruppe" in both) |
| ⚠ `FilterCreator_Location_Title` | Koordinatenfilter | Standortfilter | Same filter is called "Standort" in FilterCreator_Location_ShortTitle and "Standortkoordinaten" in its description; "Koordinatenfilter" was the only outlier. Values "Mit/Ohne Koordinaten" stay |
| ⚠ `FilterCreator_Duration_Title` | Dauer | Filter nach Dauer | All other filter titles say "...filter" (ja 再生時間フィルター); bare "Dauer" lost that. "Dauerfilter" would read as "permanent filter", so use "Filter nach Dauer" |
| ⚠ `FileChangeSync_Title` | Dateisynchronisierung bestätigen | Dateiänderungen überprüfen | Window opened from "Dateiänderungen ({0})" whose tooltip says "Zum Überprüfen klicken"; "Dateisynchronisierung bestätigen" names it differently and "bestätigen" (confirm) misstates the purpose (en Review file changes) |

</details>

<details><summary>不自然・直訳調の表現（33 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Statistics_Refresh.ToolTipService.ToolTip` | Neu zählen | Neu berechnen | "Neu zählen" is a literal rendering of 集計し直す; for statistics German UIs say "Neu berechnen" |
| ⚠ `Statistics_Refresh.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | Neu zählen | Neu berechnen | Keep accessible name identical to tooltip "Neu berechnen" |
| ⚠ `Statistics_Error.Title` | Zählen nicht möglich | Statistik konnte nicht berechnet werden | "Zählen nicht möglich" is terse/unidiomatic for an error title; aligned with "Neu berechnen" |
| `Statistics_Hint.Text` | Klicken Sie auf einen Eintrag, um die Suche der aktuellen Registerkarte im Hauptfenster dadurch zu ersetzen (mit „Zurück“ machen Sie dies rückgängig). | Klicken Sie auf einen Eintrag, um im Hauptfenster die Suche der aktuellen Registerkarte durch diese Bedingung zu ersetzen (mit „Zurück“ gelangen Sie zur vorherigen Suche). | "dadurch zu ersetzen" has an unclear referent and "machen Sie dies rückgängig" is clumsy; clearer wording, still references the "Zurück" button |
| ⚠ `SearchConfigPage_CountSettingsHeader.Text` | Anzahleinstellungen | Anzahl der Elemente | "Anzahleinstellungen" is an unnatural made-up compound |
| ⚠ `ScanConfigPage_TargetExtensionsHeader.Text` | Zieldateierweiterungen | Zu scannende Dateierweiterungen | "Zieldateierweiterungen" is an unwieldy, ambiguous compound ("Zieldatei-Erweiterungen"?); say what it is |
| `ScanConfigPage_Description` | Zieldateierweiterungen und Scanverhalten konfigurieren | Zu scannende Dateierweiterungen und Scanverhalten konfigurieren | Same compound fix as the section header |
| `Config_Scan_Description` | Zieldateierweiterungen und Scanmethoden konfigurieren | Zu scannende Dateierweiterungen und Scanmethoden konfigurieren | Same compound fix as the section header (this is the description actually shown in Settings) |
| `ExecConfig_InternalDescription.Text` | Diesen Ordner in der Bibliotheksansicht von MediaDeck öffnen. | Öffnet diesen Ordner in der Bibliotheksansicht von MediaDeck. | This describes what an execution option does; an infinitive with a period reads like an instruction to the user. Use 3rd person description |
| `PropertyComparisonDialog_Error_CannotParseDuration` | Geben Sie eine Dauer wie „600“, „10:00“, „10m“ oder „1h30m“ ein (ohne Einheit in Sekunden). | Geben Sie eine Dauer wie „600“, „10:00“, „10m“ oder „1h30m“ ein (Werte ohne Einheit gelten als Sekunden). | "(ohne Einheit in Sekunden)" is elliptic/unclear |
| `SearchToken_ExcludedFormat` | Ausschließen: {0} | Ausgeschlossen: {0} | Prefix marks a token that IS excluded (tooltip state), so the participle "Ausgeschlossen" is correct, not the infinitive/command "Ausschließen" (which is also the menu command label) |
| `Details_TagToolTip_UsageCountFormat` | Gesamtverwendung: {0} | Verwendungen insgesamt: {0} | "Gesamtverwendung" is an unnatural compound |
| `BulkThumbnailRegeneration_HeaderDescription.Text` | Einstellungen für jeden Medientyp prüfen und Miniaturansichten gesammelt neu erstellen | Einstellungen für jeden Medientyp prüfen und Miniaturansichten in einem Durchgang neu erstellen | "gesammelt neu erstellen" is an unidiomatic rendering of "in bulk" |
| `FileChangeSync_Description.Text` | Externe Verschiebungen oder Löschungen von Dateien wurden erkannt. | Es wurden Dateien erkannt, die außerhalb von MediaDeck verschoben oder gelöscht wurden. | "Externe Verschiebungen oder Löschungen von Dateien" is nominal-style translationese |
| `Config_Search_Description` | Einstellungen für die Leistung von Suche und Datenladen | Einstellungen zur Leistung beim Suchen und Laden von Daten | "Datenladen" is an awkward nominalization |
| `AlbumRepository_DeleteConfirmation_Content` | Dieser Vorgang kann nicht rückgängig gemacht werden. Die hinzugefügten Mediendateien selbst werden nicht gelöscht. | Dieser Vorgang kann nicht rückgängig gemacht werden. Die Mediendateien im Album selbst werden nicht gelöscht. | "Die hinzugefügten Mediendateien" is ambiguous (added where?); the point is that the files in the album are kept |
| `FolderManager_EmptyFoldersMessage.Text` | Klicken Sie auf „Hinzufügen“, um eine Ordner-Scaneinstellung hinzuzufügen. | Klicken Sie auf „Hinzufügen“, um einen Ordner zum Scannen hinzuzufügen. | "Ordner-Scaneinstellung" is an awkward hyphenated compound; button label „Hinzufügen“ (Common_Add) unchanged |
| `ThumbnailConfigPage_ThumbnailSizeDesc.Text` | Geben Sie die Länge der langen Seite kleiner Miniaturansichten an, die in Listen- und Rasteransicht verwendet werden. Änderungen gelten für neu erstellte Miniaturansichten. | Geben Sie die Länge der längeren Seite kleiner Miniaturansichten an, die in der Listen- und Rasteransicht verwendet werden. Änderungen gelten für neu erstellte Miniaturansichten. | "Länge der langen Seite" is tautological; standard is "längere Seite"; article added |
| `ThumbnailConfigPage_LargeThumbnailSizeDesc.Text` | Geben Sie die maximale Länge der langen Seite großer Miniaturansichten an (bei PDFs die Rendergröße). Änderungen gelten für neu erstellte Miniaturansichten. | Geben Sie die maximale Länge der längeren Seite großer Miniaturansichten an (bei PDFs die Rendergröße). Änderungen gelten für neu erstellte Miniaturansichten. | "Länge der langen Seite" -> "Länge der längeren Seite" |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | Die Überwachung von Dateiänderungen kam nicht hinterher. Laden Sie die Ordner manuell neu, um die neuesten Änderungen zu übernehmen. | Die Überwachung von Dateiänderungen konnte nicht alle Änderungen erfassen. Scannen Sie die Ordner manuell erneut, um den aktuellen Stand zu übernehmen. | "kam nicht hinterher" is colloquial; the app action for refreshing folders is "scannen" (Alle scannen / Diesen Ordner scannen), not "neu laden". |
| `FileChangeMonitor_ApplyError_Title` | Fehler beim Übernehmen der Synchronisierung | Synchronisierungsfehler | "Fehler beim Übernehmen der Synchronisierung" is a literal, awkward title; a short compound is the natural notification title. |
| `SortManager_EmptySortItemsMessage.Text` | Noch keine Sortierkriterien. Fügen Sie über die Steuerelemente oben eines hinzu. | Noch keine Sortierkriterien. Fügen Sie oben ein Kriterium hinzu. | "über die Steuerelemente oben eines hinzu" is translationese; refer to the item directly. |
| ⚠ `UpdateNotification_VersionTransitionFormat` | Aktuell: v{0}  →  Neueste: v{1} | Aktuelle Version: v{0}  →  Neue Version: v{1} | Bare adjective "Neueste:" without a noun is ungrammatical-looking; "Aktuell" alone is ambiguous (current vs. up to date). |
| `UpdateNotification_Status_FailedNotWritable` | Das Update kann nicht installiert werden, da der Ordner von MediaDeck nicht beschreibbar ist. Verschieben Sie MediaDeck in einen beschreibbaren Ordner, oder aktualisieren Sie manuell über die Downloadseite. | Das Update kann nicht installiert werden, da der MediaDeck-Ordner nicht beschreibbar ist. Verschieben Sie MediaDeck in einen beschreibbaren Ordner, oder aktualisieren Sie manuell über die Downloadseite. | "der Ordner von MediaDeck" is a literal genitive construction; German uses the compound "MediaDeck-Ordner". |
| ⚠ `EnvironmentConfigPage_CheckForUpdatesOnStartupDescription.Text` | Beim Start und während der Ausführung alle 6 Stunden nach der neuesten Version suchen und mit einer Benachrichtigung und einer Schaltfläche in der Titelleiste informieren, wenn eine neue Version verfügbar ist. Dabei wird eine Verbindung mit GitHub (bei der Store-Version auch mit dem Microsoft Store) hergestellt und die App-Version übermittelt. | Beim Start und während der Ausführung alle 6 Stunden nach der neuesten Version suchen und per Benachrichtigung sowie über eine Schaltfläche in der Titelleiste auf eine neue Version hinweisen. Dabei wird eine Verbindung mit GitHub (bei der Store-Version auch mit dem Microsoft Store) hergestellt und die App-Version übermittelt. | "... informieren, wenn ..." lacks an object and reads awkwardly; rephrased with "auf eine neue Version hinweisen". |
| ⚠ `FilterCreator_Duration_Description` | Videos nach Dauerbereich (Minimum und/oder Maximum) filtern. | Videos nach Wiedergabedauer filtern (Mindest- und/oder Höchstdauer). | "Dauerbereich (Minimum und/oder Maximum)" is a literal rendering; "Mindest-/Höchstdauer" is the natural phrasing. |
| ⚠ `DuplicateDetector_SummaryFormat` | {0} Gruppen · {1} Dateien · {2} freigebbar | {0} Gruppe(n) · {1} Dateien · {2} einsparbar | "freigebbar" is an unusual word; "einsparbar" (space that can be saved) is the natural summary term. / A scan often finds exactly 1 duplicate group ("1 Gruppen"); file count is always >=2 so "Dateien" stays |
| `VideoPlayer_SetPointAWithTime` | Punkt A setzen (jetzt {0}) | Punkt A setzen (aktuell {0}) | "jetzt" is odd here; "現在" means the currently set position ("aktuell"). |
| `VideoPlayer_SetPointBWithTime` | Punkt B setzen (jetzt {0}) | Punkt B setzen (aktuell {0}) | Same as VideoPlayer_SetPointAWithTime. |
| ⚠ `WebViewerWindow_NoPinNotice.Title` | Keine PIN erforderlich | Zugriff ohne PIN möglich | This is a warning InfoBar ("published without PIN"); "Keine PIN erforderlich" reads like a neutral setting value, not a warning. |
| `WebViewerWindow_PinRequiredDescription.Text` | Wenn aktiviert, können nur Geräte die Bibliothek ansehen, die den QR-Code öffnen oder nach Eingabe der URL die PIN eingeben | Wenn aktiviert, können nur Geräte die Bibliothek ansehen, die den QR-Code scannen oder nach Eingabe der URL die PIN eingeben | You scan a QR code ("den QR-Code scannen"); "öffnen" is a literal rendering. Matches WebViewerWindow_ConnectSectionDescription. |
| `TagManager_Category.Text` | Tag-Kategorie | Tag-Kategorien | Header of the category list (en Tag categories), next to the "Tags" list header which is plural |
| `Config_Thumbnail_Name` | Miniaturansicht | Miniaturansichten | Settings page name for thumbnails in general (en Thumbnails); singular "Miniaturansicht" reads like one image. Matches "Einstellungen für Miniaturansichten" on the page |

</details>

<details><summary>記号・括弧・スペース（10 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `UpdateNotification_Status_FailedNetwork` | Das Update konnte nicht heruntergeladen werden. Überprüfen Sie Ihre Netzwerkverbindung und versuchen Sie es erneut, oder aktualisieren Sie manuell über die Downloadseite. | Das Update konnte nicht heruntergeladen werden. Überprüfen Sie Ihre Netzwerkverbindung, und versuchen Sie es erneut, oder aktualisieren Sie manuell über die Downloadseite. | Comma before "und versuchen Sie es erneut" is used in all other equivalent messages (Microsoft style); make consistent. |
| `WebViewerWeb_LoginLocked` | Zu viele Fehlversuche. Warten Sie etwa eine Minute und versuchen Sie es erneut. | Zu viele Fehlversuche. Warten Sie etwa eine Minute, und versuchen Sie es erneut. | Comma before "und versuchen Sie es erneut" as in the other messages of this pattern (Microsoft style). |
| `Viewer_ContextCreateNewAlbum` | Neues Album erstellen | Neues Album erstellen... | ja has "..." (opens a dialog); de already uses "Neues Album erstellen..." for the same command in AlbumRepository_ContextCreateAlbum |
| `Viewer_ContextRenameFile` | Umbenennen | Umbenennen... | ja has "..." (opens the rename dialog); de already uses "Umbenennen..." in AlbumRepository_ContextRenameAlbum |
| `Viewer_ContextRecreateThumbnail` | Miniaturansicht neu erstellen | Miniaturansicht neu erstellen... | ja has "..." (opens the thumbnail picker window); keep ellipsis where the master has it |
| `TagRepository_TagButton.ToolTipService.ToolTip` | Klicken, um zu diesem Tag zu wechseln; Strg+Klick, um ihn mit AND hinzuzufügen. Elemente hier ablegen, um sie mit dem Tag zu versehen | Klicken, um zu diesem Tag zu wechseln. Strg+Klick, um ihn als AND-Bedingung hinzuzufügen. Elemente hier ablegen, um sie mit dem Tag zu versehen. | Source has two/three full sentences ending in a period; de joined them with ";" and dropped the final period. "als AND-Bedingung" matches ja AND 条件 |
| `EnvironmentConfigPage_RestartNotice.Message` | Änderungen an Design, Akzentfarbe und Hintergrundeffekt werden sofort übernommen | Änderungen an Design, Akzentfarbe und Hintergrundeffekt werden sofort übernommen. | Full sentence (InfoBar message); ja/en end with a period |
| `LogConsole_CopyFailed` | In die Zwischenablage konnte nicht kopiert werden. Warten Sie einen Moment, und versuchen Sie es erneut | In die Zwischenablage konnte nicht kopiert werden. Warten Sie einen Moment, und versuchen Sie es erneut. | Final period missing on the second sentence (ja/en have it) |
| `WebViewerWindow_HttpsDescription.Text` | Verschlüsselt die Verbindung. Ein Zertifikat ist erforderlich | Verschlüsselt die Verbindung. Ein Zertifikat ist erforderlich. | Two sentences; first ends with a period, second did not (ja ends with 。) |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | z. B. 600, 10:00, 10m, 1h30m | z. B. 600; 10:00; 10m; 1h30m | Same dialog as the file-size placeholder, which now separates examples with ";" (decimal-comma rule); use the same separator |

</details>

<details><summary>文法（6 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `UpdateNotification_Status_Applying` | Update wird installiert und neu gestartet... | Update wird installiert, MediaDeck wird neu gestartet... | "Update wird installiert und neu gestartet" says the update itself is restarted; the app is what restarts. |
| ⚠ `DuplicateDetector_HashType_Pre` | Erstes 1 MB (schnell) | Erste 1 MB (schnell) | "Erstes 1 MB" (neuter singular) is unidiomatic; German says "die ersten 1 MB". |
| `VideoPlayer_ThumbnailSet` | Miniaturansicht auf aktuellen Frame festgelegt | Miniaturansicht wurde auf den aktuellen Frame festgelegt | Missing article ("auf aktuellen Frame"); other success messages in German use full sentences. |
| `WebViewerWeb_UnsupportedVideo` | Dieses Videoformat kann im Browser nicht abgespielt werden. Laden Sie es herunter oder kopieren Sie die URL und öffnen Sie sie in einem externen Player wie VLC. | Dieses Video kann im Browser nicht abgespielt werden, da das Format nicht unterstützt wird. Laden Sie es herunter oder kopieren Sie die URL und öffnen Sie sie in einem externen Player wie VLC. | In the original, "es" in "Laden Sie es herunter" refers to "Videoformat" (download the format). Make "Video" the subject. |
| `WebViewerWindow_QrCodeDescription.Text` | Ist eine PIN erforderlich, wird der Viewer nach dem Scannen bereits angemeldet geöffnet. Zeigen Sie ihn niemandem. | Ist eine PIN erforderlich, wird der Viewer nach dem Scannen bereits angemeldet geöffnet. Zeigen Sie den QR-Code niemandem. | "Zeigen Sie ihn niemandem" — "ihn" can be read as referring to "der Viewer"; name the QR code explicitly. |
| `FolderManager_ScanFailed_Message` | Die folgenden Ordner konnten nicht gescannt werden. Prüfen Sie, ob das Laufwerk verbunden ist und der Ordner existiert.⏎{0} | Die folgenden Ordner konnten nicht gescannt werden. Prüfen Sie, ob das Laufwerk verbunden ist und die Ordner vorhanden sind.⏎{0} | "der Ordner existiert" is singular although it refers to "die folgenden Ordner" (plural list) |

</details>

<details><summary>数・複数形（24 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MapViewer_SetLocationHereFormat` | Ort von {0} ausgewählten Elementen hier festlegen | Ort hier festlegen ({0} ausgewählt) | "von {0} ausgewählten Elementen" is wrong for 1 (count can be 1); "ausgewählt" does not inflect, so it reads correctly for any number |
| `MapViewer_LocationSetFormat` | Ort von {0} Elementen festgelegt | Ort für {0} Element(e) festgelegt | "{0} Elementen" is wrong when 1 item is updated; use Element(e) like en item(s) |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | z. B. 400MB, 1.5GB, 512KB | z. B. 400 MB; 1,5 GB; 512 KB | German uses decimal comma and a space before units; FileSizeText.TryParse accepts "1,5 GB" and spaces. Semicolons avoid confusion with the decimal comma |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | Geben Sie eine Größe wie „400MB“ oder „1.5GB“ ein (ohne Einheit in Byte). | Geben Sie eine Größe wie „400 MB“ oder „1,5 GB“ ein (Werte ohne Einheit gelten als Byte). | Decimal comma (parser accepts it); "(ohne Einheit in Byte)" is elliptic/unclear |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | z. B. 1/250, 0.5, 2 | z. B. 1/250; 0,5; 2 | German decimal comma (MetadataValueParser normalizes "0,5"); semicolons avoid ambiguity with the decimal comma |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | Geben Sie eine Verschlusszeit wie „1/250“, „0.5“ oder „2“ ein. | Geben Sie eine Verschlusszeit wie „1/250“, „0,5“ oder „2“ ein. | German decimal comma, consistent with placeholder |
| ⚠ `MoveFilesDialog_Description` | Wählen Sie den Zielordner für {0} Dateien aus. Sie können einen Ordner innerhalb Ihrer hinzugefügten Ordner auswählen. | Zu verschiebende Dateien: {0}. Wählen Sie einen Zielordner aus. Sie können einen Ordner innerhalb Ihrer hinzugefügten Ordner auswählen. | "für {0} Dateien" is wrong when moving 1 file (fileCount can be 1); label + number reads correctly for any count |
| ⚠ `CloseWindowDialog_MessageFormat` | In diesem Fenster sind {0} Registerkarten geöffnet. Möchten Sie diese Registerkarten in ein anderes Fenster verschieben? Andernfalls werden sie geschlossen. | Geöffnete Registerkarten in diesem Fenster: {0}. Möchten Sie sie in ein anderes Fenster verschieben? Andernfalls werden sie geschlossen. | Dialog is shown with 1 tab too (only 0 skips it): "1 Registerkarten" is wrong. Label + number works for any count |
| `TabViewModel_OtherTabsFormat` | {0} und {1} weitere Registerkarten | {0} und {1} weitere | Called only when a window has 2+ tabs, so {1} is often 1: "1 weitere Registerkarten" is wrong. "weitere" is the same for singular and plural (Registerkarte is feminine) |
| ⚠ `Pdf_PagesCountFormat` | {0} Seiten | {0} S. | Thumbnail badge; "1 Seiten" is wrong for 1-page PDFs (common). "S." is the standard German abbreviation for Seite/Seiten and fits the small badge |
| ⚠ `BulkThumbnailRegeneration_ItemCountFormat` | {0} Elemente | {0} Element(e) | Per-media-type count can be 1 ("1 Elemente" is wrong); use Element(e) like en item(s) |
| `StatusBar_LogErrors_ToolTipFormat` | Es wurden {0} Fehler protokolliert. Klicken Sie, um die Protokollkonsole zu öffnen | Protokollierte Fehler: {0}. Klicken Sie, um die Protokollkonsole zu öffnen. | "Es wurden 1 Fehler protokolliert" has wrong verb agreement when 1 error is logged (common); label + number works for any count. Also adds the missing final period |
| `FileRecycler_MovedToRecycleBin` | {0} Dateien in den Papierkorb verschoben | {0} Datei(en) in den Papierkorb verschoben | Called with count 1 when a single file is recycled (most common case): "1 Dateien" is wrong. Datei(en) as A did with Element(e) |
| `FileRecycler_MoveFailed_Message` | {0} Dateien konnten nicht in den Papierkorb verschoben werden. Stellen Sie sicher, dass sie nicht in einer anderen App geöffnet sind. | Dateien, die nicht in den Papierkorb verschoben werden konnten: {0}. Stellen Sie sicher, dass sie nicht in einer anderen App geöffnet sind. | Count can be 1 ("1 Dateien konnten"); label + number reads correctly for any count, as A did for MoveFilesDialog/CloseWindowDialog |
| `FileRelocator_Moved` | {0} Dateien verschoben | {0} Datei(en) verschoben | Count is 1 when a single file is moved (common): "1 Dateien" is wrong |
| `FileRelocator_MoveSkipped_Message` | {0} Dateien wurden nicht verschoben, da am Ziel eine Datei mit demselben Namen vorhanden ist oder sie sich bereits dort befinden. | Übersprungene Dateien: {0}. Am Ziel ist bereits eine Datei mit demselben Namen vorhanden, oder die Dateien befinden sich bereits dort. | Count can be 1 ("1 Dateien wurden"); label + number works for any count |
| `FileRelocator_MoveFailed_Message` | {0} Dateien konnten nicht verschoben werden. Stellen Sie sicher, dass sie nicht in einer anderen App geöffnet sind. | Dateien, die nicht verschoben werden konnten: {0}. Stellen Sie sicher, dass sie nicht in einer anderen App geöffnet sind. | Count can be 1 ("1 Dateien konnten"); label + number works for any count |
| ⚠ `FileReanalyzer_PartialResult` | {0} Dateien wurden erneut analysiert, aber bei {1} Dateien bestehen weiterhin Lesefehler. | {0} Datei(en) erneut analysiert. Bei {1} Datei(en) bestehen weiterhin Lesefehler. | Only shown when both counts are >=1, so either can be 1 ("1 Dateien wurden"); verbless first clause + Datei(en) works for any count |
| `LogConsole_CopiedSelectedFormat` | {0} ausgewählte Protokolleinträge kopiert | Ausgewählte Protokolleinträge kopiert: {0} | Count is 1 when one log entry is selected (common); label + number works for any count |
| `LogConsole_CopiedFilteredFormat` | {0} Protokolleinträge kopiert | Protokolleinträge kopiert: {0} | Count can be 1; label + number works for any count |
| `StatusBar_ItemCountFormat` | {0} Elemente | {0} Element(e) | A search can return 1 item ("1 Elemente"); same ja "{0} 件" is already "{0} Element(e)" in BulkThumbnailRegeneration_ItemCountFormat |
| `StatusBar_PartialItemCountFormat` | {0} / {1} Elemente | {0} / {1} Element(e) | Kept parallel with StatusBar_ItemCountFormat |
| `StatusBar_SearchingItemCountFormat` | {0} Elemente (Suche läuft…) | {0} Element(e) (Suche läuft...) | Loaded count can be 1 while searching; parallel with StatusBar_ItemCountFormat |
| `WebViewerWeb_ResultCountFormat` | {0} Elemente | {0} Element(e) | Web viewer search can return 1 item; same wording as the app status bar |

</details>

<details><summary>はみ出しの恐れ（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `CloseWindowDialog.PrimaryButtonText` | In anderes Fenster verschieben | Verschieben | ContentDialog with 3 buttons gives each ~160 px; "In anderes Fenster verschieben" (30 chars, en 22) will be clipped. Message already says where to move |
| ⚠ `CloseWindowDialog.SecondaryButtonText` | Ohne Verschieben schließen | Nicht verschieben | "Ohne Verschieben schließen" is long for a 3-button ContentDialog and awkward; message states that tabs are closed otherwise |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 11 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Wertvorschläge werden geladen… | Wertvorschläge werden geladen... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Schlüssel werden geladen… | Schlüssel werden geladen... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Entfernen |
| `PropertyComparisonDialog_Error_CannotParseValue` | Der Wert kann nicht als {0} interpretiert werden. | Der Wert kann nicht interpretiert werden. Überprüfen Sie das Format. |
| `Group_Date_YearMonthFormat` | {1}/{0} | {1:D2}.{0} |
| `Viewer_SearchingTitle.Text` | Suche läuft… | Suche läuft... |
| `StatusBar_Searching` | Suche läuft… | Suche läuft... |
| `Duplicate_Detecting.Text` | Suche läuft… | Suche läuft... |
| `WebViewerWeb_Loading` | Wird geladen… | Wird geladen... |
| `WebViewerWindow_ImportCertificateButton.Content` | Importieren… | Importieren... |
| `WebViewer_Status_Starting` | Wird gestartet… | Wird gestartet... |

</details>

<details><summary>見つけたが変えなかったもの（33 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `(all "..." menu/placeholder strings, e.g. AlbumRepository_ContextCreateAlbum.Text)` | Three periods "..." instead of typographic ellipsis "…"; source ja/en mixes both (31 "..." vs 9 "…") | Kept identical to the source usage as the brief asks; should be decided globally for all languages |
| `Archive_FilesCountFormat` | "{0} Dateien" reads "1 Dateien" for a 1-file archive (en has the same "1 files") | Rare case; a proper fix needs singular/plural resources in code (see code_issues). PDF badge was fixed with the abbreviation "S." |
| `Statistics_Summary` | "{0} Elemente, {1}" is wrong only for a library with exactly 1 item | Very rare; needs plural support in code |
| `FolderManager_ItemCountSuffix.Text / FileChangeSync_ShowingSuffix.Text / Duplicate_FileCountSuffix.Text` | Plural noun suffix after a number in a separate Run; wrong when the count is 1 | Number and noun are in separate controls; needs code change (Duplicate groups always have 2+ files, so that one is fine) |
| `TagManager_* / Details_* (gender of "Tag")` | Duden lists "das Tag" (neuter) for the IT sense; the file consistently uses masculine "der Tag" ("Neuen Tag hinzufügen", "Übergeordneter Tag") | Masculine is widely used and consistent across both halves of the file; switching would be a glossary change touching many keys |
| `TagRepository_SortOrder_Count / Sort_UsageCount / Details_UsageCount.Text / SearchProperty_UsageCount / SortItemKey_UsageCount` | "Verwendungsanzahl" is a slightly stiff compound ("Anzahl der Verwendungen" / "Verwendungen" would be more natural) | Understandable, used consistently in 5 places incl. a 200 px duplicate card; taste-level |
| `FilterCreator_FilePath_Prefix.Text / FilterCreator_FilePath_Suffix.Text / FilterCreator_Tag_Prefix.Text / FilterCreator_Tag_Suffix.Text / FilterCreator_FolderGroup_Include / FilterCreator_FolderGroup_Exclude` | Sentence fragments ("Tag " + … + " suchen") that would not combine grammatically with the ComboBox items | No usage found in XAML/C# (dead keys); not worth changing until reused |
| `RenameAlbumDialog_Error_Duplicate` | ja says "same name", en/de say "same path" | de follows en; path is the actual uniqueness criterion. Source inconsistency for the ja/en reviewers |
| `CloseWindowDialog.PrimaryButtonText / SecondaryButtonText` | Shortened to avoid clipping in a 3-button ContentDialog | Proposed change; needs a real-device check at 100%/125% scaling |
| `Group_Date_YearMonthFormat` | "{1}/{0}" renders e.g. "3/2024" (no zero padding). German readers expect "03/2024" or "März 2024". | "{1:D2}" would change the placeholder text, and RepositoryConsistencyTests compares placeholders including format specifiers against ja, so CI would fail. Needs a test exception or a code change (for example passing a formatted month name). |
| `FileRecycler_MovedToRecycleBin` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `FileRecycler_MoveFailed_Message` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `FileRelocator_Moved` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `FileRelocator_MoveSkipped_Message` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `FileRelocator_MoveFailed_Message` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `StatusBar_ItemCountFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `StatusBar_PartialItemCountFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `StatusBar_SearchingItemCountFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `WebViewerWeb_ResultCountFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `LogConsole_CopiedSelectedFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `LogConsole_CopiedFilteredFormat` | Fixed plural "{0} Dateien/Elemente/Protokolleinträge" gives "1 Dateien" when the count is 1 (the code calls it with a count of 1 or more). | Needs singular/plural key pairs in code (as already done for FilesManager_RemovedSingle/Multiple). A colon form ("Verschoben: {0}") would avoid it but reads poorly in full sentences, and en has the same issue. |
| `TagManager_DeleteTagConfirmation_Title` | "Tag" is used as masculine throughout (der/diesen/einen Tag). Microsoft terminology and many apps use neuter "das Tag" to avoid confusion with "der Tag" (day). | Duden allows both genders, and the whole language is consistently masculine. Switching would touch about 8 strings in both halves; left for a native decision. |
| `Viewer_ContextMoveFile` | Ellipsis is "..." (three periods) in some strings and "…" in others (e.g. "Wird gestartet..." vs "Suche läuft…"). German typography and Windows use "…". | Each German string follows its Japanese source, which itself mixes both forms. Normalize in all languages together, not in de alone. |
| `WebViewerWeb_UnsupportedFile` | Comma before "oder"/"und" joining two imperative clauses is used in some strings ("…, oder aktualisieren Sie…") and not in others ("Erstellen Sie eines oder importieren Sie eines…"). | Both are correct under current German rules; only the "und versuchen Sie es erneut" pattern was aligned to the majority. Full normalization is a style decision. |
| `Tab_DefaultNameFormat` | "Registerkarte {0}" is about twice as long as en "Tab {0}" in tab headers. | "Registerkarte" is used consistently for tabs across de (Microsoft term). Changing only the default name would be inconsistent. Check tab width on a real device. |
| `PropertyComparisonDialog_Error_CannotParseValue` | {0} is filled with Descriptor.ValueType.Name, which is a raw .NET type name (e.g. "Int32", "DateTime"). Users see English type names inside a German sentence. | Needs a code change to pass a localized type description. |
| `WebViewerWindow_CertificateValidityLabel.Text` | "Gültig" as a row label before "date – date" is terse; "Gültigkeitszeitraum" is more precise. | Acceptable as is ("Gültig: von – bis"), and the longer word may be too wide for the grid label column. Needs a real-device check. |
| `WebViewerWeb_UnsupportedVideo / WebViewerWeb_UnsupportedFile / WebViewerWindow_NoCertificate.Text / WebViewerWindow_CertificateExpired.Text / WebViewerWindow_ConnectSectionDescription.Text / WebViewerWindow_CertificateMismatchNotice.Message / WebViewer_Error_CertificateMissing / WebViewer_Error_CertificatePasswordRequired` | No comma before "oder/und" joining two imperative clauses, while the update/feedback messages use one | Both are correct under current rules; B deliberately aligned only the "und versuchen Sie es erneut" pattern. Style decision, not reversed |
| `Statistics_Summary / Archive_FilesCountFormat / LogConsole_CountFormat` | Fixed plural ("1 Elemente", "1 Dateien", "1 Einträge") for a count of 1 | Kept A decision: very rare (library or archive with one item, log with one entry); fix would need plural support in code |
| `FolderManager_ItemCountSuffix.Text / FileChangeSync_ShowingSuffix.Text / ThumbnailPicker_ItemCountSuffix.Text (UI)` | Plural noun in a separate Run after the number | Number and noun are separate controls; needs code change |
| `Viewer_AddFolderDialog_Content` | "Bibliotheksordner" while Folder Manager labels them "Hinzugefügte Ordner" | Understandable and more natural in this sentence (it is followed by "werden hinzugefügt"); taste |
| `FilterCreator_FolderGroup_Include / FilterCreator_FolderGroup_Exclude` | Still "In Ordnergruppe" / "Außerhalb von Ordnergruppen" | Dead keys (no usage), left as A noted |
| `Group_FileSize_* vs Group_Duration_* / FilterCreator_Duration_Preset*` | Ranges use a spaced en dash for sizes ("100 KB – 1 MB") but an unspaced one for durations ("1–10 Min.") | Each list is internally consistent and both forms are acceptable German typography |

</details>

## スペイン語 (`es`)

修正 109 件（うちネイティブ確認推奨 23 件、⚠ 印）。

<details><summary>誤訳・文脈違い（9 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `ScanConfigPage_TargetExtensionsHeader.Text` | Extensiones de destino | Extensiones incluidas | "de destino" means destination; here "target" means the extensions included in the scan. |
| ⚠ `Config_Scan_Description` | Configurar las extensiones de destino y el método de escaneo | Configurar las extensiones incluidas y el método de escaneo | "extensiones de destino" = destination extensions; use the same wording as the page header. |
| ⚠ `SearchToken_ExcludedFormat` | Excluir: {0} | Excluido: {0} | Prefix added to the tooltip of an excluded condition (SearchConditionViewModel.DecorateToolTip); it marks a state, not a command. "Excluir:" reads as an instruction. |
| `RenameAlbumDialog_Error_NotFound` | No se encontró el álbum de destino. | No se encontró el álbum. | "álbum de destino" = destination album; the message refers to the album being renamed (対象のアルバム). |
| `BulkThumbnailRegeneration_TargetFiles.Text` | Archivos de destino | Archivos que se procesarán | "Archivos de destino" means destination files; this header introduces the list of files to be regenerated (対象ファイル). |
| ⚠ `DuplicateDetector_SummaryFormat` | {0} grupos · {1} archivos · {2} recuperables | {0} grupos · {1} archivos · {2} liberables | {2} is the disk space taken by the duplicates (reclaimable); "recuperables" suggests recovering files. "liberables" = space that can be freed. |
| ⚠ `WebViewerWindow_PinRequiredDescription.Text` | Si se activa, solo pueden ver la biblioteca los dispositivos que escaneen el código QR o escriban el PIN después de la URL | Si se activa, solo pueden ver la biblioteca los dispositivos que escaneen el código QR o escriban el PIN después de abrir la URL | "escriban el PIN después de la URL" reads as typing the PIN after the URL text; meaning is entering the PIN after opening/entering the URL. |
| ⚠ `FileChangeFilter_Renamed` | Cambiados | Renombrados | ja 名前変更 / en Renamed. "Cambiados" means "changed" (moved/deleted files are also changed), so the filter option is misleading. Plural adjective matches the other options (Movidos, Eliminados, Agregados). |
| ⚠ `FileChangeType_Renamed` | Cambiado | Renombrado | Card badge for the same change type; must match the filter option (docs rule FileChangeFilter_*/FileChangeType_*). "Cambiado" = changed, not renamed. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Viewer_ShortcutDeleteKey` | Delete | Supr | Key-name convention: es localizes keyboard key labels like the physical es-ES keyboard ("Mayús" for Shift is now used in both halves); the Delete key is labelled "Supr" on Spanish keyboards and in Windows es-ES accelerator text (de uses "Entf" the same way). |

</details>

<details><summary>言語内の不統一・参照先との食い違い（37 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `ScanConfigPage_Description` | Configurar las extensiones de destino y el método de escaneo | Configurar las extensiones incluidas y el método de escaneo | Same "de destino" calque; align with the header (key currently unused in code). |
| ⚠ `Duplicate_IntroMessage.Text` | Elija un método de comparación y haga clic en «Iniciar detección». «Primer 1 MB» es más rápido, pero en raras ocasiones puede agrupar archivos distintos. | Elija un método de comparación y haga clic en «Iniciar detección». «1 MB inicial» es más rápido, pero en raras ocasiones puede agrupar archivos distintos. | Must quote the actual option label DuplicateDetector_HashType_Pre (changed to "1 MB inicial (rápido)"). |
| `WebViewerWeb_LoadFailed` | No se pudo cargar. Compruebe que MediaDeck se esté ejecutando en el equipo. | No se pudo cargar. Compruebe que MediaDeck se esté ejecutando en su PC. | The rest of the language uses "PC" (este PC); on a phone web page "el equipo" is ambiguous (the phone is also a device). |
| `WebViewerWeb_LoginDescription` | Escriba el PIN de 6 dígitos que aparece en la configuración de MediaDeck (Visor web) del equipo. | Escriba el PIN de 6 dígitos que aparece en la configuración de MediaDeck (Visor web) de su PC. | "PC" as everywhere else in the language; "el equipo" is ambiguous when read on the phone. |
| `WebViewerWindow_HostNameBox.PlaceholderText` | Ejemplo: mediadeck.home | Ej.: mediadeck.home | All other example placeholders in es use "Ej.:"; this one alone used "Ejemplo:". |
| `ThumbnailPicker_VideoPreviewHint.Text` (UI) | Elija la posición de reproducción y haga clic en «Regenerar» (, . = 1 fotograma; Shift+←/→ = 1 s) | Elija la posición de reproducción y haga clic en «Regenerar» (, . = 1 fotograma; Mayús+←/→ = 1 s) | Modifier keys are localized in es (LogConsole_DetailTextBox uses "Mayús"); Microsoft es-ES key name for Shift is "Mayús". |
| `Viewer_ExecuteError_Failed` | Se produjo un error al abrir el archivo. | Se ha producido un error al abrir el archivo. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). "Se ha producido un error" is the Microsoft es-ES phrase, as in App_StartupError_Message. |
| `ConfigStore_LoadError_CorruptedWithBackup` | El archivo de configuración de la aplicación está dañado. Se usará la configuración predeterminada. El archivo original se guardó en {0}. | El archivo de configuración de la aplicación está dañado. Se usará la configuración predeterminada. El archivo original se ha guardado en {0}. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `StateStore_LoadError_CorruptedWithBackup` | El archivo de estado está dañado. Se usará el estado predeterminado. El archivo original se guardó en {0}. | El archivo de estado está dañado. Se usará el estado predeterminado. El archivo original se ha guardado en {0}. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `StateStore_LoadError_Unexpected` | Se produjo un error al cargar el estado. Se usará el estado predeterminado. | Se ha producido un error al cargar el estado. Se usará el estado predeterminado. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `StateStore_SaveError_Unexpected` | Se produjo un error al guardar el estado. | Se ha producido un error al guardar el estado. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `Feedback_SubmitSuccess_Message` | Se enviaron sus comentarios. Gracias por su colaboración. | Se han enviado sus comentarios. Gracias por su colaboración. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `UpdateNotification_Status_RestartPending` | Se aplicó la actualización. Reinicie MediaDeck para completarla. | Se ha aplicado la actualización. Reinicie MediaDeck para completarla. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `UpdateResult_AppliedFormat` | MediaDeck se actualizó a v{0}. | MediaDeck se ha actualizado a v{0}. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `About_UpdateStatus_FailedRateLimited` | No se pudieron buscar actualizaciones porque se enviaron demasiadas consultas a GitHub. Inténtelo de nuevo más tarde. | No se pudieron buscar actualizaciones porque se han enviado demasiadas consultas a GitHub. Inténtelo de nuevo más tarde. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FilesManager_RemovedSingle` | Se quitó el archivo de la base de datos | Se ha quitado el archivo de la base de datos | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FilesManager_RemovedMultiple` | Se quitaron {0} archivos de la base de datos | Se han quitado {0} archivos de la base de datos | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). Only used for 2 or more files (Single variant exists). |
| `FileReadProblem_Unreadable_Single` | No se pudo leer el contenido de «{0}», por lo que se registró con estado de error. | No se pudo leer el contenido de «{0}», por lo que se ha registrado con estado de error. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FileReadProblem_Unreadable_Multiple` | No se pudo leer el contenido de {0} archivos, entre ellos «{1}», por lo que se registraron con estado de error. | No se pudo leer el contenido de {0} archivos, entre ellos «{1}», por lo que se han registrado con estado de error. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FileRelocator_MoveSkipped_Title` | Hay archivos que no se movieron | Hay archivos que no se han movido | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). (Skipped, not a failure, so not a "No se pudo" case.) |
| `VideoPlayer_SnapshotSaved` | Se guardó la imagen fija: {0} | Se ha guardado la imagen fija: {0} | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `VideoPlayer_ThumbnailSet` | Se estableció el fotograma actual como miniatura | Se ha establecido el fotograma actual como miniatura | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `Duplicate_ErrorInfoBar.Message` | Se produjo un error durante la detección. Consulte el registro para obtener más información. | Se ha producido un error durante la detección. Consulte el registro para obtener más información. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FileReanalyzer_SucceededSingle` | Se volvió a analizar el archivo y se restauró su estado normal. | Se ha vuelto a analizar el archivo y se ha restaurado su estado normal. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `FileReanalyzer_SucceededMultiple` | Se volvieron a analizar {0} archivos y se restauró su estado normal. | Se han vuelto a analizar {0} archivos y se ha restaurado su estado normal. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). Only used for 2 or more files. |
| `WebViewerWindow_CertificateGenerated` | Se creó el certificado. | Se ha creado el certificado. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `WebViewerWindow_CertificateImported` | Se importó el certificado. | Se ha importado el certificado. | Cross-half: A switched just-completed actions to the Spain present perfect; aligned this B-half message (kept "No se pudo..."). |
| `WebViewerWindow_HostNameDescription.Text` | Si asignó un nombre a este PC con su propio servidor DNS o el archivo hosts, escríbalo para usarlo en la URL y el código QR | Si ha asignado un nombre a este PC con su propio servidor DNS o el archivo hosts, escríbalo para usarlo en la URL y el código QR | Spain Spanish uses the present perfect for a past action relevant now ("Si ha asignado"); aligns with the cross-half tense convention. |
| `SortItemKey_Location` | Coordenadas | Ubicación | 位置情報 is "Ubicación" in the B half (FilterCreator_Location_ShortTitle, description "información de ubicación (coordenadas)") and in MapViewer strings; "Coordenadas" here was the only label using a different term for the same sort/filter concept. |
| `FilterCreator_Location_Title` | Filtro de coordenadas | Filtro de ubicación | Same filter is titled "Ubicación" in FilterCreator_Location_ShortTitle (B half); align the long title. |
| `FilterCreator_Location_Contains_True` | Con información de coordenadas | Con información de ubicación | Align with the filter name "Ubicación" and its description "información de ubicación (coordenadas)"; "información de coordenadas" is also an awkward collocation. |
| `FilterCreator_Location_Contains_False` | Sin información de coordenadas | Sin información de ubicación | Same as FilterCreator_Location_Contains_True. |
| `FilterItem_Location_Contains_True` | Con información de coordenadas | Con información de ubicación | Chip text for the same option; must match FilterCreator_Location_Contains_True. |
| `FilterItem_Location_Contains_False` | Sin información de coordenadas | Sin información de ubicación | Chip text for the same option; must match FilterCreator_Location_Contains_False. |
| `TagManager_Detail.Text` | Detalles | Descripción | ja 説明 / en Description: the tag's description field is labelled "Descripción" in NewTagDialog_DescriptionLabel and as a search property; "Detalles" here names the same field differently. |
| `TagManager_DetailInput.PlaceholderText` | Escriba los detalles | Escriba una descripción | Same placeholder (説明を入力) is "Escriba una descripción" in NewTagDialog and TagCategoryEditDialog. |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | Tipo de ejecución | Método de ejecución | ja 実行方法 in both keys; this label sits in the same FolderGroupExecutionConfigView as ExecConfig_ExecutionType ("Método de ejecución"), so the same term is needed. |

</details>

<details><summary>不自然・直訳調の表現（21 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MapViewer_LocationSetFormat` | Se estableció la ubicación de {0} elementos | Se ha establecido la ubicación de {0} elementos | Just-completed action: Spain Spanish uses the present perfect ("Se ha establecido"); simple preterite reads as Latin American. |
| `AlbumRepository_SmartAlbumUpdated` | Se actualizaron las condiciones de búsqueda de «{0}» con la búsqueda actual. | Se han actualizado las condiciones de búsqueda de «{0}» con la búsqueda actual. | Just-completed action: es-ES present perfect. |
| `FileChangeSync_Description.Text` | Se detectaron archivos movidos o eliminados fuera de la aplicación. | Se han detectado archivos movidos o eliminados fuera de la aplicación. | es-ES present perfect for a result relevant now. |
| `App_StartupError_Message` | Se produjo un error durante el inicio y la aplicación se cerrará: {0} | Se ha producido un error durante el inicio y la aplicación se cerrará: {0} | "Se ha producido un error" is the standard Microsoft es-ES error phrase. |
| ⚠ `App_StartupError_DatabaseTooNew` | La base de datos se actualizó con una versión más reciente de MediaDeck y esta versión no puede abrirla (versión de la base de datos: {0}; versión compatible: {1}). Actualice MediaDeck a la versión más reciente. | La base de datos se ha actualizado con una versión más reciente de MediaDeck y esta versión no puede abrirla (versión de la base de datos: {0}; versión compatible: {1}). Actualice MediaDeck a la versión más reciente. | es-ES present perfect for past event with present relevance. |
| ⚠ `TagManager_DropAsChild` | Convertir en secundaria de «{0}» | Convertir en etiqueta secundaria de «{0}» | "Convertir en secundaria de" is elliptical and unclear as a drop caption; name the noun (parent/child = principal/secundaria). |
| ⚠ `Config_Thumbnail_Description` | Configurar el tamaño de creación de las miniaturas y otras opciones | Configurar el tamaño de las miniaturas que se crean y otras opciones | "tamaño de creación" is a literal calque of 作成サイズ. |
| `BulkThumbnailRegeneration_RunStatus_Completed` | Se completó toda la regeneración | Regeneración completada | "Se completó toda la regeneración" is awkward; status line should be a short noun phrase like the other statuses. |
| `BulkThumbnailRegeneration_RunStatus_Canceled` | Se interrumpió el proceso | Regeneración interrumpida | Short status noun phrase, matching en and the "Interrumpir" button. |
| ⚠ `Viewer_AddFolderDialog_Content` | Como esta ubicación no está registrada en la biblioteca, se agregarán y escanearán las siguientes carpetas.⏎⏎{0} | Estos elementos están fuera de las carpetas de la biblioteca, por lo que se agregarán y escanearán las siguientes carpetas.⏎⏎{0} | Dropped items can come from several locations (several folders listed), so singular "esta ubicación" is misleading; follows en meaning. |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | No se volverá a notificar esta versión. Puede seguir actualizando desde «Acerca de MediaDeck». | No se le volverá a avisar de esta versión. Aún podrá actualizar desde «Acerca de MediaDeck». | "notificar esta versión" lacks the person; "seguir actualizando" reads as "keep updating" instead of "you can still update". |
| ⚠ `SortManager_PriorityHint.Text` | Se ordena con prioridad de arriba abajo | Los criterios de arriba tienen prioridad | "Se ordena con prioridad de arriba abajo" is a literal calque; state plainly that upper criteria take precedence. |
| `Group_Resolution_8K` | 8K o más (4320p o más) | 8K (4320p o más) | "8K o más (4320p o más)" repeats "o más"; align with the other buckets ("4K (2160p o más)"). |
| ⚠ `FilterCreator_Location_Description` | Filtra según si tienen información de ubicación (coordenadas), como GPS. | Filtra según si tienen información de ubicación (coordenadas), por ejemplo, de GPS. | ", como GPS" dangling after the parenthesis; "por ejemplo, de GPS" reads naturally. |
| ⚠ `DuplicateDetector_HashType_Pre` | Primer 1 MB (rápido) | 1 MB inicial (rápido) | "Primer 1 MB" is a calque of "First 1 MB" (singular "primer" + numeral); "1 MB inicial" is idiomatic. |
| `TagManager_NewTagName` | Etiqueta nueva | Nueva etiqueta | Default name for a newly created item: Windows/Spanish convention is "Nueva carpeta"-style ("Nueva etiqueta"), matching "Nueva categoría de etiquetas" in the same dialog family. |
| ⚠ `VideoPlayer_SetPointAWithTime` | Establecer punto A (ahora {0}) | Establecer punto A (actual: {0}) | {0} is the currently set A point (code), "ahora" (now) reads as the playback position; "actual: {0}" = current value. |
| ⚠ `VideoPlayer_SetPointBWithTime` | Establecer punto B (ahora {0}) | Establecer punto B (actual: {0}) | Same as point A: {0} is the currently set B point; "ahora" is misleading. |
| `WebViewerWindow_Notice.Message` | Explore la biblioteca desde el navegador de un teléfono o una tableta. Úselo solo en una red de confianza, como la de su casa. Solo pueden conectarse los dispositivos de la misma red local. | Explore la biblioteca desde el navegador de un teléfono o una tableta. Use esta función solo en una red de confianza, como la de su casa. Solo pueden conectarse los dispositivos de la misma red local. | "Úselo" has no clear antecedent (the nearest noun is "biblioteca"/"tableta", feminine). |
| ⚠ `Feedback_Category_Other` | Pregunta u otro | Pregunta u otro asunto | "Pregunta u otro" sounds truncated as a category name next to "Informe de error" / "Solicitud de característica". |
| ⚠ `PdfBulkThumbnailConfig_PageNumberHint.Text` (UI) | Se especifica empezando por 1 | La numeración empieza en 1 | "Se especifica empezando por 1" is literal; align with sibling headers "(empieza en 1)". |

</details>

<details><summary>大文字・小文字（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TabViewModel_NewWindow` | nueva ventana | Nueva ventana | Used as a standalone MenuFlyoutItem in the "Mover la pestaña a otra ventana" submenu (MainWindow.xaml.cs:468), so it needs sentence case (en source is also lowercase). |

</details>

<details><summary>記号・括弧・スペース（9 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `WebViewerWeb_UnsupportedVideo` | Este formato de vídeo no se puede reproducir en el navegador. Descárguelo, o copie la URL y ábrala en un reproductor externo como VLC. | Este formato de vídeo no se puede reproducir en el navegador. Descárguelo o copie la URL y ábrala en un reproductor externo, como VLC. | No comma before the disjunctive "o" here; comma before the example "como VLC". |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | Ej.: 400MB, 1.5GB, 512KB | Ej.: 400MB; 1,5GB; 512KB | Decimal comma: the parser (DecimalSeparatorNormalizer) accepts "1,5"/"0,5" in any Windows region, so Spanish examples use the decimal comma; list items separated with ";" so the comma is unambiguous. |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | Escriba un tamaño como «400MB» o «1.5GB» (sin unidad se interpreta como bytes). | Escriba un tamaño como «400MB» o «1,5GB» (sin unidad se interpreta como bytes). | Decimal comma: the parser (DecimalSeparatorNormalizer) accepts "1,5"/"0,5" in any Windows region, so Spanish examples use the decimal comma; list items separated with ";" so the comma is unambiguous. Must match the placeholder. |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | Ej.: 1/250, 0.5, 2 | Ej.: 1/250; 0,5; 2 | Decimal comma: the parser (DecimalSeparatorNormalizer) accepts "1,5"/"0,5" in any Windows region, so Spanish examples use the decimal comma; list items separated with ";" so the comma is unambiguous. |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | Escriba una velocidad de obturación como «1/250», «0.5» o «2». | Escriba una velocidad de obturación como «1/250», «0,5» o «2». | Decimal comma: the parser (DecimalSeparatorNormalizer) accepts "1,5"/"0,5" in any Windows region, so Spanish examples use the decimal comma; list items separated with ";" so the comma is unambiguous. Must match the placeholder. |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | Ej.: 600, 10:00, 10m, 1h30m | Ej.: 600; 10:00; 10m; 1h30m | Same dialog as the file-size placeholder, which now separates examples with ";" (decimal comma); use the same list separator for consistency. |
| `Viewer_ContextCreateNewAlbum` | Crear álbum nuevo | Crear álbum nuevo... | Japanese master now has "..." (opens the new-album dialog); global ellipsis rule; matches AlbumRepository_ContextCreateAlbum "Crear álbum nuevo...". |
| `Viewer_ContextRenameFile` | Cambiar nombre | Cambiar nombre... | Japanese master now has "..." (opens the rename dialog); global ellipsis rule; matches AlbumRepository_ContextRenameAlbum "Cambiar nombre...". |
| `Viewer_ContextRecreateThumbnail` | Regenerar miniatura | Regenerar miniatura... | Japanese master now has "..." (opens the thumbnail picker, which needs more input); global ellipsis rule. |

</details>

<details><summary>文法（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `FilterItem_Location_Range` | Dentro del intervalo [{0}] a [{1}] | Dentro del intervalo de [{0}] a [{1}] | Missing preposition: "intervalo [A] a [B]" -> "intervalo de [A] a [B]". |
| ⚠ `EnvironmentConfigPage_CheckForUpdatesOnStartupDescription.Text` | Busca la versión más reciente al iniciar y cada 6 horas mientras se ejecuta y, si hay una nueva versión, lo avisa con una notificación y un botón en la barra de título. Para ello se conecta a GitHub (y a Microsoft Store en la versión de Store) y envía la versión de la aplicación. | Busca la versión más reciente al iniciar y cada 6 horas mientras se ejecuta y, si hay una nueva versión, le avisa con una notificación y un botón en la barra de título. Para ello se conecta a GitHub (y a Microsoft Store en la versión de Microsoft Store) y envía la versión de la aplicación. | With usted, Spain Spanish uses "le avisa" (lo avisa reads as Latin American/odd); "versión de Store" was a clipped product name. |

</details>

<details><summary>数・複数形（17 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MapViewer_SetLocationHereFormat` | Establecer aquí la ubicación de los {0} elementos seleccionados | Establecer aquí la ubicación de los elementos seleccionados ({0}) | "los {0} elementos" breaks when 1 item is selected ("los 1 elementos"); MapViewer.xaml.cs passes selectedCount which can be 1. Count moved into parentheses. |
| `NavMenu_SyncNotification_ToolTipFormat` | Hay {0} cambios de archivos sin procesar. Haga clic para revisarlos. | Cambios de archivos sin procesar: {0}. Haga clic para revisarlos. | "Hay {0} cambios" is ungrammatical for 1 ("Hay 1 cambios"); label-colon-count pattern works for any number (matches en). |
| `Viewer_RemainingCountFormat` | Quedan {0} | Restantes: {0} | "Quedan {0}" is wrong for 1 ("Quedan 1"); label-colon form works for any number. |
| `Viewer_LoadMoreSummaryWithRemainingFormat` | Mostrando {0} de {1} (quedan {2}) | Mostrando {0} de {1} (restantes: {2}) | "quedan {2}" is wrong for 1; align with Viewer_RemainingCountFormat. |
| `Viewer_LoadMoreToolTipAllFormat` | Cargar los {0} restantes | Cargar los restantes ({0}) | "Cargar los {0} restantes" gives "los 1 restantes" when one item remains. |
| `MoveFilesDialog_Description` | Elija la carpeta de destino de {0} archivos. Puede elegir una carpeta dentro de las carpetas registradas. | Elija la carpeta a la que desea mover los archivos ({0}). Puede elegir una carpeta dentro de las carpetas registradas. | "de {0} archivos" is called with fileCount which can be 1 ("1 archivos"); also more natural phrasing. |
| ⚠ `CloseWindowDialog_MessageFormat` | Hay {0} pestañas abiertas en esta ventana. ¿Desea moverlas a otra ventana? Si no las mueve, se cerrarán. | Pestañas abiertas en esta ventana: {0}. ¿Desea moverlas a otra ventana? Si no las mueve, se cerrarán. | Dialog is shown whenever the window has 1 or more tabs (MainWindow.xaml.cs), so "Hay 1 pestañas abiertas" would appear. |
| `TabViewModel_OtherTabsFormat` | {0} y {1} pestañas más | {0} y {1} más | Called with tabCount - 1, which is 1 for a two-tab window ("y 1 pestañas más"); "{0} y {1} más" is natural for any number. |
| `FileRecycler_MovedToRecycleBin` | Se movieron {0} archivos a la papelera de reciclaje | Archivos movidos a la papelera de reciclaje: {0} | Cross-half count rule: removedCount is a runtime count that can be 1 ("Se movieron 1 archivos"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `FileRecycler_MoveFailed_Message` | No se pudieron mover {0} archivos a la papelera de reciclaje. Compruebe que no estén abiertos en otra aplicación. | Archivos que no se pudieron mover a la papelera de reciclaje: {0}. Compruebe que no estén abiertos en otra aplicación. | Cross-half count rule: failedCount is a runtime count that can be 1 ("No se pudieron mover 1 archivos"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `FileRelocator_Moved` | Se movieron {0} archivos | Archivos movidos: {0} | Cross-half count rule: MovedCount is a runtime count that can be 1 ("Se movieron 1 archivos"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `FileRelocator_MoveSkipped_Message` | {0} archivos no se movieron porque ya existe un archivo con el mismo nombre en el destino o porque ya están allí. | Archivos no movidos: {0}. Ya existe un archivo con el mismo nombre en el destino o ya se encuentran allí. | Cross-half count rule: SkippedCount is a runtime count that can be 1 ("1 archivos no se movieron"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `FileRelocator_MoveFailed_Message` | No se pudieron mover {0} archivos. Compruebe que no estén abiertos en otra aplicación. | Archivos que no se pudieron mover: {0}. Compruebe que no estén abiertos en otra aplicación. | Cross-half count rule: FailedCount is a runtime count that can be 1 ("No se pudieron mover 1 archivos"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `FileReanalyzer_PartialResult` | Se volvieron a analizar {0} archivos, pero {1} siguen teniendo errores. | Archivos analizados de nuevo: {0}. Archivos que siguen con errores: {1}. | Cross-half count rule: failedCount ({1}) is a runtime count that can be 1 ("pero 1 siguen teniendo errores"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `LogConsole_CopiedSelectedFormat` | Se copiaron {0} registros seleccionados | Registros seleccionados copiados: {0} | Cross-half count rule: entries.Length is a runtime count that can be 1 ("Se copiaron 1 registros seleccionados"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `LogConsole_CopiedFilteredFormat` | Se copiaron {0} registros | Registros copiados: {0} | Cross-half count rule: entries.Length is a runtime count that can be 1 ("Se copiaron 1 registros"); label-colon form reads correctly for any number (as A did for "Hay {0}"/"Quedan {0}"). Also removes the preterite (cross-half tense rule). |
| `StatusBar_LogErrors_ToolTipFormat` | Se han registrado {0} errores. Haga clic para abrir la consola de registro | Errores registrados: {0}. Haga clic para abrir la consola de registro. | ErrorCount can be 1 ("Se han registrado 1 errores"); label-colon form, like A's NavMenu_SyncNotification_ToolTipFormat ("Cambios de archivos sin procesar: {0}. Haga clic para revisarlos."), including its closing period. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 12 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Cargando valores sugeridos… | Cargando valores sugeridos... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Cargando la lista de claves… | Cargando la lista de claves... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Quitar |
| `PropertyComparisonDialog_Error_CannotParseValue` | No se puede interpretar el valor como {0}. | No se puede interpretar el valor. Compruebe el formato. |
| `Group_Date_YearMonthFormat` | {1}/{0} | {1:D2}/{0} |
| `Viewer_SearchingTitle.Text` | Buscando… | Buscando... |
| `StatusBar_Searching` | Buscando… | Buscando... |
| `StatusBar_SearchingItemCountFormat` | {0} elementos (buscando…) | {0} elementos (buscando...) |
| `Duplicate_Detecting.Text` | Detectando… | Detectando... |
| `WebViewerWeb_Loading` | Cargando… | Cargando... |
| `WebViewerWindow_ImportCertificateButton.Content` | Importar… | Importar... |
| `WebViewer_Status_Starting` | Iniciando… | Iniciando... |

</details>

<details><summary>見つけたが変えなかったもの（20 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `(many) "{0} archivos" / "{0} elementos" / "{0} páginas"` | Bare fixed plurals (e.g. Archive_FilesCountFormat, Pdf_PagesCountFormat, BulkThumbnailRegeneration_ItemCountFormat, Details_TagToolTip_UsageCountFormat) read "1 archivos" when the count is 1. | Same behaviour as the en source; the app has no plural mechanism. Only strings where an article/verb agreement made it worse ("los {0}", "Hay {0}", "Quedan {0}", "y {1} pestañas más") were changed. A plural-aware formatter would be the real fix. |
| `Statistics_Unrated` | "Sin clasificar" could also be read as "not categorised". | Consistent with FilterCreator_Rate_Unrated / Group_Rate_Unrated ("Sin clasificar (0)") in the B half and acceptable for an unrated item given the glossary term Clasificación. |
| `Viewer_DropToRegister_Caption` | "Registrar en la biblioteca" is slightly stiff; "Agregar a la biblioteca" is more natural (en: Add to library). | Glossary fixes 登録 = Registrar for es; changing it would require a glossary change across the language. |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText / *_Error_CannotParseFileSize / MetadataComparisonDialog_ExposureTimeValue.PlaceholderText / *_Error_CannotParseExposureTime` | Examples use a decimal point ("1.5GB", "0.5"), not the Spanish decimal comma. | FileSizeText/DurationText and metadata parsers use CultureInfo.InvariantCulture, so "1,5GB" would be rejected; examples must keep the point unless the parser changes (see code_issues). |
| `FolderRepository_ShowFolderGroupContents.Content` | "Mostrar el contenido de los grupos de carpetas" is ~75% longer than en in a narrow repository-pane CheckBox. | No fixed width in XAML (text wraps); needs a real-device check before shortening. |
| `FilterCreator_FilePath_Suffix.Text / FilterCreator_Tag_Suffix.Text` | Suffix " →" is an odd stand-in for the Japanese particle を. | Keys are not referenced by any XAML/C# (dead), so there is no visible layout to fix against. |
| `ExecutionConfigPage_Name` | "Programas asociados" differs from the page name actually shown (Config_Execution_Name = "Programas externos"). | Key is unused in code (ja master also differs); left as is. |
| `NavMenu_DuplicateDetector.Text vs DuplicateDetector_WindowTitle` | Menu says "Buscar archivos duplicados", window title says "Detector de archivos duplicados". | The ja/en sources make the same distinction (検索/Finder vs 検出/Detector); left to the source owner. |
| `BulkThumbnailRegeneration_Cancel.Text` | "Interrumpir" vs the Windows-standard "Cancelar". | Acceptable and mirrors ja 中断; RunStatus_Canceled now reads "Regeneración interrumpida" to match it. |
| `Viewer_ShortcutDeleteKey` | KeyboardAcceleratorTextOverride shows "Delete"; Spanish (Spain) keyboards label the key "Supr" and Microsoft es-ES UI shows "Supr". | Project rule says key names are not translated; recommend allowing "Supr" for es (like "Mayús"), but left to the maintainer. |
| `Group_Date_YearMonthFormat` | "{1}/{0}" renders "3/2024"; Spanish convention would be "03/2024" or "marzo de 2024". | Zero-padding needs {1:D2}, which changes the placeholder set vs ja and fails CI; month names need a code change. |
| `(all) papelera de reciclaje` | Microsoft es-ES writes the Windows feature as "Papelera de reciclaje" (capital P), as this file already does for "Portapapeles" and "Explorador". | Many occurrences across both halves (A/B); lowercase is still understandable. Change only globally if adopted. |
| `(all) past tense in status messages` | Messages use pretérito indefinido ("Se enviaron", "Se movieron", "Se aplicó") where Spain Spanish usually prefers the present perfect for just-completed actions ("Se han enviado"). | Consistent throughout the file and acceptable in Microsoft-style Spanish; a global switch would be a taste-level change. |
| `(all) {0} + plural noun` | Strings like "Se copiaron {0} registros", "{0} archivos" read wrongly for 1 ("1 archivos"). | No plural-selection mechanism; fixed plural is the same compromise accepted for pt-BR/it in docs/localization.md. |
| `Slideshow_PauseButton / Slideshow_ResumeButton "(Space)"` | Space key stays in English while Shift/Delete are now localized (Mayús/Supr). | Spanish keyboards print no label on the space bar (unlike Mayús/Supr), the localization doc cites "(Space)" as kept half-width, and fr/it/pt-BR keep "(Space)"; "(Barra espaciadora)" would also be long for a tooltip. Owner may choose "Espacio". |
| `(all) papelera de reciclaje` | Microsoft es-ES capitalizes the feature name "Papelera de reciclaje". | Lowercase is used consistently in both halves (B reviewer listed it as a global option); a style choice, not an error. |
| `(all) "No se encontró/encontraron", "No se pudo/pudieron"` | Preterite kept in negative failure messages while positive just-completed messages now use the present perfect. | Per cross-half decision ("keep No se pudo..."); A also kept "No se encontró el álbum". Consistent across both halves. |
| `(many) "{0} archivos" / "{0} elementos" bare counts and *_Multiple keys` | Bare fixed plurals read "1 archivos". | Allowed by the reconcile rules where the code cannot avoid it; only strings where a verb/article made it worse were reworded. *_Multiple keys are only used for 2+ (e.g. Details_ReadError_MultipleFormat is guarded by count > 1). |
| `LogConsole_CountFormat` | "{0} / {1} entradas" while other log-console strings say "registros". | "entradas" is clear for a counter and "registros" is ambiguous (log vs. entries); acceptable. |
| `Config_Environment_Theme_Default vs Config_Environment_AccentColor_System` | Same ja ("Windows の設定に従う") rendered "del sistema" vs "de Windows". | The en source makes the same distinction (system setting / Windows setting). |

</details>

## フランス語 (`fr`)

修正 112 件（うちネイティブ確認推奨 46 件、⚠ 印）。

<details><summary>誤訳・文脈違い（6 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Statistics_CleanupHeader.Text` | Organisation | État de l’organisation | "Organisation" alone reads as "organization (company/structure)"; the card shows the organizing status (untagged, unrated, missing...). |
| ⚠ `TagManager_ParentTagHint.Text` | Une recherche sur l’étiquette parente trouve aussi les fichiers qui ont cette étiquette. Vous pouvez aussi faire glisser une étiquette sur une autre dans la liste. | Une recherche sur l’étiquette parente renvoie aussi les fichiers qui portent cette étiquette. Vous pouvez aussi changer l’étiquette parente en faisant glisser une étiquette sur une autre dans la liste. | Second sentence lost its purpose (dragging re-parents the tag); "trouve les fichiers qui ont cette étiquette" was also unidiomatic. |
| `FolderManager_DeleteConfirmation_Title` | Voulez-vous vraiment supprimer ce dossier⍽? Cette action est irréversible. | Voulez-vous vraiment retirer ce dossier de la bibliothèque⍽? Cette action est irréversible. | The action only unregisters the folder from MediaDeck (code comment: 登録の解除); "supprimer ce dossier" alone reads as deleting the folder from disk. Kept the verb "Supprimer" to match the dialog button and FolderManager_RemoveFolder. |
| `About_UpdateStatus_FailedRateLimited` | Trop de demandes de mise à jour ont été envoyées à GitHub. Réessayez plus tard. | GitHub a reçu trop de demandes de vérification des mises à jour. Réessayez plus tard. | "demandes de mise à jour" means "update requests", not "update checks". |
| `Group_CompactLabel.Text` | Groupe⍽: | Regroupement⍽: | Label precedes the selected grouping key ("… : Dossier"); "Groupe : Dossier" reads as the name of a group, not the grouping criterion. |
| `Details_DeleteTag.Text` | Supprimer | Retirer l’étiquette | ja タグを外す / en Remove tag: unassigns the tag from the selected items. Bare "Supprimer" in the tag context menu reads as deleting the tag itself (that is TagManager_DeleteTag "Supprimer l’étiquette"). The file now uses "Retirer" for removing without deleting (Retirer ce dossier, Retirer l’étiquette parente, Retirer le filtre). |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `ThumbnailPicker_VideoPreviewHint.Text` (UI) | Placez-vous sur une image de la vidéo, puis cliquez sur «⍽Régénérer⍽» (, . = 1 image, Shift+←/→ = 1 s) | Placez-vous sur une image de la vidéo, puis cliquez sur «⍽Régénérer⍽» (, . = 1 image, Maj+←/→ = 1 s) | French keyboards label Shift as "Maj"; the log console already uses "Maj ou Ctrl" (docs: keep modifier-key localization consistent within a language). |

</details>

<details><summary>言語内の不統一・参照先との食い違い（22 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `Statistics_Error.Message` | Réessayez plus tard avec «⍽Recompter⍽». | Réessayez plus tard en cliquant sur «⍽Recalculer⍽». | Must reference the renamed button; "avec « Recompter »" was also an awkward construction. |
| `EnvironmentConfigPage_SectionDescription.Text` | Sélectionnez le thème de l’application et l’arrière-plan système | Sélectionner le thème, la couleur d’accentuation et l’effet d’arrière-plan de l’application | The control below is labelled "Effet d’arrière-plan" (EnvironmentConfigPage_SystemBackdropLabel, RestartNotice); "arrière-plan système" named the same setting differently. / The section has three settings (Thème, Couleur d’accentuation, Effet d’arrière-plan; ja lists all three) but accent colour was omitted. Infinitive like the sibling section description on the same page (EnvironmentConfigPage_UpdateSectionDescription "Configurer…") and other label-style section descriptions without a period. |
| `BulkThumbnailRegeneration_RunStatus_Canceled` | Régénération annulée | Régénération interrompue | The button that triggers this state is "Interrompre" (BulkThumbnailRegeneration_Cancel); status should match (ja: 中断 / 中断しました). |
| ⚠ `Duplicate_IntroMessage.Text` | Choisissez une méthode de comparaison, puis cliquez sur «⍽Lancer la détection⍽». «⍽1 MB initial⍽» est plus rapide, mais peut parfois regrouper des fichiers différents. | Choisissez une méthode de comparaison, puis cliquez sur «⍽Lancer la détection⍽». «⍽Premier MB⍽» est plus rapide, mais peut parfois regrouper des fichiers différents. | Must quote the actual option label DuplicateDetector_HashType_Pre (changed to "Premier Mo (rapide)"). / Must quote the option label DuplicateDetector_HashType_Pre exactly. |
| `Duplicate_CompareMethod.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | Comparer par | Méthode de comparaison | Keep in sync with Duplicate_CompareMethodLabel. |
| `LogConsole_EmptyText.Text` | Aucun journal à afficher | Aucune entrée à afficher | A log line is an "entrée" (as in LogConsole_CountFormat "entrées"); "journal" means the whole log. |
| `LogConsole_DetailTextBox.PlaceholderText` | Sélectionnez un journal pour afficher ses détails ici, y compris le message d’exception et la trace de la pile (Maj ou Ctrl pour en sélectionner plusieurs) | Sélectionnez une entrée pour afficher ses détails ici, y compris le message d’exception et la trace de la pile (Maj ou Ctrl pour en sélectionner plusieurs) | "un journal" for a single log line; use "une entrée" consistently with LogConsole_CountFormat. |
| `LogConsole_DetailTextBox.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | Détails du journal sélectionné | Détails de l’entrée sélectionnée | Same: single log line = "entrée". |
| `WebViewerWeb_SearchPlaceholder` | Rechercher par mot-clé | Rechercher par mot clé | Glossary/other strings use "mot clé" without hyphen (SearchToken_Kind_Word, LogConsole_SearchTextBox). |
| `WebViewerWeb_LoginTitle` | Saisissez le code PIN | Entrez le code PIN | The app uses "Entrez" (Microsoft style) in 28 strings; only a few web viewer strings use "Saisissez". |
| `WebViewerWeb_LoginDescription` | Saisissez le code PIN à 6 chiffres affiché dans les paramètres de MediaDeck (Visionneuse web) sur le PC. | Entrez le code PIN à 6 chiffres affiché dans les paramètres de MediaDeck (Visionneuse web) sur le PC. | "Saisissez" → "Entrez" for consistency with the rest of the app. |
| `WebViewerWindow_HostNameInvalid` | Saisissez uniquement un nom de domaine ou une adresse IPv4 (sans http:// ni numéro de port). | Entrez uniquement un nom de domaine ou une adresse IPv4 (sans http:// ni numéro de port). | "Saisissez" → "Entrez" for consistency with the rest of the app. |
| `WebViewerWindow_ConnectSectionDescription.Text` | Scannez le code QR avec l’appareil photo de votre smartphone ou saisissez l’URL dans un navigateur | Scannez le code QR avec l’appareil photo de votre smartphone ou entrez l’URL dans un navigateur | "saisissez" → "entrez" for consistency with the rest of the app. |
| `WebViewerWindow_PinRequiredDescription.Text` | Si cette option est activée, seuls les appareils qui scannent le code QR, ou saisissent le code PIN après l’URL, peuvent consulter la bibliothèque | Si cette option est activée, seuls les appareils qui scannent le code QR, ou entrent le code PIN après l’URL, peuvent consulter la bibliothèque | "saisissent" → "entrent" for consistency with the rest of the app. |
| `WebViewerWindow_HostNameBox.PlaceholderText` | Exemple⍽: mediadeck.home | Ex.⍽: mediadeck.home | All other example placeholders use "Ex. :". |
| `Slideshow_PauseButton.ToolTipService.ToolTip` | Pause (Space) | Pause (Espace) | Unify key names on Microsoft French keyboard naming (Maj, Ctrl, Échap, Espace, Suppr), as already done for Shift→Maj in ThumbnailPicker_VideoPreviewHint/LogConsole_DetailTextBox; docs require modifier/key localization to be consistent within a language (half-width kept). |
| `Slideshow_ResumeButton.ToolTipService.ToolTip` | Reprendre (Space) | Reprendre (Espace) | Unify key names on Microsoft French keyboard naming (Maj, Ctrl, Échap, Espace, Suppr), as already done for Shift→Maj in ThumbnailPicker_VideoPreviewHint/LogConsole_DetailTextBox; docs require modifier/key localization to be consistent within a language (half-width kept). |
| `Slideshow_CloseButton.ToolTipService.ToolTip` | Quitter le diaporama (Esc) | Quitter le diaporama (Échap) | Unify key names on Microsoft French keyboard naming (Maj, Ctrl, Échap, Espace, Suppr), as already done for Shift→Maj in ThumbnailPicker_VideoPreviewHint/LogConsole_DetailTextBox; docs require modifier/key localization to be consistent within a language (half-width kept). |
| `Viewer_ShortcutDeleteKey` | Delete | Suppr | KeyboardAcceleratorTextOverride of the context menu item; French keyboards and French Windows/Office menus show the Delete key as "Suppr" (de already uses "Entf"). Unify key names on Microsoft French keyboard naming (Maj, Ctrl, Échap, Espace, Suppr), as already done for Shift→Maj in ThumbnailPicker_VideoPreviewHint/LogConsole_DetailTextBox; docs require modifier/key localization to be consistent within a language (half-width kept). |
| `ExecConfig_InternalDescription.Text` | Ouvrir ce dossier dans la bibliothèque de MediaDeck. | Ouvre ce dossier dans la bibliothèque de MediaDeck. | Must be identical to the [UI] copy, already changed to the indicative "Ouvre" (describes what the option does; ja 開きます). |
| `ThumbnailConfigPage_CreateLargeThumbnailDesc.Text` | Générer de grandes miniatures haute résolution pour les vues agrandies et les aperçus détaillés des vidéos, PDF, archives, etc. Les images utilisent toujours le fichier d’origine. | Génère de grandes miniatures haute résolution pour les vues agrandies et les aperçus détaillés des vidéos, PDF, archives, etc. Les images utilisent toujours le fichier d’origine. | Toggle descriptions elsewhere describe what the option does in the indicative (Recherche…, Chiffre…, Crée…, Importe…, Ouvre…); this one alone used the infinitive. |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | Ex.⍽: 600, 10:00, 10m, 1h30m | Ex.⍽: 600⍽; 10:00⍽; 10m⍽; 1h30m | Example lists in the same dialog (file size, exposure time) are now separated with " ; " because of the decimal comma; use the same separator here. |

</details>

<details><summary>不自然・直訳調の表現（31 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `MapViewer_ShowItemsInView.AutomationProperties.Name` | Lister cette zone | Afficher les éléments de cette zone | "Lister cette zone" is a literal calque of "List this area" (one does not list an area); say what is shown. Button sits in an auto-width overlay, no width limit. |
| ⚠ `MapViewer_ShowItemsInViewText.Text` | Lister cette zone | Afficher les éléments de cette zone | "Lister cette zone" is a literal calque of "List this area" (one does not list an area); say what is shown. Button sits in an auto-width overlay, no width limit. |
| ⚠ `MapViewer_ShowItemsInViewMenu` | Lister cette zone | Afficher les éléments de cette zone | "Lister cette zone" is a literal calque of "List this area" (one does not list an area); say what is shown. Button sits in an auto-width overlay, no width limit. |
| ⚠ `MapViewer_ShowItemsInView.ToolTipService.ToolTip` | Lister les éléments de la zone actuelle de la carte | Afficher la liste des éléments de la zone actuelle de la carte | "Lister" is technical/terse; natural UI phrasing, consistent with the button label. |
| `TagRepository_TagButton.ToolTipService.ToolTip` | Cliquez pour basculer vers cette étiquette, Ctrl+clic pour l’ajouter avec AND. Déposez des éléments ici pour leur ajouter l’étiquette | Cliquez pour basculer vers cette étiquette, Ctrl+clic pour l’ajouter comme condition AND. Déposez des éléments ici pour leur attribuer cette étiquette. | "l’ajouter avec AND" is a calque; "attribuer une étiquette" is the natural collocation (used elsewhere: "Aucune étiquette attribuée"). / Multi-sentence/full-sentence text (ja ends with 。) must end with a period, like the other tooltips and messages. |
| ⚠ `Statistics_Refresh.ToolTipService.ToolTip` | Recompter | Recalculer | "Recompter" is unidiomatic for recomputing statistics; "Recalculer" is what a French UI says. |
| ⚠ `Statistics_Refresh.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` | Recompter | Recalculer | Same as tooltip. |
| ⚠ `Statistics_Error.Title` | Impossible d’effectuer le comptage | Impossible de calculer les statistiques | "effectuer le comptage" is stilted; state what failed. |
| `About_License.Text` | Publié sous la licence GNU General Public License v3.0 (GPL-3.0-only). | Publié sous licence GNU General Public License v3.0 (GPL-3.0-only). | "sous la licence GNU General Public License" repeats licence/License; the idiom is "publié sous licence X". |
| ⚠ `Viewer_LoadMoreToolTipPartialFormat` | Charger {0} de plus sur {1} restants | Charger {0} de plus (reste⍽: {1}) | "Charger {0} de plus sur {1} restants" is a garbled calque; aligned with the other remaining-count strings. |
| `FolderManager_EmptyFoldersMessage.Text` | Cliquez sur le bouton «⍽Ajouter⍽» pour ajouter un paramètre d’analyse de dossier. | Cliquez sur «⍽Ajouter⍽» pour ajouter un dossier à analyser. | "un paramètre d’analyse de dossier" is a literal calque; what the user adds is a folder to scan. Button label "Ajouter" matches Common_Add. |
| ⚠ `BulkThumbnailRegeneration_IncludeReadErrors.Content` | Réessayer les fichiers illisibles | Inclure les fichiers en erreur de lecture | "Réessayer les fichiers" is not idiomatic (one retries an action, not a file); checkbox means "also process files that previously failed to read". |
| `FolderManager_AlreadyAdded_Message` | Le dossier suivant est déjà ajouté.⏎{0} | Le dossier suivant a déjà été ajouté.⏎{0} | "est déjà ajouté" is unidiomatic; use passé composé "a déjà été ajouté". |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | La surveillance des modifications de fichiers n’a pas pu suivre. Rechargez manuellement les dossiers pour refléter les dernières modifications. | La surveillance des modifications de fichiers n’a pas pu suivre le rythme. Rechargez manuellement les dossiers pour prendre en compte les dernières modifications. | "n’a pas pu suivre" without complement is a calque; "refléter les modifications" is an odd collocation. |
| `FileChangeMonitor_ApplyError_Title` | Erreur d’application de la synchronisation | Erreur de synchronisation | "Erreur d’application de la synchronisation" is a literal, awkward rendering; a native title is simply "Erreur de synchronisation". |
| `Feedback_HeaderDescription.Text` | Signalez-nous les bogues, vos demandes de fonctionnalités ou vos remarques. Vos commentaires nous aident à améliorer MediaDeck. | Envoyez-nous vos rapports de bogues, demandes de fonctionnalités ou remarques. Vos commentaires nous aident à améliorer MediaDeck. | "Signalez-nous … vos demandes de fonctionnalités" is a wrong collocation (one does not "signaler" a request). |
| ⚠ `EnvironmentConfigPage_CheckForUpdatesOnStartupDescription.Text` | Recherche la dernière version au démarrage, puis toutes les 6 heures pendant l’exécution, et vous avertit par une notification et un bouton dans la barre de titre lorsqu’une nouvelle version est disponible. La vérification se connecte à GitHub (et au Microsoft Store pour la version Store) et envoie la version de l’application. | Recherche la dernière version au démarrage, puis toutes les 6 heures pendant l’exécution, et vous avertit par une notification et un bouton dans la barre de titre lorsqu’une nouvelle version est disponible. Lors de la vérification, l’application se connecte à GitHub (et au Microsoft Store pour la version Store) et envoie sa version. | "La vérification se connecte" personifies the check; rephrased so the app is the subject. |
| `FilterManager_EmptyConditionsDescription.Text` | Combinez des règles portant sur les étiquettes, le classement, la résolution, etc., pour affiner vos médias. | Combinez des règles portant sur les étiquettes, le classement, la résolution, etc. pour filtrer vos médias. | "affiner vos médias" is a wrong collocation (one refines a search/selection, not media). |
| `FilterCreator_Location_Description` | Filtrer les fichiers selon qu’ils contiennent ou non des coordonnées de localisation. | Filtrer les fichiers selon qu’ils contiennent ou non des coordonnées géographiques. | "coordonnées de localisation" is redundant/unidiomatic; standard term is "coordonnées géographiques". |
| ⚠ `DuplicateDetector_HashType_Pre` | 1 MB initial (rapide) | Premier MB (rapide) | "1 MB initial" is word-for-word and uses the English unit; French: "Premier Mo". Duplicate_IntroMessage updated to match. / Both halves decided to keep KB/MB/GB because sizes are formatted in code with hard-coded units (FileSizeConverter); the same Duplicate detector screen shows group sizes as "… fichiers de 2,00 MB", so "Mo" in the option label mixes two unit systems on one screen. |
| `Viewer_EmptyResultDescription.Text` | Aucun élément ne correspond aux conditions de recherche ou aux filtres actuels. En retirer certains peut afficher davantage d’éléments. | Aucun élément ne correspond aux conditions de recherche ou aux filtres actuels. Essayez d’en retirer certains pour afficher plus d’éléments. | "En retirer certains peut afficher davantage d’éléments" is an awkward infinitive subject; use an imperative suggestion. |
| `Duplicate_CompareMethodLabel.Text` | Comparer par | Méthode de comparaison | Label above a ComboBox of methods ("Fichier entier (précis)"); "Comparer par" does not fit those values and the intro text says "méthode de comparaison". |
| ⚠ `Duplicate_FileCountEachSuffix.Text` |  fichiers · chacun  |  fichiers de  | Rendered as "<count> fichiers · chacun <size>"; "chacun 2 MB" is ungrammatical. "3 fichiers de 2 MB" is the natural French way to say each file has that size. |
| ⚠ `LogConsole_AutoScrollToggle.ToolTipService.ToolTip` | Faire défiler automatiquement jusqu’au journal le plus récent. Le défilement vers le haut le suspend, et revenir en bas le reprend. | Faire défiler automatiquement jusqu’à l’entrée la plus récente. Le défilement automatique s’interrompt si vous remontez et reprend lorsque vous revenez en bas. | "Le défilement vers le haut le suspend, et revenir en bas le reprend" is clumsy (mixed subjects); "journal" used for a single log entry. |
| `LogConsole_CopyFilteredButton.Text` | Copier tout l’affichage | Copier les entrées affichées | "Copier tout l’affichage" sounds like copying the screen; the button copies all displayed log entries. |
| `WebViewer_Error_CertificatePasswordRequired` | La clé privée est chiffrée. Saisissez le mot de passe, puis importez de nouveau. | La clé privée est chiffrée. Entrez le mot de passe, puis réimportez le certificat. | "importez de nouveau" lacks an object; also "Saisissez" → "Entrez" for consistency. |
| ⚠ `WebViewerWindow_HostNameDescription.Text` | Si vous avez nommé ce PC avec votre propre serveur DNS ou le fichier hosts, saisissez ce nom pour l’utiliser dans l’URL et le code QR | Si vous avez attribué un nom à ce PC dans votre propre serveur DNS ou dans le fichier hosts, entrez-le pour l’utiliser dans l’URL et le code QR | "nommé ce PC avec votre propre serveur DNS" is a calque; "attribué un nom … dans" is idiomatic. "saisissez" → "entrez" for consistency. |
| `WebViewerWindow_SettingsSectionDescription.Text` | Modifier le numéro de port, HTTPS ou le certificat pendant que le serveur fonctionne redémarre le serveur | Si vous modifiez le numéro de port, le paramètre HTTPS ou le certificat pendant que le serveur est en cours d’exécution, celui-ci redémarre | Long infinitive subject ("Modifier … redémarre le serveur") is hard to parse; use a conditional clause. |
| ⚠ `WebViewerWindow_QrCodeDescription.Text` | Si un code PIN est exigé, le scanner ouvre la visionneuse déjà connectée. Ne le montrez à personne. | Si un code PIN est exigé, scanner ce code QR permet d’accéder directement à la visionneuse, sans entrer le code PIN. Ne le montrez à personne. | "le scanner ouvre la visionneuse déjà connectée" is ambiguous ("le scanner" reads as the noun "scanner") and "visionneuse connectée" is odd. |
| ⚠ `ArchiveBulkThumbnailConfig_Description.Text` (UI) | Spécifie quelle entrée image de l’archive utiliser comme miniature représentative. | Spécifie la position de l’image de l’archive à utiliser comme miniature représentative. | "quelle entrée image de l’archive utiliser" is ungrammatical/telegraphic ("entrée image"). |
| ⚠ `FolderGroupBulkThumbnailConfig_Description.Text` (UI) | Spécifie quel élément du dossier utiliser comme miniature représentative. | Spécifie la position de l’élément du dossier à utiliser comme miniature représentative. | "Spécifie quel élément du dossier utiliser" is an awkward indirect question; aligned with the archive description. |

</details>

<details><summary>大文字・小文字（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TabViewModel_NewWindow` | nouvelle fenêtre | Nouvelle fenêtre | Standalone menu item in the "Move tab to another window" submenu (MainWindow.xaml.cs:468), so it must start with a capital. |

</details>

<details><summary>記号・括弧・スペース（8 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | Ex.⍽: 400MB, 1.5GB, 512KB | Ex.⍽: 400MB⍽; 1,5GB⍽; 512KB | French decimal separator is the comma, and FileSizeText.TryParse accepts "1,5GB" under fr-FR; semicolons avoid ambiguity with the decimal comma in the list. |
| ⚠ `PropertyComparisonDialog_Error_CannotParseFileSize` | Entrez une taille comme «⍽400MB⍽» ou «⍽1.5GB⍽» (sans unité, la valeur est en octets). | Entrez une taille comme «⍽400MB⍽» ou «⍽1,5GB⍽» (sans unité, la valeur est en octets). | Use the French decimal comma (accepted by the parser), consistent with the placeholder. |
| ⚠ `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | Ex.⍽: 1/250, 0.5, 2 | Ex.⍽: 1/250⍽; 0,5⍽; 2 | French decimal comma ("0,5" is accepted by MetadataValueParser/DecimalSeparatorNormalizer); semicolons avoid ambiguity. |
| ⚠ `MetadataComparisonDialog_Error_CannotParseExposureTime` | Entrez une vitesse d’obturation comme «⍽1/250⍽», «⍽0.5⍽» ou «⍽2⍽». | Entrez une vitesse d’obturation comme «⍽1/250⍽», «⍽0,5⍽» ou «⍽2⍽». | French decimal comma, consistent with the placeholder. |
| `WebViewerWeb_RemoveFilter` | Retirer le filtre « {0} » | Retirer le filtre «⍽{0}⍽» | Guillemets must have U+00A0 inside, as everywhere else in the file. |
| `LogConsole_CopyFailed` | Impossible de copier dans le Presse-papiers. Patientez un instant et réessayez | Impossible de copier dans le Presse-papiers. Patientez un instant et réessayez. | Multi-sentence/full-sentence text (ja ends with 。) must end with a period, like the other tooltips and messages. Same message as Clipboard_CopyFailed_Message, which ends with a period. |
| `WebViewerWindow_HttpsDescription.Text` | Chiffre la connexion. Un certificat est nécessaire | Chiffre la connexion. Un certificat est nécessaire. | Multi-sentence/full-sentence text (ja ends with 。) must end with a period, like the other tooltips and messages. |
| `EnvironmentConfigPage_RestartNotice.Message` | Les modifications du thème, de la couleur d’accentuation et de l’effet d’arrière-plan s’appliquent immédiatement | Les modifications du thème, de la couleur d’accentuation et de l’effet d’arrière-plan s’appliquent immédiatement. | InfoBar message is a full sentence (ja ends with 。); other InfoBar messages end with a period. |

</details>

<details><summary>敬体・呼びかけの不統一（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MetadataComparisonDialog_Key.PlaceholderText` | Laisser vide pour rechercher dans toutes les clés | Laissez vide pour rechercher dans toutes les clés | All other instructional placeholders use the vous imperative ("Entrez…"); infinitive here was inconsistent. |

</details>

<details><summary>文法（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `SearchToken_ExcludedFormat` | Exclu⍽: {0} | Exclusion⍽: {0} | "Exclu" is a masculine singular participle that does not agree with the various token kinds prefixed (Étiquette, Propriété...); the noun avoids agreement. |
| ⚠ `ExecConfig_InternalDescription.Text` (UI) | Ouvrir ce dossier dans la bibliothèque de MediaDeck. | Ouvre ce dossier dans la bibliothèque de MediaDeck. | This is a description of what the "internal" execution type does (ja: 開きます), not a command; the infinitive reads like a button. |

</details>

<details><summary>数・複数形（28 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Viewer_LoadMoreSummaryFormat` | {0} sur {1} affichés | Affichage⍽: {0} sur {1} | "{0} sur {1} affichés" is wrong when {0}=1; noun + colon works for any number. |
| `Viewer_LoadMoreSummaryWithRemainingFormat` | {0} sur {1} affichés ({2} restants) | Affichage⍽: {0} sur {1} (reste⍽: {2}) | "({2} restants)" is wrong when 1 item remains (common at the end of a list). |
| `Viewer_RemainingCountFormat` | {0} restants | Reste⍽: {0} | Shown for any remaining > 0, including 1 ("1 restants"). |
| `Viewer_LoadMoreToolTipAllFormat` | Charger les {0} restants | Charger le reste ({0}) | Used when the next batch = all remaining, which can be 1 ("les 1 restants"). |
| `Pdf_PagesCountFormat` | {0} pages | {0} page(s) | Single-page PDFs (scans, receipts) are very common: "1 pages" is wrong in French. |
| `Archive_FilesCountFormat` | {0} fichiers | {0} fichier(s) | Same plural problem for archives containing one file; matches existing "élément(s)" convention in the file. |
| `MoveFilesDialog_Description` | Choisissez l’emplacement où déplacer {0} fichiers. Vous pouvez choisir un dossier parmi vos dossiers ajoutés. | Choisissez le dossier de destination pour {0} fichier(s). Vous pouvez choisir un dossier parmi vos dossiers ajoutés. | Dialog is often used for a single selected file ("déplacer 1 fichiers"); "l’emplacement où déplacer" was also wordy. |
| `CloseWindowDialog_MessageFormat` | {0} onglets sont ouverts dans cette fenêtre. Voulez-vous les déplacer vers une autre fenêtre⍽? Sinon, ces onglets seront fermés. | Cette fenêtre contient {0} onglet(s) ouvert(s). Voulez-vous les déplacer vers une autre fenêtre⍽? Sinon, ils seront fermés. | Dialog is shown for any tab count >= 1 (MainWindow.xaml.cs:120-131), so "1 onglets sont ouverts" occurs; also avoids starting a sentence with a digit. |
| `TabViewModel_OtherTabsFormat` | {0} et {1} autres onglets | {0} et {1} autre(s) onglet(s) | Code passes tabCount - 1, which is 1 for a 2-tab window ("et 1 autres onglets"). |
| ⚠ `Common_AndMoreCount` | +{0} autres | +{0} | "+{0} autres" yields "+1 autres" (code uses Count-1/Count-2, so 1 is common). "+{0}" after a list is a common, plural-safe French UI convention. |
| ⚠ `LogConsole_CopiedSelectedFormat` | {0} journaux sélectionnés copiés | Entrées sélectionnées copiées⍽: {0} | "{0} journaux sélectionnés copiés" gives "1 journaux…" and uses "journal" for an entry; colon form is plural-safe. |
| ⚠ `LogConsole_CopiedFilteredFormat` | {0} journaux copiés | Entrées copiées⍽: {0} | Same as LogConsole_CopiedSelectedFormat ("1 journaux copiés"). |
| ⚠ `StatusBar_LogErrors_ToolTipFormat` | {0} erreurs ont été journalisées. Cliquez pour ouvrir la console de journalisation | Erreurs journalisées⍽: {0}. Cliquez pour ouvrir la console de journalisation. | Count can be 1 ("1 erreurs ont été journalisées"); colon form is plural-safe. / Multi-sentence/full-sentence text (ja ends with 。) must end with a period, like the other tooltips and messages. Matches NavMenu_SyncNotification_ToolTipFormat ("… Cliquez pour les examiner."). |
| ⚠ `FileRecycler_MovedToRecycleBin` | {0} fichiers déplacés vers la Corbeille | Fichiers déplacés vers la Corbeille⍽: {0} | Count can be 1 (any removedCount > 0): "1 fichiers déplacés". Colon form is plural-safe. |
| ⚠ `FileRecycler_MoveFailed_Message` | {0} fichiers n’ont pas pu être déplacés vers la Corbeille. Vérifiez qu’ils ne sont pas ouverts dans une autre application. | Fichiers non déplacés vers la Corbeille⍽: {0}. Vérifiez qu’ils ne sont pas ouverts dans une autre application. | Count can be 1: "1 fichiers n’ont pas pu être déplacés". Colon form is plural-safe. |
| ⚠ `FileRelocator_Moved` | {0} fichiers déplacés | Fichiers déplacés⍽: {0} | Count can be 1: "1 fichiers déplacés". |
| ⚠ `FileRelocator_MoveSkipped_Message` | {0} fichiers n’ont pas été déplacés, car un fichier portant le même nom existe dans la destination ou ils s’y trouvent déjà. | Fichiers non déplacés⍽: {0}. Un fichier du même nom existe dans la destination, ou ces fichiers s’y trouvent déjà. | Count can be 1: "1 fichiers n’ont pas été déplacés". Colon form is plural-safe. |
| ⚠ `FileRelocator_MoveFailed_Message` | {0} fichiers n’ont pas pu être déplacés. Vérifiez qu’ils ne sont pas ouverts dans une autre application. | Fichiers non déplacés⍽: {0}. Vérifiez qu’ils ne sont pas ouverts dans une autre application. | Count can be 1: "1 fichiers n’ont pas pu être déplacés". |
| ⚠ `FileReanalyzer_PartialResult` | {0} fichiers ont été réanalysés, mais {1} fichiers restent illisibles. | Fichiers réanalysés⍽: {0}. Fichiers toujours illisibles⍽: {1}. | Either count can be 1 ("1 fichiers restent illisibles"); colon form is plural-safe. |
| ⚠ `StatusBar_ItemCountFormat` | {0} éléments | {0} élément(s) | "1 éléments" is shown whenever one item matches; "(s)" form is already used elsewhere in the French file (MapViewer_*). |
| ⚠ `StatusBar_SearchingItemCountFormat` | {0} éléments (recherche…) | {0} élément(s) (recherche...) | Same as StatusBar_ItemCountFormat. |
| ⚠ `WebViewerWeb_ResultCountFormat` | {0} éléments | {0} élément(s) | Same as StatusBar_ItemCountFormat ("1 éléments"). |
| ⚠ `DuplicateDetector_SummaryFormat` | {0} groupes · {1} fichiers · {2} récupérables | {0} groupe(s) · {1} fichiers · {2} récupérables | A single duplicate group is common ("1 groupes"); file count is always ≥ 2. |
| ⚠ `BulkThumbnailRegeneration_ItemCountFormat` | {0} éléments | {0} élément(s) | Same "{0} items" pattern as StatusBar_ItemCountFormat/WebViewerWeb_ResultCountFormat, which were changed to "élément(s)"; use the same plural strategy for every standalone item count. Per-media-type counts of 0 or 1 are common (initial value is 0). |
| ⚠ `Statistics_Summary` | {0} éléments, {1} | {0} élément(s), {1} | Same "{0} items" pattern as StatusBar_ItemCountFormat/WebViewerWeb_ResultCountFormat, which were changed to "élément(s)"; use the same plural strategy for every standalone item count. |
| ⚠ `ThumbnailPicker_ItemCountSuffix.Text` (UI) | éléments | élément(s) | Same "{0} items" pattern as StatusBar_ItemCountFormat/WebViewerWeb_ResultCountFormat, which were changed to "élément(s)"; use the same plural strategy for every standalone item count. Archives or folder groups with a single entry give "1 éléments". Sits in an auto-width horizontal StackPanel. |
| ⚠ `FileChangeSync_ShowingPrefix.Text` | Affichés⍽: | Affichage⍽: | "Affichés : 1 élément(s)" — the plural participle breaks for 1; noun form like Viewer_LoadMoreSummaryFormat ("Affichage : {0} sur {1}"). |
| ⚠ `FileChangeSync_ShowingSuffix.Text` | éléments | élément(s) | Same "{0} items" pattern as StatusBar_ItemCountFormat/WebViewerWeb_ResultCountFormat, which were changed to "élément(s)"; use the same plural strategy for every standalone item count. A single pending change is common. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 12 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Chargement des suggestions de valeurs… | Chargement des suggestions de valeurs... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Chargement des clés… | Chargement des clés... |
| `FolderManager_RemoveFolder.Text` | Supprimer ce dossier | Retirer ce dossier |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Retirer |
| `PropertyComparisonDialog_Error_CannotParseValue` | Impossible d’interpréter la valeur comme {0}. | Impossible d’interpréter la valeur. Vérifiez le format. |
| `Group_Date_YearMonthFormat` | {1}/{0} | {1:D2}/{0} |
| `Viewer_SearchingTitle.Text` | Recherche… | Recherche... |
| `StatusBar_Searching` | Recherche… | Recherche... |
| `Duplicate_Detecting.Text` | Détection… | Détection... |
| `WebViewerWeb_Loading` | Chargement… | Chargement... |
| `WebViewerWindow_ImportCertificateButton.Content` | Importer… | Importer... |
| `WebViewer_Status_Starting` | Démarrage… | Démarrage... |

</details>

<details><summary>見つけたが変えなかったもの（22 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `FolderManager_RemoveFolder.Text` | Red button "Supprimer ce dossier" only unregisters the folder from MediaDeck, but in French it reads as deleting the folder from disk. Recommended: "Retirer ce dossier". | Must be changed together with FolderManager_DeleteConfirmation_Title (second-half file, currently "Voulez-vous vraiment supprimer ce dossier ? …") and the dialog primary button, which reuses the shared DialogButton_Delete ("Supprimer"); changing only this key would make the button and its confirmation disagree. Needs a dedicated "Retirer" button key in code. |
| `Repository_Header.Text` | "Référentiel" is a developer term (Microsoft uses it for code repositories); end users of a media app may not understand it. Possible alternatives: "Sources", "Parcourir". | Concept is app-specific and ja/en also keep a technical "Repository"; changing it is a product wording decision, not a pure translation fix. |
| `Slideshow_PauseButton.ToolTipService.ToolTip / Slideshow_ResumeButton / Slideshow_CloseButton` | Key names "Space" and "Esc" are printed on French AZERTY keyboards as "Espace" and "Échap". | docs/localization.md explicitly keeps shortcut annotations such as (Space) unlocalized for visibility. Note: the second half mixes modifier spelling ("Maj" in LogConsole_DetailTextBox vs "Shift" in ThumbnailPicker_VideoPreviewHint), which should be unified there. |
| `Config_Environment_SystemBackdrop_Acrylic` | Microsoft French documentation calls the material "Acrylique" (Mica stays Mica). | Kept as a material name like ja/en; both acceptable. |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText / PropertyComparisonDialog_Error_CannotParseFileSize` | French users write Ko/Mo/Go, but the examples must keep KB/MB/GB. | FileSizeText.TryParse only accepts KB/MB/GB/KiB/K/M/G/B units; localized units would make the examples unparsable (see code_issues). |
| `FilterCreator_FilePath_Prefix / _Suffix, FilterCreator_FolderGroup_Prefix / _Suffix / _Include / _Exclude, FilterCreator_Rate_Prefix, FilterCreator_Tag_Prefix / _Suffix, FilterCreator_AddFilter, FilterCreator_Resolution_Width / _Height` | Fragment strings (e.g. suffix "–") would read oddly if ever displayed. | No usage found anywhere in the repo (dead keys); candidates for removal rather than retranslation. |
| `(general) "..." vs "…"` | The file mixes three dots and the ellipsis character. | Mirrors the Japanese/English source exactly key by key; normalizing should be done in the source for all languages. |
| `ThumbnailConfigPage_CreateLargeThumbnailDesc.Text / ExecConfig_InternalDescription.Text` | Descriptions start with an infinitive ("Générer…", "Ouvrir…") whereas they describe what an option does; indicative ("Génère…", "Ouvre…") would read slightly better. | Infinitive descriptions are acceptable in French UI; taste-level. |
| `Group_FileSize_* (Empty, Under100KB … 50GBPlus; 16 keys)` | French UI uses octet units (o, Ko, Mo, Go), not B/KB/MB/GB; also ranges use an English-style spaced hyphen. | Sizes shown elsewhere (details pane, duplicate detector) are formatted in code with hardcoded "KB/MB/GB" (FileSizeText.cs, FileSizeConverter.cs) and the size input parser expects "MB"; changing only these labels would make units inconsistent inside the app. Needs a code-level unit localization first. |
| `Group_Date_YearMonthFormat` | "{1}/{0}" renders e.g. "3/2026"; French convention is "03/2026" or "mars 2026". | "{1:D2}" would change the placeholder token and fail RepositoryConsistencyTests (regex compares full tokens incl. format spec); a month name needs a code change (pass a DateTime). |
| `ThumbnailPicker_ItemCountSuffix.Text` | Suffix "éléments" after a separate count control gives "1 éléments". | Count lives in another control; needs plural support in code. Changing to "élément(s)" is possible but left to keep the suffix short. |
| `StatusBar_PartialItemCountFormat / LogConsole_CountFormat` | "{0} / {1} éléments\|entrées" is wrong only when the total is 0 or 1. | Edge case; acceptable for a release. |
| `PropertyComparisonDialog_Error_CannotParseValue` | {0} receives a .NET type name (Int32, Double…), so the French message shows an English identifier. | Needs code change (pass a localized type label). |
| `Group_Duration_* / FilterCreator_Duration_Preset*` | Ranges written "1 - 10 min" (spaced hyphen) rather than "1 à 10 min" or an en dash. | Typographic preference; readable and consistent across the set, so left. |
| `Group_Header.Text` | Windows Explorer uses "Regrouper par"; the file uses "Grouper par" (also TagRepository_GroupToggle in the other half). | Both are acceptable French; changing only this half would create inconsistency. |
| `Slideshow_PauseButton/ResumeButton/CloseButton (other half)` | Key names "(Space)" and "(Esc)" are English; French keyboards say "Espace" / "Échap" and this half uses "Maj". | Not in my half; docs say shortcut annotations stay half-width. Reviewer of the first half should decide; flagged for consistency with "Maj". |
| `FolderManager_ItemCountSuffix.Text / StatusBar_PartialItemCountFormat / LogConsole_CountFormat` | "N / M éléments\|entrées" is wrong only when the total is 0 or 1. | Kept as B decided for partial counts (edge case); standalone counts were unified on "élément(s)". |
| `Group_Header.Text / TagRepository_GroupToggle` | Explorer says "Regrouper par"; the file says "Grouper par". | Already consistent across both halves; both are acceptable French. |
| `Feedback_IncludeLogsCheckBox.Content` | "journaux récents" for recent log lines, while single log lines are now "entrées". | "journaux" here reads as the logs in general (like "dossier des journaux"), acceptable; not a single-entry usage. |
| `Group_FileSize_* / DuplicateDetector size display` | French would use Ko/Mo/Go. | Both halves keep KB/MB/GB until FileSizeText/FileSizeConverter localize units; DuplicateDetector_HashType_Pre aligned to MB for that reason. |
| `ExecConfig_ExecutionTypeLabel.Text vs [Main] ExecConfig_ExecutionType.Header` | Same ja (実行方法) rendered "Type d’exécution" vs "Méthode d’exécution". | Different keys used in different views; en also differs ("Execution type" vs "Open with"); left for a source-level decision. |
| `Pdf/Video vs Archive/FolderGroup BulkThumbnailConfig_Description` | Sibling panels mix imperative (Spécifiez/Choisissez) and indicative (Spécifie). | Mirrors the Japanese source (してください vs します). |

</details>

## ポルトガル語（ブラジル） (`pt-BR`)

修正 101 件（うちネイティブ確認推奨 18 件、⚠ 印）。

<details><summary>誤訳・文脈違い（11 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `ScanConfigPage_TargetExtensionsHeader.Text` | Extensões de destino | Extensões incluídas | 対象拡張子 = extensions included in the scan; 'de destino' means 'destination' in pt-BR. |
| ⚠ `ScanConfigPage_Description` | Configurar as extensões de destino e o modo de verificação | Configurar as extensões incluídas e o modo de verificação | 'extensões de destino' reads as 'destination extensions'; aligned with header. |
| ⚠ `Config_Scan_Description` | Configurar as extensões de destino e o modo de verificação | Configurar as extensões incluídas e o modo de verificação | Same as ScanConfigPage_Description; 'de destino' = destination. |
| ⚠ `BulkThumbnailRegeneration_TargetFiles.Text` | Arquivos de destino | Arquivos a processar | 対象ファイル = files to be processed (shown with a count), not 'destination files'. |
| `VideoPlayer_SetPointAWithTime` | Definir o ponto A (agora {0}) | Definir o ponto A (atual: {0}) | {0} is the already-set A point (code passes _repeatStartTicks), not the current playback time; "agora" suggests the latter. |
| `VideoPlayer_SetPointBWithTime` | Definir o ponto B (agora {0}) | Definir o ponto B (atual: {0}) | {0} is the already-set B point (code passes _repeatEndTicks), not the current playback time; "agora" suggests the latter. |
| `WebViewerWindow_QrCodeDescription.Text` | Quando um PIN é exigido, ler o código abre o visualizador já conectado. Não mostre a outras pessoas. | Quando um PIN é exigido, ler o código abre o visualizador com a sessão já iniciada. Não o mostre a outras pessoas. | "já conectado" means connected, not signed in; also the object pronoun is missing in "Não mostre a outras pessoas". |
| `WebViewerWeb_LoginDescription` | Digite o PIN de 6 dígitos exibido nas configurações do MediaDeck (Visualizador web) no PC. | Insira o PIN de 6 dígitos exibido na janela “Visualizador web” do MediaDeck no PC. | ja master now says the PIN is shown in the 'Web viewer' window (WebViewerWindow_Title = 'Visualizador web'), not in Settings; also 'Insira' per the app-wide verb. |
| `Details_DeleteTag.Text` | Remover | Remover marca | Removes the tag from the selected items (ja master now タグを外す, en 'Remove tag'); bare 'Remover' under 'Abrir o Gerenciador de marcas' is ambiguous. |
| ⚠ `Details_TagToolTip_AssignedCountFormat` | Selecionados: {0} de {1} itens | Atribuída a {0} de {1} itens selecionados | Code passes AssignedCount and TargetFileCount (shown only when several items are selected); 'Selecionados: {0} de {1} itens' misstates what {0} counts (en fixed the same way). 'Atribuída' agrees with 'marca'. |
| `WebViewerWindow_RegenerateDescription.Text` | Todos os dispositivos conectados serão desconectados. O código QR e o PIN também são gerados novamente sempre que o aplicativo reinicia. | Ao gerar novamente, a sessão de todos os dispositivos conectados será encerrada. O código QR e o PIN também são gerados novamente sempre que o aplicativo reinicia. | The condition (when regenerating) was missing, so it read as if devices are already disconnected; ja ログアウト = sign out, worded as 'sessão encerrada' to match QrCodeDescription ('com a sessão já iniciada'). |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（9 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `VideoPlayer_Mute.ToolTipService.ToolTip` (UI) | Sem áudio | Mudo | "Sem áudio" reads as a state; media players on Windows label the mute toggle "Mudo". |
| ⚠ `VideoPlayer_Mute.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (UI) | Sem áudio | Mudo | Keep accessible name identical to the tooltip; "Mudo" is the usual label for the mute toggle. |
| `WebViewerWeb_LoginTitle` | Digite o PIN | Insira o PIN | Cross-half 'Insira' vs 'Digite': Microsoft pt-BR renders 'enter' (a value) as 'inserir'; the other ~30 input prompts use 'Insira'. |
| `WebViewerWindow_HostNameInvalid` | Digite apenas um nome de domínio ou um endereço IPv4 (sem http:// nem número da porta). | Insira apenas um nome de domínio ou um endereço IPv4 (sem http:// nem número da porta). | 'Insira' for 'enter', consistent with the other validation messages ('Insira um número válido.'). |
| `WebViewer_Error_CertificatePasswordRequired` | A chave privada está criptografada. Digite a senha e importe novamente. | A chave privada está criptografada. Insira a senha e importe novamente. | 'Insira' for 'enter', consistent with the rest of the app. |
| `WebViewerWindow_ConnectSectionDescription.Text` | Leia o código QR com a câmera do celular ou digite a URL em um navegador | Leia o código QR com a câmera do celular ou insira a URL em um navegador | 'Insira' for 'enter', consistent with the rest of the app. |
| `WebViewer_Error_InvalidPort` | Informe 80, 443 ou um número de porta entre {0} e {1}. | Insira 80, 443 ou um número de porta entre {0} e {1}. | Third verb ('Informe') for the same 'enter a value' action; validation messages use 'Insira'. |
| `WebViewer_Error_PortUnavailable` | A porta {0} está em uso por outro aplicativo ou reservada pelo Windows. Informe outro número de porta. | A porta {0} está em uso por outro aplicativo ou reservada pelo Windows. Insira outro número de porta. | 'Insira' instead of 'Informe', consistent with the other validation messages. |
| `SortItemKey_Location` | Coordenadas | Localização | ja master replaced technical 座標 with 位置情報 (en Location); pt filter chip already says 'Localização'. |

</details>

<details><summary>言語内の不統一・参照先との食い違い（27 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `ExecutionConfigPage_Name` | Programas de execução | Programas externos | Same settings page is called 'Programas externos' in Config_Execution_Name / Execution_Header (ja 外部プログラム there); 'Programas de execução' is a literal calque. Key currently unused in code, aligned anyway. |
| ⚠ `BulkThumbnailRegeneration_SucceededTooltip.ToolTipService.ToolTip` | Êxito | Bem-sucedidos | Tooltip on a count icon next to 'Ignorados' (plural adjective); 'Êxito' (noun) mixes parts of speech in the same row. |
| ⚠ `BulkThumbnailRegeneration_FailedTooltip.ToolTipService.ToolTip` | Falha | Com falha | Tooltip on a count icon; aligned with 'Bem-sucedidos' / 'Ignorados' (describes the counted files). |
| ⚠ `SearchConfigPage_IncrementalLoadCountDesc.Text` | Tamanho do lote de itens adicionados à interface após a carga inicial | Tamanho do lote de itens adicionados à interface após o carregamento inicial | Aligned with 'carregamento inicial' in the labels above. |
| `WebViewerWeb_SuggestTag` | Tag | Marca | Glossary term for Tag is "Marca"; this is the only place in pt-BR still using "Tag". |
| `WebViewerWindow_HostNameBox.PlaceholderText` | Exemplo: mediadeck.home | Ex.: mediadeck.home | All other example placeholders use "Ex.:"; "Exemplo:" is the only outlier. |
| ⚠ `Duplicate_IntroMessage.Text` | Escolha um método de comparação e clique em “Iniciar detecção”. “Primeiro 1 MB” é mais rápido, mas em raros casos pode agrupar arquivos diferentes. | Escolha um método de comparação e clique em “Iniciar detecção”. “1 MB inicial” é mais rápido, mas em raros casos pode agrupar arquivos diferentes. | Must quote the combo box option label exactly (DuplicateDetector_HashType_Pre changed to "1 MB inicial"). |
| `ExecConfig_InternalDescription.Text` | Abre esta pasta no modo de exibição de biblioteca do MediaDeck. | Abre esta pasta na biblioteca do MediaDeck. | Cross-half: [Main] copy must be identical to the [UI] copy, which half B already corrected ('modo de exibição de biblioteca' reads as a view mode; ja = the library screen). |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | Tipo de execução | Método de execução | Same setting is 'Método de execução' in [Main] ExecConfig_ExecutionType.Header (ja master unified both to 実行方法). |
| `Config_Environment_Theme_Default` | Usar a configuração do sistema | Usar a configuração do Windows | ja master aligned this option with the accent-color option on the same page, which is 'Usar a configuração do Windows'. |
| `EnvironmentConfigPage_SectionDescription.Text` | Selecione o tema do aplicativo e o efeito de fundo | Selecione o tema do aplicativo, a cor de destaque e o efeito de fundo | ja master now lists the accent color too (the section has three settings: theme, accent color, background effect). |
| `TagManager_Detail.Text` | Detalhes | Descrição | This is the tag description field (ja master now 説明, en Description); the new-tag dialog labels the same field 'Descrição (opcional)'. |
| `TagManager_DetailInput.PlaceholderText` | Insira os detalhes | Insira uma descrição | Same field as NewTagDialog_DescriptionInput ('Insira uma descrição'). |
| `NavMenu_DuplicateDetector.Text` | Localizar arquivos duplicados | Detector de arquivos duplicados | The menu item must name the window it opens ('Detector de arquivos duplicados'); ja master unified both to 重複ファイル検出. Matches the other noun-style tool menu items (Gerenciador de marcas/pastas). |
| `UpdateAvailableNotification_MessageFormat` | O MediaDeck v{0} está disponível. Use o botão de atualização na barra de título para atualizar. | O MediaDeck v{0} está disponível. Use o botão “Atualização” na barra de título para atualizar. | ja master now quotes the title-bar button by its label; pt label is NavMenu_UpdateAvailable = 'Atualização'. |
| `UpdateAvailableNotification_Message` | Uma nova versão do MediaDeck está disponível. Use o botão de atualização na barra de título para atualizar. | Uma nova versão do MediaDeck está disponível. Use o botão “Atualização” na barra de título para atualizar. | ja master now quotes the title-bar button by its label; pt label is NavMenu_UpdateAvailable = 'Atualização'. |
| `FilterCreator_Location_Title` | Filtro de coordenadas | Filtro de localização | Must match FilterCreator_Location_ShortTitle 'Localização' (ja master 位置情報フィルター). |
| `FilterCreator_Location_Contains_True` | Com informações de coordenadas | Com informações de localização | Location terminology unified (ja master 位置情報を含む); matches 'Localização' and FilterCreator_Location_Description 'informações de localização (coordenadas)'. |
| `FilterItem_Location_Contains_True` | Com informações de coordenadas | Com informações de localização | Location terminology unified (ja master 位置情報を含む); matches 'Localização' and FilterCreator_Location_Description 'informações de localização (coordenadas)'. |
| `FilterCreator_Location_Contains_False` | Sem informações de coordenadas | Sem informações de localização | Location terminology unified (ja master 位置情報を含まない). |
| `FilterItem_Location_Contains_False` | Sem informações de coordenadas | Sem informações de localização | Location terminology unified (ja master 位置情報を含まない). |
| `FilterCreator_Duration_Title` | Duração | Filtro de duração | Every sibling filter title is 'Filtro de …' (ja/en masters now 再生時間フィルター / Duration filter). |
| `FilterManager_NoFilterItemsSummary` | Nenhuma regra | Nenhum critério de filtro | Same window calls these items 'critério de filtro' (Add/Select/Active labels); parallel to SortManager_NoSortItemsSummary 'Nenhum critério de ordenação'. ja master also unified to フィルター項目. |
| `FilterManager_EmptyFilterItemsMessage.Text` | Ainda não há regras. Escolha uma categoria acima para adicionar uma. | Ainda não há critérios de filtro. Escolha uma categoria acima para adicionar um. | 'regras' vs 'critérios de filtro' in the same window; parallel to SortManager_EmptySortItemsMessage. |
| `FilterManager_AndHint.Text` | São exibidos os arquivos que atendem a todas as regras | São exibidos os arquivos que atendem a todos os critérios | Shown above the list of 'Critérios de filtro aplicados'; 'regras' named nothing else in the window. |
| `FilterManager_EmptyConditionsDescription.Text` | Combine regras como marcas, classificação e resolução para filtrar suas mídias. | Combine critérios como marcas, classificação e resolução para filtrar suas mídias. | Use the window's term 'critérios' instead of 'regras'. |
| `Config_Search_Description` | Configurações de desempenho da pesquisa e do carregamento de dados | Configurar o desempenho da pesquisa e do carregamento de dados | All sibling settings-page descriptions use the infinitive 'Configurar …' (ja master now 〜を設定します like the others); this one was a noun phrase. |

</details>

<details><summary>不自然・直訳調の表現（22 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `About_License.Text` | Publicado sob a GNU General Public License v3.0 (GPL-3.0-only). | Distribuído sob a GNU General Public License v3.0 (GPL-3.0-only). | 'Publicado sob a licença' is a calque; Brazilian software uses 'Distribuído sob a …' (or 'Licenciado sob'). |
| `BulkThumbnailRegeneration_RunStatus_Completed` | Toda a regeneração foi concluída | Regeneração concluída | 'Toda a regeneração foi concluída' is a literal rendering of すべての; a status line in pt-BR is simply 'Regeneração concluída' (en: Regeneration completed). |
| `BulkThumbnailRegeneration_IncludeReadErrors.Content` | Tentar novamente também os arquivos com erro de leitura | Tentar novamente os arquivos com erro de leitura | Misplaced 'também' makes the checkbox label awkward and long; en 'Retry files with read errors'. |
| ⚠ `MoveFilesDialog_Description` | Escolha a pasta de destino de {0} arquivos. Você pode escolher uma pasta dentro das pastas adicionadas. | Escolha para onde mover {0} arquivos. O destino deve ser uma pasta dentro das pastas adicionadas. | 'a pasta de destino de {0} arquivos' is a calque; second sentence 'Você pode escolher…' sounds optional while the source states a restriction (移動先は登録済みフォルダの中から選べます). |
| ⚠ `SearchConfigPage_InitialLoadCount.Text` | Carga inicial | Itens no carregamento inicial | Label of a numeric item count; 'Carga inicial' lacks the 'count' meaning and 'carga' (freight/load) is less idiomatic than 'carregamento' for UI loading. |
| ⚠ `SearchConfigPage_IncrementalLoadCount.Text` | Carga incremental | Itens por carregamento adicional | Same as above; 'Carga incremental' is a calque and doesn't say it is a count. |
| ⚠ `SearchConfigPage_MaxLoadCount.Text` | Carga máxima | Máximo de itens carregados | Same as above; makes clear the value is an item count (en: Maximum load count). |
| ⚠ `Common_AndMoreCount` | +{0} mais | e mais {0} | Appended to a summary like "Duração (Crescente) → Tamanho (Decrescente) …"; "e mais 2" is the natural pt-BR form, "+2 mais" is a calque of "+2 more". |
| ⚠ `DuplicateDetector_HashType_Pre` | Primeiro 1 MB (rápido) | 1 MB inicial (rápido) | "Primeiro 1 MB" is a literal calque of "First 1 MB"; "1 MB inicial" is the natural way to say the first megabyte of the file. |
| `Viewer_ExecuteError_FileNotFound` | Arquivo não encontrado (ele pode ter sido movido ou excluído): {0} | Arquivo não encontrado (pode ter sido movido ou excluído): {0} | Explicit subject "ele" is translationese in pt-BR; the null subject is natural. |
| `FileChangeMonitor_BufferOverflow_Message` | O monitoramento de alterações de arquivos não conseguiu acompanhar. Para refletir o estado mais recente, recarregue as pastas manualmente. | O monitoramento de alterações de arquivos não conseguiu acompanhar todas as alterações. Para refletir o estado mais recente, verifique as pastas novamente no “Gerenciador de pastas”. | "não conseguiu acompanhar" with no object is incomplete in pt-BR; say what could not be kept up with. / There is no 'reload folders' command; ja master now says to rescan the folders in 「フォルダ管理」. Uses the app's scan verb ('verificar') and the actual window name. |
| `Viewer_EmptyResultDescription.Text` | Nenhum item corresponde às condições de pesquisa ou aos filtros atuais. Removendo algumas condições, mais itens podem aparecer. | Nenhum item corresponde às condições de pesquisa ou aos filtros atuais. Remova algumas condições para ver mais itens. | The dangling gerund "Removendo algumas condições, mais itens podem aparecer" is ungrammatical (subject mismatch) and awkward. |
| `LogConsole_AutoScrollToggle.ToolTipService.ToolTip` | Rola automaticamente até o final quando chegam novos logs. A rolagem para quando você rola para cima e é retomada quando você volta ao final. | Rola automaticamente até o final quando chegam novos logs. Rolar para cima pausa a rolagem automática, e voltar ao final a retoma. | "A rolagem para quando você rola para cima" is ambiguous ("para" = stops / preposition) and clumsy. |
| `UpdateNotification_SkipVersionButton.ToolTipService.ToolTip` | Você não será mais notificado sobre esta versão. Ainda é possível atualizar em “Sobre o MediaDeck”. | Não haverá mais notificações sobre esta versão. Ainda será possível atualizar em “Sobre o MediaDeck”. | Avoid the masculine-only "notificado" addressing the user (Microsoft pt-BR inclusive-language guidance); neutral phrasing with the same meaning. |
| `WebViewerWindow_PinRequiredDescription.Text` | Quando ativado, somente dispositivos que lerem o código QR, ou digitarem o PIN depois da URL, podem navegar | Quando ativado, somente os dispositivos que lerem o código QR ou que inserirem o PIN após acessar a URL poderão navegar | "digitarem o PIN depois da URL" literally means "after the URL"; mixed tense ("lerem … podem") fixed. / 'Insira/inserir' for entering the PIN (app-wide verb); 'após acessar a URL' avoids repeating 'inserir' and is the usual pt-BR verb for opening a URL. |
| `WebViewerWindow_HostNameDescription.Text` | Se você nomeou este PC com seu próprio servidor DNS ou o arquivo hosts, digite esse nome para usá-lo na URL e no código QR | Se você atribuiu um nome a este PC no seu próprio servidor DNS ou no arquivo hosts, insira esse nome para usá-lo na URL e no código QR | "nomeou este PC com seu próprio servidor DNS" is a literal calque; "atribuiu um nome … no servidor DNS / no arquivo hosts" is the natural phrasing. / 'Insira' for 'enter', consistent with the rest of the app. |
| `WebViewerWindow_ConnectStoppedHint.Text` | Inicie o servidor para mostrar aqui o código QR e a URL para conectar. | Ao iniciar o servidor, o código QR e a URL de conexão serão exibidos aqui. | "para mostrar aqui o código QR e a URL para conectar" is a word-for-word rendering with a doubled "para". |
| `ExecConfig_InternalDescription.Text` (UI) | Abre esta pasta no modo de exibição de biblioteca do MediaDeck. | Abre esta pasta na biblioteca do MediaDeck. | "modo de exibição de biblioteca" sounds like a view mode; ja means the library screen of MediaDeck. |
| `PdfBulkThumbnailConfig_PageNumberHint.Text` (UI) | Especifique começando em 1 | A numeração começa em 1 | "Especifique começando em 1" is awkward; a hint stating the numbering base is natural and parallels the other "começa em 1" headers. |
| `AlbumRepository_SmartAlbumNoConditions` | Não há condições de pesquisa para salvar. Insira condições na caixa de pesquisa antes de salvar. | Não há condições de pesquisa para salvar. Adicione condições na caixa de pesquisa antes de salvar. | ja master now says 追加して (en 'Add conditions'); search conditions are added as tokens, not typed values, and 'Insira' is reserved for entering a value. |
| `FolderManager_EmptyFoldersMessage.Text` | Clique no botão “Adicionar” para adicionar uma configuração de verificação de pasta. | Clique no botão “Adicionar” para adicionar uma pasta a ser verificada. | ja master changed jargon 'add a folder scan setting' to 'add a folder to scan' (en 'Select "Add" to add a folder to scan'). |
| ⚠ `FilterCreator_Exists_ShortTitle` | Existência | Existência do arquivo | Bare 'Existência' is unclear as a chip label; ja master now ファイルの有無, en 'File existence'. |

</details>

<details><summary>大文字・小文字（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TabViewModel_NewWindow` | nova janela | Nova janela | Standalone MenuFlyoutItem in the 'Mover a guia para outra janela' submenu; menu items use sentence case (en source lowercase is itself a source issue). |

</details>

<details><summary>記号・括弧・スペース（14 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | Ex.: 400MB, 1.5GB, 512KB | Ex.: 400MB; 1,5GB; 512KB | Brazil uses the decimal comma; parser (FileSizeText via DecimalSeparatorNormalizer) accepts both '1,5' and '1.5'. Semicolons avoid confusion with the decimal comma. |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | Insira um tamanho como “400MB” ou “1.5GB” (sem unidade, o valor é interpretado em bytes). | Insira um tamanho como “400MB” ou “1,5GB” (sem unidade, o valor é interpretado em bytes). | Brazilian decimal comma; parser accepts it (DecimalSeparatorNormalizer). |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | Ex.: 1/250, 0.5, 2 | Ex.: 1/250; 0,5; 2 | Brazilian decimal comma; MetadataValueParser normalizes '0,5'. Semicolons avoid list/decimal ambiguity. |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | Insira uma velocidade do obturador como “1/250”, “0.5” ou “2”. | Insira uma velocidade do obturador como “1/250”, “0,5” ou “2”. | Brazilian decimal comma; parser accepts it. |
| `WebViewerWeb_RemoveFilter` | Remover o filtro "{0}" | Remover o filtro “{0}” | pt-BR convention in this project uses typographic quotes “…” for values; ASCII quotes are only for command-line literals. |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | Ex.: 600, 10:00, 10m, 1h30m | Ex.: 600; 10:00; 10m; 1h30m | Sibling example placeholders in the same dialogs (file size, exposure time) now separate examples with ';' because pt-BR uses the decimal comma; aligned. |
| `TagRepository_TagButton.ToolTipService.ToolTip` | Clique para mudar para esta marca ou use Ctrl+clique para adicioná-la como condição AND. Solte itens aqui para marcá-los | Clique para mudar para esta marca ou use Ctrl+clique para adicioná-la como condição AND. Solte itens aqui para marcá-los. | Two-sentence text: the first sentence ends with a period but the last did not (ja master now ends both with 。). |
| `LogConsole_CopyFailed` | Não foi possível copiar para a Área de Transferência. Aguarde um momento e tente novamente | Não foi possível copiar para a Área de Transferência. Aguarde um momento e tente novamente. | Two-sentence text: the first sentence ends with a period but the last did not (ja master now ends both with 。). |
| `StatusBar_LogErrors_ToolTipFormat` | {0} erros foram registrados. Clique para abrir o console de log | {0} erros foram registrados. Clique para abrir o console de log. | Two-sentence text: the first sentence ends with a period but the last did not (ja master now ends both with 。). |
| `WebViewerWindow_HttpsDescription.Text` | Criptografa a conexão. É necessário um certificado | Criptografa a conexão. É necessário um certificado. | Two-sentence text: the first sentence ends with a period but the last did not (ja master now ends both with 。). |
| `EnvironmentConfigPage_RestartNotice.Message` | As alterações de tema, cor de destaque e efeito de fundo são aplicadas imediatamente | As alterações de tema, cor de destaque e efeito de fundo são aplicadas imediatamente. | InfoBar message is a full sentence; other InfoBar messages end with a period (ja/en now do too). |
| `Viewer_ContextCreateNewAlbum` | Criar novo álbum | Criar novo álbum... | Opens the new-album dialog; ja master now has '...' and the album pane's same command is 'Criar novo álbum...'. |
| `Viewer_ContextRecreateThumbnail` | Regenerar miniatura | Regenerar miniatura... | Opens the thumbnail picker, which needs more input; ja master now has '...' (Windows ellipsis convention). |
| `Viewer_ContextRenameFile` | Renomear | Renomear... | Opens the rename dialog; ja master now has '...' and the album menu already says 'Renomear...'. |

</details>

<details><summary>文法（4 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `WebViewerWindow_PortDescription.Text` | Altere se o servidor não puder iniciar porque outro aplicativo usa a porta (80, 443, 1024–65535) | Altere este número se o servidor não puder ser iniciado porque outro aplicativo está usando a porta (80, 443, 1024–65535) | "Altere se…" lacks the required object of the transitive verb. |
| `WebViewerWindow_NoCertificate.Text` | Nenhum certificado foi definido. Crie um ou importe de um arquivo. | Nenhum certificado foi definido. Crie um novo certificado ou importe um arquivo de certificado. | "importe de um arquivo" lacks the object of "importar"; rephrased naturally. |
| `WebViewer_Error_CertificateMissing` | O certificado HTTPS não foi definido ou não foi encontrado. Crie um certificado ou importe de um arquivo. | O certificado HTTPS não foi definido ou não foi encontrado. Crie um novo certificado ou importe um arquivo de certificado. | "importe de um arquivo" lacks the object of "importar"; aligned with WebViewerWindow_NoCertificate. |
| `WebViewerWindow_GenerateCertificateDescription.Text` | Cria um certificado autoassinado para o nome deste PC, o nome de domínio e os endereços IP atuais. Por ser autoassinado, o navegador mostra um aviso, a menos que você o instale no dispositivo como confiável. Para evitar o aviso, importe um certificado emitido para o seu nome de domínio. Crie novamente se os endereços IP ou o nome de domínio mudarem. | Cria um certificado autoassinado para o nome deste PC, o nome de domínio e os endereços IP atuais. Por ser autoassinado, o navegador mostra um aviso, a menos que você o instale no dispositivo como confiável. Para evitar o aviso, importe um certificado emitido para o seu nome de domínio. Crie-o novamente se os endereços IP ou o nome de domínio mudarem. | "Crie novamente" lacks its object; "Crie-o novamente" refers back to the certificate. |

</details>

<details><summary>数・複数形（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TabViewModel_OtherTabsFormat` | {0} e mais {1} guias | {0} e mais {1} | {1} = remaining tab count, often 1 → 'e mais 1 guias'. 'Guia 1 e mais 2' is natural pt-BR and number-safe; context (window list of tabs) makes the noun unnecessary. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 12 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Carregando sugestões de valores… | Carregando sugestões de valores... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Carregando a lista de chaves… | Carregando a lista de chaves... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Remover |
| `PropertyComparisonDialog_Error_CannotParseValue` | Não é possível interpretar o valor como {0}. | Não é possível interpretar o valor. Verifique o formato. |
| `Group_Date_YearMonthFormat` | {1}/{0} | {1:D2}/{0} |
| `Viewer_SearchingTitle.Text` | Pesquisando… | Pesquisando... |
| `StatusBar_Searching` | Pesquisando… | Pesquisando... |
| `StatusBar_SearchingItemCountFormat` | {0} itens (pesquisando…) | {0} itens (pesquisando...) |
| `Duplicate_Detecting.Text` | Detectando… | Detectando... |
| `WebViewerWeb_Loading` | Carregando… | Carregando... |
| `WebViewerWindow_ImportCertificateButton.Content` | Importar… | Importar... |
| `WebViewer_Status_Starting` | Iniciando… | Iniciando... |

</details>

<details><summary>見つけたが変えなかったもの（25 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `(glossary) Tag = Marca` | Reviewed the glossary choice 'Marca' for Tag. | Kept. It matches Microsoft pt-BR terminology (Windows File Explorer shows the 'Tags' property as 'Marcas'), and the verb 'marcar' (TagRepository_DropToTagCaption 'Marcar com “{0}”') reads naturally. The anglicism 'tag' is also widely understood by Brazilian users, but switching would touch 100+ strings across both halves with no clear gain. Minor caveat: 'marcar' can also mean 'tick a checkbox'; no string in this half is actually ambiguous in context. Recommend the B-half reviewer also keep 'Marca'. |
| `FilterCreator_FilePath_Prefix.Text / _Suffix / FilterCreator_Tag_Prefix / _Suffix / FilterCreator_FolderGroup_Prefix / _Suffix / FilterCreator_Rate_Prefix` | Fragment strings with an odd ' →' suffix ('Texto no caminho do arquivo: ' … ' →'). | Not used anywhere in XAML/C# (dead keys); fragment concatenation can't be judged without a layout. Suggest removing the keys in all languages. |
| `MapViewer_SetLocationHereFormat / MapViewer_LocationSetFormat / Viewer_LoadMoreToolTipAllFormat / CloseWindowDialog_MessageFormat` | Fixed plural ('{0} itens', 'os {0} restantes') gives '1 itens' / 'os 1 restantes' when {0}=1. | docs/localization.md explicitly allows fixed plurals for pt-BR like English; a real fix needs plural support in code. |
| `Statistics_YearHeader.Text / Statistics_NoTakenTime / Details_Property_TakenTime / SearchProperty_TakenTime / SortItemKey_TakenTime` | 'Data da foto' / 'ano da foto' for 撮影日時 also applies to videos. | Used consistently across the whole language (also GroupKey_TakenTime, Group_TakenTime_None in the other half) and understood by users; alternatives ('Data de captura') would have to change everywhere. Leave unless a native reviewer prefers otherwise. |
| `SearchToken_Exclude / SearchToken_Include / SearchToken_ExcludedFormat` | 'Omitir resultados correspondentes' / 'Deixar de omitir' / 'Omitir: {0}'. | Deliberately avoids 'Excluir' (= Delete in pt-BR); the family is consistent and clear. Acceptable. |
| `Slideshow_PauseButton / Slideshow_ResumeButton` | Key name '(Space)' is not localized (Windows pt-BR keyboard name: 'Espaço'). | docs/localization.md keeps shortcut hints such as (Space) in ASCII for all languages. |
| `Config_Environment_SystemBackdrop_Acrylic` | 'Acrylic' kept in English (Microsoft pt-BR docs sometimes say 'Acrílico'). | Treated as a Fluent material name like 'Mica', consistent with ja/en; not wrong. |
| `Group_Date_YearMonthFormat` | "{1}/{0}" renders e.g. "3/2024"; Brazilian convention is zero-padded "03/2024" (or "março de 2024"). | Needs {1:D2}, but RepositoryConsistencyTests requires the exact placeholder set of ja ({1}); needs a test exception or code-side formatting. |
| `Viewer_ContextRemoveFileSingle / Viewer_ContextRemoveFileMultiple / FolderManager_DeleteConfirmation_Title` | Dialog title says "Remover…" and the content says the files themselves are not deleted ("não serão excluídos"), but the primary button is DialogButton_Delete = "Excluir", which contradicts the message. | Code uses DialogButton_Delete for a remove-from-database action; needs a new DialogButton_Remove key ("Remover"). Changing DialogButton_Delete would break real delete dialogs. |
| `WebViewerWeb_LoginTitle / WebViewerWeb_LoginDescription / WebViewerWindow_HostNameInvalid / WebViewer_Error_CertificatePasswordRequired / WebViewerWindow_HostNameDescription` | Web viewer strings use "Digite" while the rest of the app (29 strings) uses "Insira" for "enter". | Both are acceptable Microsoft pt-BR verbs, and "Digite" is natural for typed PIN/password/host fields; left as is to avoid change for taste. |
| `GroupKey_TakenTime / Group_TakenTime_None (and SortItemKey_TakenTime etc.)` | "Data da foto" is the Windows photo property name but the key also groups videos. | Consistent across the language and matches Windows; a neutral term like "Data de captura" would require changing all occurrences. Needs native check. |
| `FilterManager_AndHint.Text` | "São exibidos os arquivos que atendem a todas as regras" is a passive construction; "Exibe os arquivos…" would be slightly more natural. | Grammatical and clear; change would be taste. |
| `Group_Resolution_8K` | "8K ou mais (4320p ou mais)" repeats "ou mais". | Mirrors the Japanese source (8K 以上 (4320p～)); acceptable. |
| `Tag glossary (Marca)` | Glossary uses "Marca" for Tag. | Kept: "Marca/Marcas" is the Microsoft pt-BR term (Windows file property "Marcas"), and it is used consistently in ~all strings; only the web viewer suggestion badge was fixed. |
| `(glossary) Tag = Marca` | Cross-half note: check that no 'Tag'/'Etiqueta' remains for this concept. | Verified across all 1,321 pt-BR strings: no 'Tag', 'Tags' or 'Etiqueta' remains; 'Marca/marcas/marcar' is used everywhere (B already fixed WebViewerWeb_SuggestTag). |
| `(example marker) Ex.: / ex.:` | Cross-half note: 'Ex.:' everywhere. | No 'Exemplo:', 'por exemplo' or 'e.g.' remains. Placeholders starting with the example use 'Ex.:'; inside parentheses or after a semicolon the lowercase 'ex.:' is correct pt-BR (e.g. 'Nome da ferramenta (ex.: VLC)', '(opcional; ex.: Viagens/2024)'), so this is one convention, not a mix. |
| `(decimal style) PropertyComparisonDialog_* / MetadataComparisonDialog_*` | Cross-half note: decimal comma in examples everywhere. | All decimal examples already use the comma ('1,5GB', '0,5'); the only remaining comma-separated example list (duration placeholder) was switched to ';'. Port list '(80, 443, 1024–65535)' and the error message examples in quotes are integers or quoted items, so no ambiguity. |
| `Common_AndMoreCount / TabViewModel_OtherTabsFormat` | Cross-half note: 'e mais {0}' pattern. | Already consistent: 'e mais {0}' and '{0} e mais {1}'. Verified in code (SortDisplayHelper/FilterItemDisplayHelper append it after a summary; MainWindow/CloseWindowDialog pass the tab name and remaining count). |
| `DuplicateDetector_HashType_Pre / Duplicate_IntroMessage.Text` | Cross-half note: '1 MB inicial' referenced consistently. | Already consistent: the option label and the quoted reference in the intro message both say '1 MB inicial'; no 'Primeiro 1 MB' remains. |
| `WebViewerWeb_LoginButton` | Button says 'Conectar' while QrCodeDescription now says 'com a sessão já iniciada'. | ja master button is 接続 (Connect), and 'Conectar' is a natural button label on the PIN page; only the descriptive texts use the sign-in wording. Left to avoid a taste change. |
| `Fixed plurals ({0} itens / {0} arquivos …, e.g. MapViewer_SetLocationHereFormat, FileRecycler_MovedToRecycleBin, FileRelocator_Moved, StatusBar_ItemCountFormat, LogConsole_CopiedSelectedFormat)` | Read '1 itens' / '1 arquivos' when the count is 1. | docs/localization.md explicitly allows fixed plurals for pt-BR; both halves left them, and a clean count-neutral wording would need many stylistic rewrites. Proper fix needs plural support in code. |
| `Range dashes (FilterCreator_Duration_Preset*, Group_Duration_*, Group_FileSize_*, WebViewerWindow_PortDescription, WebViewerWindow_CertificateValidityFormat)` | Compact presets use a hyphen ('1-10 min', '100 KB - 1 MB') while the port range and certificate validity use an en dash. | Each family is internally consistent and mirrors the source layout; hyphen in short chip labels is common in pt-BR UI. Not a cross-half inconsistency; changing would be taste. Native check if a stricter typographic style is wanted. |
| `ExecConfig_Args.ToolTipService.ToolTip / Execution_Help_*` | en now says 'Command-line arguments'; pt says 'Argumentos de inicialização'. | Used consistently across all startup-argument strings in both halves and both projects; understandable. Changing would touch many strings for little gain. |
| `FolderManager_RemoveFolder.Text / FolderManager_DeleteConfirmation_* / Group_Date_YearMonthFormat` | Handled by global decisions. | Left untouched as instructed. |
| `Statistics_YearHeader.Text / *_TakenTime ('Data da foto')` | 'foto' also applies to videos. | Both halves kept it consistently (Windows property name); needs native check before changing every occurrence. |

</details>

## ロシア語 (`ru`)

修正 79 件（うちネイティブ確認推奨 10 件、⚠ 印）。

<details><summary>誤訳・文脈違い（4 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `FolderManager_RemoveFolder.Text` | Удалить эту папку | Убрать папку из списка | The action only unregisters the folder (code: 'フォルダーの登録解除'); 'Удалить эту папку' next to a red trash icon reads as deleting the folder from disk. |
| ⚠ `WebViewerWeb_Previous` | Назад | Предыдущий | aria-label of the previous-item arrow in the web viewer lightbox (app.js:100). "Назад" means navigating back; for media navigation "Предыдущий" is expected. |
| ⚠ `WebViewerWeb_Next` | Далее | Следующий | aria-label of the next-item arrow (app.js:101). "Далее" is a wizard term ("Next step"); for media navigation "Следующий" is expected. |
| `WebViewerWeb_LoginDescription` | Введите 6-значный PIN-код, показанный в настройках MediaDeck (Веб-просмотр) на компьютере. | Введите 6-значный PIN-код, показанный в окне «Веб-просмотр» MediaDeck на компьютере. | ja says the PIN is shown in the 「Web ビューア」 window, not in Settings (en source error); 'настройки' also clashes with Settings = 'Параметры'. Window name matches WebViewerWindow_Title. |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `VideoBulkThumbnailConfig_ModePercentage.Content` (UI) | Процент от общей длины | Процент от продолжительности | Video length is "продолжительность" everywhere else in ru (Duration); "общей длины" is a literal rendering. |

</details>

<details><summary>言語内の不統一・参照先との食い違い（20 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `ExecutionConfigPage_Name` | Программы запуска | Внешние программы | 'Программы запуска' reads like 'startup programs'; the page is shown as 'Внешние программы' (Config_Execution_Name, Execution_Header). Key currently unused. |
| `Sort_Random` | Случайно | Случайный порядок | Sort options are noun phrases ('Дата изменения', 'Размер файла'); an adverb breaks the list. Matches Slideshow_RandomButton. |
| `SortItemKey_Random` | Случайно | Случайный порядок | Same sort-key list as Sort_Random: use a noun phrase like the other items. |
| `PropertyComparisonDialog_Error_CannotParseDuration` | Введите время в формате «600», «10:00», «10m» или «1h30m» (без единицы измерения — в секундах). | Введите продолжительность в формате «600», «10:00», «10m» или «1h30m» (без единицы измерения — в секундах). | The property is called 'Продолжительность' (SearchProperty_Duration); 'время' can be read as time of day. |
| `Viewer_ContextReanalyze` | Повторный анализ | Повторить анализ | Context-menu commands around it are infinitive verbs (Пересоздать эскиз, Обновить метаданные); noun phrase breaks the pattern. Same short length, also used for the button below. |
| `Details_ReadError_Reanalyze.Content` | Повторный анализ | Повторить анализ | Buttons should be infinitive verbs; aligned with the context-menu item (both 再解析). Kept short because it sits in a horizontal StackPanel next to «Открыть папку». |
| `UiConfigPage_ShowFilterInToolbarDescription.Text` | Если выключено, фильтры отображаются на левой панели. На панели инструментов список открывается кнопкой, а применяемые фильтры отображаются в виде чипов. | Если выключено, фильтры отображаются на левой панели. На панели инструментов список открывается кнопкой, а активные фильтры отображаются в виде чипов. | Same "применяемые" -> "активные" fix as Filter_ClearSelection, keeps the term consistent. |
| `WebViewerWindow_HostNameDescription.Text` | Если вы назначили этому компьютеру имя на своем DNS-сервере или в файле hosts, введите его, чтобы использовать в URL и QR-коде | Если вы назначили этому компьютеру имя на своем DNS-сервере или в файле hosts, введите это имя, чтобы использовать его в URL-адресе и QR-коде | Microsoft term is "URL-адрес" and other web-viewer strings already use it (URL-адрес скопирован etc.); also "введите его, чтобы использовать" lacked an object. |
| `WebViewerWindow_NoPinNotice.Message` | Любой пользователь той же локальной сети, знающий URL, может просматривать вашу библиотеку. | Любой пользователь той же локальной сети, знающий URL-адрес, может просматривать вашу библиотеку. | URL -> URL-адрес (Microsoft term, used elsewhere in the web viewer strings). |
| `WebViewerWindow_ConnectSectionDescription.Text` | Отсканируйте QR-код камерой смартфона или введите URL в браузере | Отсканируйте QR-код камерой смартфона или введите URL-адрес в браузере | URL -> URL-адрес (Microsoft term, used elsewhere in the web viewer strings). |
| `WebViewerWindow_ConnectStoppedHint.Text` | Запустите сервер, чтобы здесь отобразились QR-код и URL для подключения. | Запустите сервер, чтобы здесь отобразились QR-код и URL-адрес для подключения. | URL -> URL-адрес (Microsoft term, used elsewhere in the web viewer strings). |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | Например: 600, 10:00, 10m, 1h30m | Например: 600; 10:00; 10m; 1h30m | Sibling placeholder in the same dialog now separates examples with ';' (file size, exposure time); keep the example-list style uniform. |
| `ExecConfig_InternalDescription.Text` (UI) | Открыть эту папку в окне библиотеки MediaDeck. | Папка будет открыта в окне библиотеки MediaDeck. | [UI] copy must match the [Main] copy, which the A reviewer changed from an infinitive command to a description. |
| `SortManager_ActiveSortItemsLabel.Text` | Применяемые поля сортировки | Активные поля сортировки | B decided 適用中 = 'активные' (Filter_ClearSelection, UiConfigPage); 'Применяемые' is the same literal rendering in the other half. |
| `FilterManager_ActiveFilterItemsLabel.Text` | Применяемые элементы фильтра | Активные элементы фильтра | Same 適用中 -> 'активные' decision as Filter_ClearSelection and SortManager_ActiveSortItemsLabel. |
| `FilterManager_NoFilterItemsSummary` | Правила не заданы | Элементы фильтра не заданы | The same window calls フィルター項目 'элемент фильтра' (Add/Select/Remove/Active labels) but 'правило' here; unify on 'элемент фильтра' (parallel to 'Поля сортировки не заданы'). |
| `FilterManager_EmptyFilterItemsMessage.Text` | Правил пока нет. Выберите категорию выше, чтобы добавить правило. | Элементов фильтра пока нет. Выберите категорию выше, чтобы добавить элемент. | Unify 'правило' -> 'элемент фильтра' within the filter manager window (ja uses フィルター項目 throughout); parallels SortManager_EmptySortItemsMessage. |
| ⚠ `FilterManager_AndHint.Text` | Показывать файлы, соответствующие всем правилам | Показывать файлы, соответствующие всем элементам фильтра | Unify 'правило' -> 'элемент фильтра'; 'условия' is avoided because 'Условия фильтра' names the saved filter sets in the same window. |
| `FilterCreator_Location_Title` | Фильтр по координатам | Фильтр по местоположению | Shown with FilterCreator_Location_ShortTitle 'Местоположение' and the description 'сведений о местоположении'; ja uses 位置情報 for both. |
| `FilterCreator_Duration_Title` | Продолжительность | Фильтр по продолжительности | ja '再生時間フィルター'; every other FilterCreator_*_Title is 'Фильтр по ...', this one was just the noun. |

</details>

<details><summary>不自然・直訳調の表現（23 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Statistics_Error.Message` | Нажмите «Пересчитать» немного позже. | Немного подождите и нажмите «Пересчитать». | Literal word order; natural Russian retry instruction. Button name matches Statistics_Refresh. |
| ⚠ `Statistics_CleanupHeader.Text` | Состояние упорядочивания | Неупорядоченные элементы | 'Состояние упорядочивания' is translationese; the section lists counts of items without tags/rating/date or with missing files. |
| ⚠ `SearchConfigPage_MaxLoadCount.Text` | Максимум загрузки | Максимальная загрузка | 'Максимум загрузки' is ungrammatical-sounding as a label; parallel to 'Начальная загрузка' / 'Дополнительная загрузка'. |
| `ExecConfig_InternalDescription.Text` | Открыть эту папку в окне библиотеки MediaDeck. | Папка будет открыта в окне библиотеки MediaDeck. | This is a description of what the 'internal' execution type does, not a command; the infinitive reads like a button label. |
| `Execution_Help_Expander.Header` | Справка по аргументам запуска (необязательно) | Справка по аргументам запуска | '(необязательно)' qualifies the arguments field, not the help; it is odd in an expander header (en also drops it). |
| `Execution_Help_Intro.Text` | В аргументах запуска (необязательно) можно использовать следующие заполнители, чтобы при запуске подставлять сведения о файле. | В аргументах запуска можно использовать следующие заполнители: при запуске вместо них подставляются сведения о файле. | Parenthetical '(необязательно)' mid-sentence is awkward; smoother wording of the placeholder explanation. |
| `MoveFilesDialog_Description` | Выберите папку, в которую нужно переместить файлы (выбрано: {0}). Папку можно выбрать среди добавленных папок. | Выберите папку, в которую нужно переместить файлы (выбрано: {0}). Можно выбрать любую папку внутри добавленных папок. | Repetitive 'Папку ... папок' and 'среди' suggests picking only the registered folders themselves; ja means any folder inside the registered folders. |
| `FolderManager_EmptyFoldersMessage.Text` | Нажмите кнопку «Добавить», чтобы добавить параметры сканирования папки. | Нажмите кнопку «Добавить», чтобы настроить сканирование папки. | Avoid 'Добавить ... добавить параметры'; natural phrasing. |
| ⚠ `Config_Environment_AccentColor_SageTeal` | Шалфейный бирюзовый | Серо-бирюзовый | Two stacked colour adjectives without a hyphen are unnatural; Russian colour names use hyphenated compounds. 'Sage teal' = muted greyish teal. |
| `ThumbnailConfigPage_LargeThumbnailSizeDesc.Text` | Укажите максимальный размер длинной стороны больших эскизов (для PDF — размер отрисовки). Изменение применяется к эскизам, создаваемым после него. | Укажите максимальный размер длинной стороны больших эскизов (для PDF — размер отрисовки). Изменения применяются к эскизам, которые будут созданы позже. | Same clumsy 'создаваемым после него' as ThumbnailSizeDesc; keep the two descriptions consistent. |
| `FileChangeSync_Description.Text` | Обнаружено перемещение или удаление файлов извне. | Обнаружено, что файлы были перемещены или удалены вне MediaDeck. | 'удаление файлов извне' is ambiguous/unnatural (sounds like files removed from outside); state that the change happened outside the app. |
| `BulkThumbnailRegeneration_HeaderDescription.Text` | Проверьте параметры для каждого типа медиа и пересоздайте эскизы пакетно | Проверьте параметры для каждого типа медиа и запустите пакетное пересоздание эскизов | 'пересоздайте эскизы пакетно' is a calque; adverb 'пакетно' is unnatural in Russian. |
| ⚠ `BulkThumbnailRegeneration_TargetFiles.Text` | Целевые файлы | Файлы для обработки | 'Целевые файлы' is a calque of 'target files'. |
| ⚠ `FileChangeMonitor_BufferOverflow_Message` | Отслеживание изменений файлов не успело обработать все изменения. Чтобы отразить актуальное состояние, повторно загрузите папки вручную. | Не удалось отследить все изменения файлов. Чтобы отобразить актуальное состояние, повторно просканируйте папки вручную. | Literal translationese ("Отслеживание ... не успело обработать", "отразить актуальное состояние"); the manual reload in the UI is the folder scan (Сканировать эту папку / Сканировать все), so name that action. |
| `FileChangeMonitor_ApplyError_Title` | Ошибка применения синхронизации | Ошибка синхронизации | "Ошибка применения синхронизации" is an unnatural literal calque; dialog title just needs "sync error". |
| `Feedback_ContactTextBox.Header` | Контакт для ответа (необязательно) | Контактные данные (необязательно) | "Контакт для ответа" is colloquial/literal; standard form label is "Контактные данные". |
| `UpdateNotification_Status_FailedNotWritable` | Не удается установить обновление, так как папка MediaDeck недоступна для записи. Переместите MediaDeck в папку с правом записи или обновите приложение вручную со страницы загрузки. | Не удается установить обновление, так как папка MediaDeck недоступна для записи. Переместите MediaDeck в папку, доступную для записи, или обновите приложение вручную со страницы загрузки. | "папку с правом записи" is awkward; mirrors the "недоступна для записи" wording used earlier in the same sentence. |
| `Filter_ClearSelection.ToolTipService.ToolTip` | Сбросить все применяемые фильтры | Сбросить все активные фильтры | "применяемые" (being applied) is a literal rendering of 適用中; "активные" is the natural term for currently applied filters. |
| `TagManager_TagNameEmptyError.Text` | Имя тега пустое, поэтому имя не сохранено | Имя тега не указано, поэтому оно не сохранено | "Имя тега пустое ... имя не сохранено" is a literal calque with a repeated noun; natural Russian says the name is not specified. |
| `LogConsole_DetailTextBox.PlaceholderText` | Выберите запись, чтобы увидеть здесь подробности, включая сообщение исключения и трассировку стека (Shift или Ctrl — выбрать несколько) | Выберите запись, чтобы увидеть здесь подробности, включая сообщение исключения и трассировку стека (чтобы выбрать несколько записей, используйте Shift или Ctrl) | "(Shift или Ctrl — выбрать несколько)" is telegraphic; full instruction reads naturally in a placeholder that already uses full sentences. |
| `WebViewerWindow_StartOnLaunchLabel.Text` | Запускать при запуске MediaDeck | Запускать вместе с MediaDeck | "Запускать при запуске" is a tautology; standard phrasing is "запускать вместе с ...". |
| `WebViewerWindow_GenerateCertificateDescription.Text` | Создает самозаверяющий сертификат для имени этого компьютера, доменного имени и текущих IP-адресов. Поскольку он самозаверяющий, браузер показывает предупреждение, пока вы не установите его на устройство как доверенный. Чтобы его не было, импортируйте сертификат, выданный для вашего доменного имени. Создайте его заново, если IP-адреса или доменное имя изменятся. | Создает самозаверяющий сертификат для имени этого компьютера, доменного имени и текущих IP-адресов. Поскольку он самозаверяющий, браузер показывает предупреждение, пока вы не установите его на устройство как доверенный. Чтобы избежать предупреждения, импортируйте сертификат, выданный для вашего доменного имени. Если IP-адреса или доменное имя изменятся, создайте сертификат заново. | "Чтобы его не было" is colloquial and "Создайте его заново" has an ambiguous pronoun right after a different certificate was mentioned; name the object explicitly. |
| `WebViewerWindow_CertificateMismatchNotice.Title` | Сертификат не охватывает адрес QR-кода | Сертификат не соответствует адресу в QR-коде | "не охватывает адрес QR-кода" is a literal calque of "does not cover"; also aligns with the label «Адрес в QR-коде». |

</details>

<details><summary>記号・括弧・スペース（12 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Statistics_Summary` | Элементов: {0}, {1} | Всего элементов: {0} ({1}) | {1} is a localized file size such as '3,2 ГБ'; a separating comma next to a decimal comma is ambiguous ('Элементов: 1 234, 3,2 ГБ'). ja 全 = 'всего'. |
| `ThumbnailConfigPage_ThumbnailSizeDesc.Text` | Укажите размер длинной стороны маленьких эскизов, используемых в списке, сетке и т. п.. Изменение применяется к эскизам, создаваемым после него. | Укажите размер длинной стороны маленьких эскизов, которые используются в списке, сетке и т. п. Изменения применяются к эскизам, которые будут созданы позже. | Double period after 'т. п.'; 'Изменение применяется к эскизам, создаваемым после него' is clumsy. |
| `FilterCreator_Duration_Description` | Отбор видео по диапазону продолжительности (минимум и (или) максимум). | Отбор видео по диапазону продолжительности (минимум, максимум или оба значения). | Nested parentheses "(минимум и (или) максимум)" read badly; rephrased without the inner brackets. |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | Например: 400MB, 1.5GB, 512KB | Например: 400MB; 1,5GB; 512KB | Global decision: decimal comma in ru input examples (parser accepts '1,5GB' in any region); examples separated by ';' so the comma is unambiguous. |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | Введите размер в формате «400MB» или «1.5GB» (без единицы измерения — в байтах). | Введите размер в формате «400MB» или «1,5GB» (без единицы измерения — в байтах). | Decimal comma, matching the placeholder example in the same dialog. |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | Например: 1/250, 0.5, 2 | Например: 1/250; 0,5; 2 | Decimal comma ('0,5') per global decision; ';' between examples so '0,5' is not read as two values. |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | Введите выдержку в формате «1/250», «0.5» или «2». | Введите выдержку в формате «1/250», «0,5» или «2». | Decimal comma, matching the placeholder example. |
| `TagRepository_TagButton.ToolTipService.ToolTip` | Щелкните, чтобы переключиться на этот тег; Ctrl+щелчок — добавить его с условием AND. Перетащите сюда элементы, чтобы назначить им тег | Щелкните, чтобы переключиться на этот тег; Ctrl+щелчок — добавить его с условием AND. Перетащите сюда элементы, чтобы назначить им тег. | Multi-sentence tooltip lacked the final period (ja ends with 。; other multi-sentence tooltips end with a period). |
| `EnvironmentConfigPage_RestartNotice.Message` | Изменения темы, цвета элементов и эффекта фона применяются сразу | Изменения темы, цвета элементов и эффекта фона применяются сразу. | Full-sentence InfoBar message missing its period (ja ends with 。; other InfoBar messages end with a period). |
| `LogConsole_CopyFailed` | Не удалось скопировать в буфер обмена. Подождите немного и повторите попытку | Не удалось скопировать в буфер обмена. Подождите немного и повторите попытку. | Second sentence missing its period (ja ends with 。); Clipboard_CopyFailed_Message ends with a period. |
| `StatusBar_LogErrors_ToolTipFormat` | Зарегистрировано ошибок: {0}. Щелкните, чтобы открыть консоль журнала | Зарегистрировано ошибок: {0}. Щелкните, чтобы открыть консоль журнала. | Missing final period; parallel NavMenu_SyncNotification_ToolTipFormat ('... Щелкните, чтобы просмотреть.') has one. |
| `WebViewerWindow_HttpsDescription.Text` | Шифрует соединение. Требуется сертификат | Шифрует соединение. Требуется сертификат. | Two-sentence description missing the final period (ja ends with 。). |

</details>

<details><summary>文法（6 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `Execution_Description.Text` | Настройка внешних программ для открытия медиаэлементов и их аргументов запуска. | Настройка внешних программ, в которых открываются медиаэлементы, и аргументов их запуска. | 'их аргументов запуска' grammatically attaches to 'медиаэлементов' (the arguments belong to the programs). |
| ⚠ `WebViewerWindow_PinRequiredDescription.Text` | Если включено, просматривать смогут только устройства, открывшие QR-код или введшие PIN-код после ввода URL | Если включено, просматривать библиотеку смогут только устройства, на которых страница открыта по QR-коду или введен PIN-код после ввода URL-адреса | "устройства, открывшие QR-код или введшие PIN-код" is clumsy (a device does not "open a QR code"; "введшие" is an awkward participle). Also URL -> URL-адрес for consistency. |
| `WebViewerWindow_ImportCertificateDescription.Text` | Импортирует сертификат PFX (.pfx / .p12) или PEM (.pem / .crt / .cer) вместе с закрытым ключом. Если в файле PEM нет закрытого ключа, затем выберите файл ключа. | Импортирует сертификат PFX (.pfx / .p12) или PEM (.pem / .crt / .cer) вместе с закрытым ключом. Если в файле PEM нет закрытого ключа, следующим шагом нужно будет выбрать файл ключа. | "Если ..., затем выберите файл ключа" mixes a conditional with "затем" and an imperative in a description; rephrased as what happens next. |
| `WebViewerWindow_QrCodeDescription.Text` | Если требуется PIN-код, после сканирования просмотр откроется уже с выполненным входом. Не показывайте его другим. | Если требуется PIN-код, при сканировании QR-кода веб-просмотр откроется с уже выполненным входом. Не показывайте QR-код посторонним. | "Не показывайте его другим" grammatically points to "просмотр" (the only masculine noun), not the QR code; name the QR code explicitly. |
| `VideoPlayer_PlayPause.ToolTipService.ToolTip` (UI) | Воспроизвести / пауза | Воспроизведение / пауза | Mixes an infinitive verb with a noun ("Воспроизвести / пауза"); use two nouns for a toggle, as in Windows media players. |
| `VideoPlayer_PlayPause.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (UI) | Воспроизвести / пауза | Воспроизведение / пауза | Same as the tooltip: avoid mixing verb and noun in a toggle name. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 13 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Загрузка вариантов значений… | Загрузка вариантов значений... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Загрузка списка ключей… | Загрузка списка ключей... |
| `FolderManager_DeleteConfirmation_Title` | Удалить эту папку? Это действие нельзя отменить. | Убрать папку из списка? Это действие нельзя отменить. |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Убрать |
| `PropertyComparisonDialog_Error_CannotParseValue` | Не удается интерпретировать значение как {0}. | Не удается интерпретировать значение. Проверьте формат. |
| `Group_Date_YearMonthFormat` | {1}.{0} | {1:D2}.{0} |
| `Viewer_SearchingTitle.Text` | Поиск… | Поиск... |
| `StatusBar_Searching` | Поиск… | Поиск... |
| `StatusBar_SearchingItemCountFormat` | Элементов: {0} (поиск…) | Элементов: {0} (поиск...) |
| `Duplicate_Detecting.Text` | Поиск… | Поиск... |
| `WebViewerWeb_Loading` | Загрузка… | Загрузка... |
| `WebViewerWindow_ImportCertificateButton.Content` | Импортировать… | Импортировать... |
| `WebViewer_Status_Starting` | Запуск… | Запуск... |

</details>

<details><summary>見つけたが変えなかったもの（19 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `Config_Environment_Name` | 'Среда' (Environment) is literal; the page holds appearance, data folder and update settings, and 'Среда' also means Wednesday. A Russian app would more likely say 'Общие' or 'Оформление'. | Departs from the ja concept and other languages; needs owner/native decision. |
| `Statistics_TagHeader.Text` | '(топ-30)' is slightly colloquial. | Widely used and understood in Russian UIs; acceptable. |
| `FolderManager_DeleteConfirmation_Title (B half)` | 'Удалить эту папку? Это действие нельзя отменить.' also suggests deleting the folder from disk; it should match the button wording proposed for FolderManager_RemoveFolder (e.g. 'Убрать папку из списка? Это действие нельзя отменить.'). | Key belongs to the B half; flagged for consistency with the A-half change. |
| `Sort_ToggleDirection / SortManager_SortDirectionToggle` | 'Переключить: по возрастанию / по убыванию' is a bit stiff. | Acceptable and the keys are currently unused. |
| `FilterCreator_FolderGroup_Suffix.Text` | ' (файлы)' does not render ja 'ファイルを検索する' meaningfully. | Key is unused (no XAML/C# reference); not worth changing without a real context. |
| `Slideshow_PauseButton / Slideshow_ResumeButton` | Russian Windows names the key 'Пробел' rather than 'Space'. | docs/localization.md keeps shortcut hints like (Space) as-is for visibility. |
| `Config_Environment_SystemBackdrop_Mica / _Acrylic` | Left in Latin script. | Fluent material names; acceptable to keep untranslated. |
| `EnvironmentConfigPage_AccentColorLabel.Text` | 'Цвет элементов' is the Windows 10 term; Windows 11 uses 'Контрастный цвет'. | Both are Microsoft terms; 'Контрастный цвет' clashes with contrast themes, so current is fine. |
| `Group_Date_YearMonthFormat` | "{1}.{0}" renders the month unpadded ("3.2024"); Russian date convention is "03.2024" (or a month name). en uses {1:D2}. | RepositoryConsistencyTests compares placeholders including format specifiers with ja ({1}), so "{1:D2}.{0}" would fail CI. Needs a code/test change (pass a pre-padded month or allow format specifiers). |
| `FolderManager_DeleteConfirmation_Title` | "Удалить эту папку?" can be read as deleting the folder from disk, while the action only removes the folder registration from MediaDeck (code comment: 登録の解除). | Source (ja/en) has the same ambiguity; should be clarified in the master first (e.g. "…ライブラリから削除しますか") and then propagated to all languages. |
| `Group_FileSize_* / DuplicateDetector_HashType_Pre` | Size units are Latin (KB/MB/GB) while Russian Windows shows КБ/МБ/ГБ; docs/localization.md even cites МБ as an example. | File sizes shown elsewhere are formatted in code with hard-coded Latin units (FileSizeConverter, FileSizeText), so switching only resource strings would create inconsistency. Needs a code change first. |
| `ExecConfig_ToolName.PlaceholderText / FilterCreator_Duration_*Placeholder / *Например:` | "например:" with a colon; standard Russian punctuation is "например, VLC". | Used consistently across the whole ru file (both halves, ~15 strings) and acceptable in placeholder style; changing only this half would create inconsistency. Optional global cleanup. |
| `DuplicateDetector_HashType_Pre` | "Первый 1 MB (быстро)" is slightly awkward Russian. | Grammatically acceptable and referenced verbatim in Duplicate_IntroMessage; any change must update both, and depends on the KB/MB unit decision above. |
| `FilterCreator_*_Description` | Descriptions start with "Отбор …" (1С-style); "Фильтрация …" would be more common in consumer apps. | Acceptable and internally consistent; taste. |
| `SortItemKey_Location` | 位置情報 is 'Координаты' in the sort-key list but 'Местоположение' in the filter UI. | 'Координаты' is precise for a sort key and the filter options also say 'Есть/Нет координат'; acceptable, not a clash on one screen. |
| `Slideshow_PauseButton / Slideshow_ResumeButton / Viewer_ShortcutDeleteKey` | Key names stay Latin (Space, Esc, Delete, Shift, Ctrl); Russian docs sometimes say 'Пробел'. | Consistent across the whole ru file and docs/localization.md keeps shortcut hints as-is. |
| `Group_FileSize_* / DuplicateDetector_HashType_Pre` | Latin KB/MB/GB units (Russian Windows: КБ/МБ/ГБ). | Needs a code change first (sizes elsewhere are formatted in code with Latin units); kept as B reviewer reported. |
| `Config_Environment_Name` | 'Среда' is literal (A reviewer). | Needs an owner decision; kept. |
| `About_Description / AppDescription vs others` | 'и т. д.' here, 'и т. п.' elsewhere. | Both are standard; taste. |

</details>

## イタリア語 (`it`)

修正 119 件（うちネイティブ確認推奨 21 件、⚠ 印）。

<details><summary>誤訳・文脈違い（9 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `ScanConfigPage_TargetExtensionsHeader.Text` | Estensioni di destinazione | Estensioni da analizzare | "di destinazione" means destination; these are the extensions included in the scan (対象拡張子). |
| `ScanConfigPage_Description` | Configura le estensioni di destinazione e la modalità di analisi | Configura le estensioni da analizzare e la modalità di analisi | Same "estensioni di destinazione" (destination) error; aligned with the page header. Key currently unused but kept consistent with Config_Scan_Description. |
| `Config_Scan_Description` | Configura le estensioni di destinazione e la modalità di analisi | Configura le estensioni da analizzare e la modalità di analisi | "estensioni di destinazione" means destination extensions; use the same wording as the Scan page header. |
| `RenameAlbumDialog_Error_NotFound` | Impossibile trovare l'album di destinazione. | Impossibile trovare l'album specificato. | 対象のアルバム is the album being renamed, not a destination album; "di destinazione" is wrong here. |
| `BulkThumbnailRegeneration_TargetFiles.Text` | File di destinazione | File da elaborare | Header of the list of files to regenerate (対象ファイル); "File di destinazione" means destination files. |
| `Clipboard_FileCopyFailed_Message` | Impossibile trovare o leggere il file oppure un'altra app sta usando gli Appunti. Riprovare. | Impossibile trovare o leggere il file. È anche possibile che un'altra app stia usando gli Appunti. Riprovare. | Source says another app MAY be using the clipboard; the translation stated it as a fact. |
| `VideoPlayer_SetPointAWithTime` | Imposta punto A (ora {0}) | Imposta punto A (attuale: {0}) | {0} is the currently set A point (code: _repeatStartTicks), not the playback time; 'ora' is ambiguous (now/hour). |
| `VideoPlayer_SetPointBWithTime` | Imposta punto B (ora {0}) | Imposta punto B (attuale: {0}) | {0} is the currently set B point; 'ora' is ambiguous (now/hour). |
| `WebViewerWindow_Notice.Message` | È possibile sfogliare la libreria dal browser di uno smartphone o tablet. Usarla solo su una rete attendibile, come quella di casa. Possono connettersi solo i dispositivi della stessa rete locale. | È possibile sfogliare la raccolta dal browser di uno smartphone o tablet. Usare questa funzionalità solo su una rete attendibile, come quella di casa. Possono connettersi solo i dispositivi della stessa rete locale. | 'Usarla' grammatically refers to 'la libreria', not the feature. Also library = 'raccolta' everywhere else in Italian (Aggiungi alla raccolta, visualizzazione raccolta). |

</details>

<details><summary>用語（Windows 標準語・一般的な語）（13 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `VideoPlayer_SnapshotSaved` | Immagine fissa salvata: {0} | Fermo immagine salvato: {0} | 'Fermo immagine' is the usual Italian term for a still captured from a video; 'immagine fissa' is uncommon. |
| ⚠ `VideoPlayer_SnapshotFailed` | Impossibile salvare l'immagine fissa | Impossibile salvare il fermo immagine | Consistent with 'fermo immagine' (still frame from video). |
| ⚠ `VideoPlayer_SaveSnapshot.Text` (UI) | Salva immagine fissa | Salva fermo immagine | Consistent with 'fermo immagine' (still frame from video). |
| `WebViewerWeb_TypeArchive` | Archivi | Archivi compressi | Glossary: Archive = 'Archivio compresso' (used in Group_MediaType_Archive etc.). |
| `WebViewerWindow_HostNameDescription.Text` | Se è stato assegnato un nome a questo PC con il proprio server DNS o il file hosts, inserirlo per usarlo nell’URL e nel codice QR | Se è stato assegnato un nome a questo PC con il proprio server DNS o il file hosts, immetterlo per usarlo nell'URL e nel codice QR | 'immettere' is used for text entry everywhere else in Italian; straight apostrophe. |
| `WebViewerWindow_HostNameInvalid` | Inserire solo un nome di dominio o un indirizzo IPv4 (senza http:// né numero di porta). | Immettere solo un nome di dominio o un indirizzo IPv4 (senza http:// né numero di porta). | 'Immettere' is used for text entry everywhere else in Italian (29 strings). |
| `WebViewerWindow_ConnectSectionDescription.Text` | Scansionare il codice QR con la fotocamera dello smartphone o inserire l’URL in un browser | Scansionare il codice QR con la fotocamera dello smartphone o immettere l'URL in un browser | 'immettere' for text entry as elsewhere; straight apostrophe. |
| `WebViewer_Error_CertificatePasswordRequired` | La chiave privata è crittografata. Inserire la password, quindi importare di nuovo. | La chiave privata è crittografata. Immettere la password, quindi importare di nuovo. | 'Immettere' for text entry as elsewhere. |
| ⚠ `WebViewerWindow_CertificateNamesLabel.Text` | Emesso per | Rilasciato a | Windows certificate viewer (it-IT) uses 'Rilasciato a' for 'Issued to/for'. |
| ⚠ `WebViewerWindow_GenerateCertificateDescription.Text` | Crea un certificato autofirmato per il nome di questo PC, il nome di dominio e gli indirizzi IP attuali. Essendo autofirmato, il browser mostra un avviso finché non viene installato sul dispositivo come attendibile. Per evitarlo, importare invece un certificato emesso per il proprio nome di dominio. Ricrearlo se gli indirizzi IP o il nome di dominio cambiano. | Crea un certificato autofirmato per il nome di questo PC, il nome di dominio e gli indirizzi IP attuali. Essendo autofirmato, il browser mostra un avviso finché non viene installato sul dispositivo come attendibile. Per evitarlo, importare invece un certificato rilasciato per il proprio nome di dominio. Ricrearlo se gli indirizzi IP o il nome di dominio cambiano. | Certificates are 'rilasciati' in Windows Italian terminology; matches the 'Rilasciato a' label. |
| `Viewer_ShortcutDeleteKey` | Delete | Canc | it-IT now localizes key names (Maiusc for Shift); the Delete key is labelled "Canc" on Italian keyboards and Italian Windows menus show "Canc" as the accelerator text next to Elimina. |
| ⚠ `Slideshow_PauseButton.ToolTipService.ToolTip` | Pausa (Space) | Pausa (Barra spaziatrice) | Key names are localized in Italian (Maiusc, Canc); Microsoft Italian terminology for Space/Spacebar is "Barra spaziatrice". Tooltip, so length is not an issue. |
| ⚠ `Slideshow_ResumeButton.ToolTipService.ToolTip` | Riprendi (Space) | Riprendi (Barra spaziatrice) | Same as Slideshow_PauseButton: localized key name "Barra spaziatrice". |

</details>

<details><summary>言語内の不統一・参照先との食い違い（16 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TagManager_Detail.Text` | Dettagli | Descrizione | This is the tag's free-text description field (TextBox, AcceptsReturn); the same field is labelled "Descrizione (facoltativa)" in the New tag dialog. "Dettagli" reads like a details pane. |
| `TagManager_DetailInput.PlaceholderText` | Immettere i dettagli | Immettere una descrizione | Placeholder of the tag description box; matches NewTagDialog_DescriptionInput and the "Descrizione" label. |
| ⚠ `UpdateNotification_VersionTransitionUnknownLatestFormat` | Corrente: v{0}  →  È disponibile una versione più recente | Attuale: v{0}  →  È disponibile una versione più recente | Align with VersionTransitionFormat ('Attuale'). |
| `Group_TakenTime_None` | Senza data di acquisizione | Nessuna data di acquisizione | Other 'none' groups use 'Nessuna/Nessun …' (Nessuna estensione, Nessuna durata, Nessuna cartella). |
| ⚠ `Duplicate_IntroMessage.Text` | Scegliere un metodo di confronto e fare clic su “Avvia rilevamento”. “Primo 1 MB” è più veloce, ma in rari casi può raggruppare file diversi. | Scegliere un metodo di confronto e fare clic su “Avvia rilevamento”. “1 MB iniziale” è più veloce, ma in rari casi può raggruppare file diversi. | Must match the renamed option DuplicateDetector_HashType_Pre. |
| `FileReadProblem_Unreadable_Title` | Alcuni file non possono essere letti | Impossibile leggere alcuni file | Align error titles with the 'Impossibile …' pattern used throughout (e.g. 'Impossibile analizzare alcune cartelle'). |
| `FileReadProblem_RegistrationFailed_Title` | Alcuni file non possono essere aggiunti | Impossibile aggiungere alcuni file | Same 'Impossibile …' title pattern as other error titles. |
| `Filter_OpenSettingsMenu.Text` | Impostazioni filtro... | Impostazioni dei filtri... | Sibling menu items use 'Impostazioni di ordinamento...' / 'Impostazioni di raggruppamento...'; 'Impostazioni filtro...' broke the pattern. |
| `ThumbnailPicker_VideoPreviewHint.Text` (UI) | Scegliere la posizione di riproduzione e fare clic su “Rigenera” (, . = 1 fotogramma, Shift+←/→ = 1 s) | Scegliere la posizione di riproduzione e fare clic su “Rigenera” (, . = 1 fotogramma, Maiusc+←/→ = 1 s) | Modifier keys must be localized consistently; LogConsole_DetailTextBox already uses 'Maiusc' (Italian keyboard label). |
| `WebViewerWindow_NoPinNotice.Message` | Chiunque nella stessa rete locale conosca l’URL può sfogliare la libreria. | Chiunque nella stessa rete locale conosca l'URL può sfogliare la raccolta. | Library is 'raccolta' elsewhere in Italian; straight apostrophe. |
| `WebViewerWindow_HostNameBox.PlaceholderText` | Esempio: mediadeck.home | Es.: mediadeck.home | Other example placeholders use 'Es.:' / 'es.:' (ExecConfig_FilePath etc.). |
| `PropertyComparisonDialog_DurationValue.PlaceholderText` | Es.: 600, 10:00, 10m, 1h30m | Es.: 600; 10:00; 10m; 1h30m | Same dialog shows either this or the file-size placeholder; use the same ";" example separator in both now that the file-size examples contain a decimal comma. |
| `ExecConfig_ExecutionTypeLabel.Text` (UI) | Tipo di esecuzione | Modalità di esecuzione | Same ja term (実行方法) as ExecConfig_ExecutionType.Header "Modalità di esecuzione"; label and ComboBox in the same execution-config view should not use two different names. |
| `Filter_Settings.ToolTipService.ToolTip` | Impostazioni filtro | Impostazioni dei filtri | B renamed the menu item Filter_OpenSettingsMenu to "Impostazioni dei filtri..."; the toolbar button tooltip that opens the same window should match (siblings: "Impostazioni di ordinamento" / "Impostazioni di raggruppamento"). |
| `NavMenu_DuplicateDetector.Text` | Ricerca file duplicati | Rilevamento file duplicati | ja now uses the same term for the menu item and the window title (重複ファイル検出); the window is "Rilevamento file duplicati" with "Avvia rilevamento" / "Rilevamento in corso...", so the menu item that opens it should match. |
| ⚠ `FilterCreator_Location_ShortTitle` | Posizione | Coordinate | Same filter is titled "Filtro coordinate" and its options say "Con/Senza informazioni sulle coordinate" (ja uses 位置情報 throughout); the short title "Posizione" named it differently. SortItemKey_Location is also "Coordinate". |

</details>

<details><summary>不自然・直訳調の表現（13 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `TagManager_DropAsChild` | Rendi figlio di “{0}” | Imposta come figlio di “{0}” | Drag-and-drop caption; "Rendi figlio di" is a literal rendering. "Imposta come figlio di" is the usual UI phrasing (cf. "Imposta come predefinito"). |
| ⚠ `FileChangeSync_ApplyAllButton.Content` | Applica tutti i visualizzati | Applica tutte le modifiche visualizzate | "Applica tutti i visualizzati" uses a substantivised participle with no noun and reads ungrammatical. The rows are file changes; buttons are in a right-aligned horizontal StackPanel without fixed width. |
| ⚠ `FileChangeSync_DiscardAllButton.Content` | Ignora tutti i visualizzati | Ignora tutte le modifiche visualizzate | Same issue as the Apply-all button; keep the pair parallel. |
| ⚠ `Config_Thumbnail_Description` | Configura le dimensioni di creazione delle miniature e altre opzioni | Configura le dimensioni delle miniature generate e altre opzioni | "dimensioni di creazione" is a literal calque of 作成サイズ; Italian says the size of the generated thumbnails. |
| `FileChangeMonitor_ApplyError_Title` | Errore di applicazione della sincronizzazione | Errore di sincronizzazione | 'Errore di applicazione della sincronizzazione' is a wordy calque; dialog title should be short. |
| ⚠ `UpdateNotification_VersionTransitionFormat` | Corrente: v{0}  →  Più recente: v{1} | Attuale: v{0}  →  Più recente: v{1} | Bare label 'Corrente:' is a calque; 'Attuale:' is the natural label for the installed version. |
| `FilterCreator_Exists_Description` | Filtra in base all'esistenza del file effettivo su disco (collegamenti interrotti e così via). | Filtra in base all'effettiva presenza del file su disco (ad esempio, per trovare i collegamenti interrotti). | '(collegamenti interrotti e così via)' is a literal rendering of 'リンク切れ等'; reads unnaturally. |
| `Group_Resolution_8K` | 8K e oltre (4320p e oltre) | 8K (4320p e oltre) | 'e oltre' was repeated twice; keep the same pattern as the 4K group ('4K (2160p e oltre)'). |
| ⚠ `DuplicateDetector_HashType_Pre` | Primo 1 MB (veloce) | 1 MB iniziale (veloce) | 'Primo 1 MB' is a calque of 'first 1 MB' and ungrammatical in Italian. |
| `UiConfigPage_ShowFilterInToolbarDescription.Text` | Se disattivati, vengono visualizzati nel riquadro sinistro. Nella barra degli strumenti si sceglie dall'elenco aperto con il pulsante e i filtri applicati vengono mostrati come chip. | Se disattivati, vengono visualizzati nel riquadro sinistro. Nella barra degli strumenti i filtri si scelgono dall'elenco che si apre con il pulsante e quelli applicati vengono visualizzati come chip. | 'si sceglie dall'elenco aperto con il pulsante' has no object and reads awkwardly. |
| `WebViewerWindow_PinRequiredDescription.Text` | Se attivata, possono navigare solo i dispositivi che scansionano il codice QR o inseriscono il PIN dopo l’URL | Se attivata, possono sfogliare la raccolta solo i dispositivi che scansionano il codice QR o che immettono il PIN dopo aver aperto l'URL | 'navigare' means web surfing, not browsing the library; 'inseriscono il PIN dopo l'URL' is elliptical. Use 'immettere' and straight apostrophe. |
| `WebViewerWindow_CertificateMismatchNotice.Title` | Il certificato non copre l’indirizzo del codice QR | Il certificato non è valido per l'indirizzo del codice QR | 'non copre' is a calque of 'does not cover'; Italian says the certificate is not valid for an address. |
| `WebViewer_Error_PortUnavailable` | La porta {0} è in uso da un’altra app o è riservata da Windows. Specificare un altro numero di porta. | La porta {0} è usata da un'altra app o è riservata da Windows. Specificare un altro numero di porta. | 'è in uso da' is an awkward construction; straight apostrophe. |

</details>

<details><summary>大文字・小文字（1 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `TabViewModel_NewWindow` | nuova finestra | Nuova finestra | Standalone MenuFlyoutItem in the "Move tab to another window" submenu (MainWindow.xaml.cs:468); Italian menu items start with a capital letter (en source is also lowercase). |

</details>

<details><summary>記号・括弧・スペース（23 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `FilterCreator_Duration_Preset30mTo1h.Content` | 30 min-1 h | 30 min - 1 h | '30 min-1 h' glues two units with a hyphen and reads as 'min-1'; use spaced range dash like the file-size ranges. |
| `Group_Duration_30MinTo1Hour` | 30 min-1 h | 30 min - 1 h | Same as FilterCreator_Duration_Preset30mTo1h: spaced dash between different units. |
| `GroupManager_ListHint.Text` | Trascinare gli elementi o usare i pulsanti Sposta su e Sposta giù per cambiare l'ordine nell'elenco a discesa | Trascinare gli elementi o usare i pulsanti “Sposta su” e “Sposta giù” per cambiare l'ordine nell'elenco a discesa | Button names referenced in text are quoted with “…” per docs/localization.md (as in other Italian strings). |
| `WebViewerWeb_ImageLoadFailed` | Impossibile visualizzare l’immagine. | Impossibile visualizzare l'immagine. | Only the web-viewer strings use the typographic apostrophe ’; the other ~100 Italian strings use '. Unify. |
| `WebViewerWeb_RemoveFilter` | Rimuovi il filtro «{0}» | Rimuovi il filtro “{0}” | Italian uses “…” for values per docs/localization.md; «…» was used only here. |
| `WebViewerWindow_ServerSectionDescription.Text` | Il server continua a funzionare anche dopo la chiusura di questa finestra. Al primo avvio, Windows Firewall potrebbe chiedere l’autorizzazione. | Il server continua a funzionare anche dopo la chiusura di questa finestra. Al primo avvio, Windows Firewall potrebbe chiedere l'autorizzazione. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_StartOnLaunchLabel.Text` | Avvia all’apertura di MediaDeck | Avvia all'apertura di MediaDeck | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_PortDescription.Text` | Modificare questo valore se il server non si avvia perché un’altra app usa la porta (80, 443, 1024–65535) | Modificare questo valore se il server non si avvia perché un'altra app usa la porta (80, 443, 1024–65535) | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_HostNameVerified` | Il nome di dominio viene risolto nell’indirizzo IP di questo PC ({0}). | Il nome di dominio viene risolto nell'indirizzo IP di questo PC ({0}). | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_CertificateSectionDescription.Text` | Il certificato e la sua chiave privata vengono salvati nell’archivio certificati di Windows dell’utente corrente. | Il certificato e la sua chiave privata vengono salvati nell'archivio certificati di Windows dell'utente corrente. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_ConnectStoppedHint.Text` | Avviare il server per visualizzare qui il codice QR e l’URL per la connessione. | Avviare il server per visualizzare qui il codice QR e l'URL per la connessione. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_CertificateMismatchNotice.Message` | Il browser mostrerà un errore. Ricreare il certificato o cambiare l’indirizzo del codice QR. | Il browser mostrerà un errore. Ricreare il certificato o cambiare l'indirizzo del codice QR. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_QrCodeDescription.Text` | Se è richiesto un PIN, la scansione apre il visualizzatore con l’accesso già eseguito. Non mostrarlo ad altri. | Se è richiesto un PIN, la scansione apre il visualizzatore con l'accesso già eseguito. Non mostrarlo ad altri. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_QrCodeHostDescription.Text` | Se questo PC è connesso a più reti, scegliere l’indirizzo della stessa rete dello smartphone | Se questo PC è connesso a più reti, scegliere l'indirizzo della stessa rete dello smartphone | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewerWindow_RegenerateDescription.Text` | Tutti i dispositivi connessi verranno disconnessi. Il codice QR e il PIN vengono rigenerati anche a ogni riavvio dell’app. | Tutti i dispositivi connessi verranno disconnessi. Il codice QR e il PIN vengono rigenerati anche a ogni riavvio dell'app. | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `WebViewer_Error_CertificateStoreFailed` | Impossibile salvare il certificato nell’archivio certificati di Windows: {0} | Impossibile salvare il certificato nell'archivio certificati di Windows: {0} | Only web-viewer strings use the typographic apostrophe ’; all other Italian strings use the straight apostrophe '. Unify. |
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText` | Es.: 400MB, 1.5GB, 512KB | Es.: 400MB; 1,5GB; 512KB | Cross-half decision: DecimalSeparatorNormalizer accepts "1,5GB" in any region, so Italian examples use the decimal comma; list separator becomes ";" to avoid ambiguity. (Earlier A note that the parser only accepts a point was wrong.) |
| `PropertyComparisonDialog_Error_CannotParseFileSize` | Immettere una dimensione come “400MB” o “1.5GB” (senza unità si intendono byte). | Immettere una dimensione come “400MB” o “1,5GB” (senza unità si intendono byte). | Decimal comma, consistent with the placeholder (parser accepts it in any region). |
| `MetadataComparisonDialog_ExposureTimeValue.PlaceholderText` | Es.: 1/250, 0.5, 2 | Es.: 1/250; 0,5; 2 | Decimal comma (MetadataValueParser normalizes "0,5" via DecimalSeparatorNormalizer); ";" between examples so "0,5" is not read as two values. |
| `MetadataComparisonDialog_Error_CannotParseExposureTime` | Immettere un tempo di esposizione come “1/250”, “0.5” o “2”. | Immettere un tempo di esposizione come “1/250”, “0,5” o “2”. | Decimal comma, consistent with the placeholder. |
| `Viewer_ContextCreateNewAlbum` | Crea nuovo album | Crea nuovo album... | ja master now has "..." (opens the new-album dialog); matches AlbumRepository_ContextCreateAlbum "Crea nuovo album...". |
| `Viewer_ContextRenameFile` | Rinomina | Rinomina... | ja master now has "..." (opens the rename dialog); matches AlbumRepository_ContextRenameAlbum "Rinomina...". |
| `Viewer_ContextRecreateThumbnail` | Rigenera miniatura | Rigenera miniatura... | ja master now has "..." (opens the thumbnail picker window that needs further input). |

</details>

<details><summary>敬体・呼びかけの不統一（8 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `ScanConfigPage_TargetExtensionsDescription.Text` | Gestisci le estensioni dei file e i tipi di media da includere nell'analisi. | Consente di gestire le estensioni dei file e i tipi di media da includere nell'analisi. | "Gestisci" is an unambiguous tu-imperative; the rest of the UI uses infinitive/impersonal instructions and descriptive third-person page descriptions. |
| `WebViewerWeb_LoadFailed` | Impossibile caricare. Verifica che MediaDeck sia in esecuzione sul PC. | Impossibile caricare. Verificare che MediaDeck sia in esecuzione sul PC. | Web viewer used informal 'tu' imperative while the rest of the app uses infinitive for instructions (docs/localization.md). |
| `WebViewerWeb_LoginTitle` | Inserisci il PIN | Immettere il PIN | Informal 'Inserisci' → infinitive as in the rest of the app; 'immettere' is the MS term used in all other input prompts. |
| `WebViewerWeb_LoginDescription` | Inserisci il PIN a 6 cifre visualizzato nelle impostazioni di MediaDeck (Visualizzatore web) sul PC. | Immettere il PIN a 6 cifre visualizzato nelle impostazioni di MediaDeck (Visualizzatore web) sul PC. | Informal 'Inserisci' → infinitive; 'immettere' as in the other 29 Italian input prompts. |
| `WebViewerWeb_LoginLocked` | Troppi tentativi errati. Attendi circa un minuto e riprova. | Troppi tentativi errati. Attendere circa un minuto e riprovare. | Informal 'Attendi … riprova' → infinitive like 'Riprovare più tardi' elsewhere. |
| `WebViewerWeb_CopyExternalUrlManual` | Tieni premuto l’URL visualizzato per copiarlo | Tenere premuto l'URL visualizzato per copiarlo | Informal 'Tieni premuto' → infinitive; straight apostrophe as in the rest of the Italian strings. |
| `WebViewerWeb_UnsupportedVideo` | Questo formato video non può essere riprodotto nel browser. Scaricalo, oppure copia l’URL e aprilo in un lettore esterno come VLC. | Questo formato video non può essere riprodotto nel browser. Scaricarlo oppure copiare l'URL e aprirlo in un lettore esterno come VLC. | Informal imperatives → infinitive; straight apostrophe; no comma before 'oppure'. |
| `WebViewerWeb_UnsupportedFile` | Questo file non può essere visualizzato qui. Aprilo o scaricalo. | Questo file non può essere visualizzato qui. Aprirlo o scaricarlo. | Informal 'Aprilo o scaricalo' → infinitive. |

</details>

<details><summary>文法（4 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `ExecConfig_InternalDescription.Text` | Apre questa cartella nella visualizzazione raccolta di MediaDeck. | Apre questa cartella nella visualizzazione della raccolta di MediaDeck. | "visualizzazione raccolta" lacks the preposition; Italian needs "della raccolta". The same string under [UI] (second half) should get the identical fix. |
| `SortManager_PriorityHint.Text` | Applicati in ordine di priorità dall'alto verso il basso | I campi vengono applicati in ordine di priorità, dall'alto verso il basso | 'Applicati ...' had no subject (dangling participle); name the sort fields as elsewhere ('campo di ordinamento'). |
| `Duplicate_FileCountEachSuffix.Text` |  file · ciascuno  |  file · ciascuno di  | Rendered as '3 file · ciascuno 2 MB'; Italian needs 'ciascuno di 2 MB'. |
| `ExecConfig_InternalDescription.Text` (UI) | Apre questa cartella nella visualizzazione raccolta di MediaDeck. | Apre questa cartella nella visualizzazione della raccolta di MediaDeck. | Must be identical to the [Main] copy, which A already fixed ("visualizzazione raccolta" lacks the preposition). |

</details>

<details><summary>数・複数形（18 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| `MapViewer_SetLocationHereFormat` | Imposta qui la posizione dei {0} elementi selezionati | Imposta qui la posizione degli elementi selezionati ({0}) | Menu item is built with the selected count, which can be 1 (or 0 when disabled): "dei 1 elementi" is ungrammatical. Moving the number into parentheses reads correctly for any count. |
| `NavMenu_SyncNotification_ToolTipFormat` | Ci sono {0} modifiche ai file non elaborate. Fare clic per esaminarle. | Modifiche ai file non elaborate: {0}. Fare clic per esaminarle. | Count can be 1, giving "Ci sono 1 modifiche"; label: number form works for any count and matches the en structure. |
| ⚠ `Common_AndMoreCount` | e altri {0} | +{0} | Appended after list summary; 'e altri 1' is ungrammatical for the frequent count of 1. '+{0}' reads correctly for any number. |
| `StatusBar_LogErrors_ToolTipFormat` | Sono stati registrati {0} errori. Fare clic per aprire la console log | Errori registrati: {0}. Fare clic per aprire la console log | 'Sono stati registrati 1 errori' breaks for 1; label + colon form works for every count. |
| `MapViewer_LocationSetFormat` | Posizione impostata per {0} elementi | Elementi con posizione impostata: {0} | Notification after setting the location; the count is often 1 ("per 1 elementi"). Label: number form, as A did for MapViewer_SetLocationHereFormat. |
| `Details_TagToolTip_UsageCountFormat` | Utilizzo totale: {0} elementi | Utilizzo totale: {0} | Tag usage count is frequently 1 ("1 elementi"); the label already says what is counted (en/fr also have no noun). |
| `Viewer_RemainingCountFormat` | {0} rimanenti | Rimanenti: {0} | "{0} rimanenti" gives "1 rimanenti" when one item is left; label: number form works for any count. |
| `Viewer_LoadMoreSummaryWithRemainingFormat` | Visualizzati {0} di {1} ({2} rimanenti) | Visualizzati {0} di {1} (rimanenti: {2}) | "(1 rimanenti)" is ungrammatical; aligned with Viewer_RemainingCountFormat. |
| `Viewer_LoadMoreToolTipAllFormat` | Carica i {0} rimanenti | Carica i rimanenti ({0}) | "Carica i 1 rimanenti" breaks when one item is left; count in parentheses as in MapViewer_SetLocationHereFormat. |
| ⚠ `Pdf_PagesCountFormat` | {0} pagine | {0} pag. | Badge on PDF thumbnails; single-page PDFs are common and "1 pagine" is wrong. "pag." is the standard Italian abbreviation, valid for any number, and keeps the badge short. |
| `CloseWindowDialog_MessageFormat` | In questa finestra sono aperte {0} schede. Spostarle in un'altra finestra? In caso contrario, le schede verranno chiuse. | Schede aperte in questa finestra: {0}. Spostarle in un'altra finestra? In caso contrario, le schede verranno chiuse. | Dialog is shown whenever the window has at least one tab, so "sono aperte 1 schede" occurs; label: number form. |
| `TabViewModel_OtherTabsFormat` | {0} e altre {1} schede | {0} e altre schede ({1}) | Used when a window has 2+ tabs with {1} = tabs - 1, so "e altre 1 schede" occurs for two-tab windows; count moved into parentheses. |
| `FileRecycler_MovedToRecycleBin` | {0} file spostati nel Cestino | File spostati nel Cestino: {0} | Notification after recycling; count can be 1 ("1 file spostati"). Label: number form. |
| `FileRelocator_Moved` | {0} file spostati | File spostati: {0} | Count can be 1 ("1 file spostati"); label: number form. |
| `FileRelocator_MoveSkipped_Message` | {0} file non sono stati spostati perché nella destinazione esiste già un file con lo stesso nome o perché si trovano già nella destinazione. | File non spostati: {0}. Nella destinazione esiste già un file con lo stesso nome oppure i file si trovano già nella destinazione. | "1 file non sono stati spostati" breaks for one skipped file; label: number form followed by the reason. |
| `FileReanalyzer_PartialResult` | {0} file sono stati rielaborati, ma {1} file presentano ancora errori di lettura. | File rielaborati: {0}. File con errori di lettura ancora presenti: {1}. | Either count can be 1 ("1 file sono stati rielaborati", "1 file presentano"); label: number form for both. |
| `LogConsole_CopiedSelectedFormat` | {0} log selezionati copiati | Log selezionati copiati: {0} | Copying a single selected log is common ("1 log selezionati copiati"); label: number form. |
| `LogConsole_CopiedFilteredFormat` | {0} log copiati | Log copiati: {0} | Count can be 1 ("1 log copiati"); label: number form, parallel to LogConsole_CopiedSelectedFormat. |

</details>

<details><summary>はみ出しの恐れ（2 件）</summary>

| キー | 変更前 | 変更後 | 理由 |
|---|---|---|---|
| ⚠ `About_CheckForUpdates.Text` | Verifica disponibilità aggiornamenti | Verifica aggiornamenti | Two buttons share one horizontal row inside a MaxWidth=460 panel (AboutWindow.xaml); the long Windows Update wording plus the second button overflows. Short form is common in MS apps. |
| ⚠ `About_ViewUpdateDetails.Text` | Visualizza dettagli aggiornamento | Mostra dettagli | Same row as About_CheckForUpdates in a ~380 px area; 'Visualizza dettagli aggiornamento' is far longer than en. |

</details>

<details><summary>一括・横断で変更（省略記号の統一、フォルダ登録解除の文言、型名の除去、年月書式など 12 件）</summary>

| キー | 変更前 | 変更後 |
|---|---|---|
| `MetadataComparisonDialog_LoadingValues.Text` | Caricamento dei valori suggeriti… | Caricamento dei valori suggeriti... |
| `MetadataComparisonDialog_LoadingKeys.Text` | Caricamento dell'elenco delle chiavi… | Caricamento dell'elenco delle chiavi... |
| `FolderManager_DeleteConfirmation_PrimaryButton` | （新規キー） | Rimuovi |
| `PropertyComparisonDialog_Error_CannotParseValue` | Impossibile interpretare il valore come {0}. | Impossibile interpretare il valore. Verificare il formato. |
| `Group_Date_YearMonthFormat` | {1}/{0} | {1:D2}/{0} |
| `Viewer_SearchingTitle.Text` | Ricerca in corso… | Ricerca in corso... |
| `StatusBar_Searching` | Ricerca in corso… | Ricerca in corso... |
| `StatusBar_SearchingItemCountFormat` | {0} elementi (ricerca in corso…) | {0} elementi (ricerca in corso...) |
| `Duplicate_Detecting.Text` | Rilevamento in corso… | Rilevamento in corso... |
| `WebViewerWeb_Loading` | Caricamento… | Caricamento... |
| `WebViewerWindow_ImportCertificateButton.Content` | Importa… | Importa... |
| `WebViewer_Status_Starting` | Avvio in corso… | Avvio in corso... |

</details>

<details><summary>見つけたが変えなかったもの（21 件）</summary>

| キー | 問題 | 変えなかった理由 |
|---|---|---|
| `PropertyComparisonDialog_FileSizeValue.PlaceholderText / PropertyComparisonDialog_DurationValue / MetadataComparisonDialog_ExposureTimeValue (and their error messages)` | Examples use a decimal point ("1.5GB", "0.5") instead of the Italian decimal comma. | The parsers use CultureInfo.InvariantCulture (MediaItemPropertyCatalog.cs, MetadataComparisonDialogViewModel.cs), so "1,5" would be rejected; the examples must match what the code accepts. Needs a code change first. |
| `Viewer_DropToRegister_Caption, Viewer_AddFolderDialog_*, ExecConfig_InternalDescription` | "library" is rendered as "raccolta" in this half but as "libreria" in WebViewerWindow_Notice.Message and WebViewerWindow_NoPinNotice.Message (second half). | Kept "raccolta" (Microsoft term, majority in the language); the second-half strings should be aligned to "raccolta" by that reviewer. |
| `NavMenu_DuplicateDetector.Text vs DuplicateDetector_WindowTitle` | Menu item "Ricerca file duplicati" opens a window titled "Rilevamento file duplicati". | The Japanese and English sources differ in the same way (検索/検出, Finder/Detector); unify in the source first if desired. |
| `ExecutionConfigPage_Name` | "Programmi associati" differs from the visible page name "Programmi esterni" (Config_Execution_Name). | Key is not referenced anywhere in code/XAML; ja also differs (実行プログラム). Left as is. |
| `Details_MultipleValues.Text` | "(Più valori)" — Windows Explorer may use "(valori multipli)". | Not certain of the exact Windows Italian string; current text is correct and clear. Needs native/real-device check. |
| `(apostrophes)` | This half uses the ASCII apostrophe throughout; the WebViewer strings in the second half use the typographic ’. | ASCII is the majority (about 96 vs 20) and the doc defines no rule for Italian; the second half should be aligned to ASCII, or a rule added to the doc. |
| `Statistics_CleanupHeader.Text` | "Stato di organizzazione" is a little literal for a card that lists untagged/unrated/missing counts. | Understandable and not wrong; left to avoid taste-only change. |
| `Group_Date_YearMonthFormat` | '{1}/{0}' renders e.g. '3/2024'; Italian convention is a zero-padded month ('03/2024') or the month name ('marzo 2024'). | '{1:D2}/{0}' would be ideal but RepositoryConsistencyTests compares the full placeholder text with ja ('{1}'), so it needs either a test/code change (pass a pre-formatted month or a DateTime) or a project decision. |
| `Viewer_ShortcutDeleteKey` | Italian keyboards label this key 'Canc', and Italian Windows menus show 'Canc' next to Elimina. | docs/localization.md says key names are not translated; other Latin languages keep 'Delete' too. Needs a project-wide decision (de would need 'Entf'). Note it-IT already localizes 'Maiusc'. |
| `FilterCreator_Resolution_PresetLabel.Text / FilterCreator_Duration_PresetLabel.Text` | 'Set di impostazioni:' is the MS glossary term for 'preset' but sounds heavy as a label in front of quick-pick chips like '1080p' or '< 1 min'. | Acceptable Microsoft term; an alternative like 'Valori rapidi:' is a matter of taste. Left as is. |
| `StatusBar_ItemCountFormat / StatusBar_PartialItemCountFormat / LogConsole_CountFormat / DuplicateDetector_SummaryFormat / FilesManager_RemovedMultiple etc.` | Fixed plural ('{0} elementi', '{0} gruppi') reads '1 elementi' for a count of 1. | docs/localization.md explicitly accepts fixed plurals for Italian; the app has no plural mechanism. Only rewrote strings where a natural count-neutral form existed (Common_AndMoreCount, StatusBar_LogErrors_ToolTipFormat). |
| `Viewer_ContextReanalyze / Details_ReadError_Reanalyze.Content / FileReanalyzer_*` | 'Rielabora' (reprocess) for 再解析 (reanalyze) is a looser rendering; 'Rianalizza' would be more literal. | 'Analizza' is already used for スキャン (scan), so 'Rielabora' avoids confusing reanalyze with rescan. Acceptable; left consistent. |
| `Viewer_ContextMoveFile and other '...' items` | Italian strings mix '...' (31) and '…' (9). | Mirrors the Japanese source, which mixes both; brief says keep consistent with source usage. |
| `FileChangeMonitor_BufferOverflow_Message` | 'non è riuscito a tenere il passo' is slightly colloquial. | Idiomatic and understandable; not wrong enough to change. |
| `Slideshow_PauseButton / Slideshow_ResumeButton (A half)` | '(Space)' is left in English while it-IT localizes 'Maiusc'; Italian key label would be 'Spazio'. | Outside this file (A half); the doc says shortcut notation like '(Space)' is kept half-width. Flag for the A-half reviewer / project decision. |
| `StatusBar_ItemCountFormat / StatusBar_PartialItemCountFormat / StatusBar_SearchingItemCountFormat / BulkThumbnailRegeneration_ItemCountFormat / WebViewerWeb_ResultCountFormat / LogConsole_CountFormat / DuplicateDetector_SummaryFormat / Statistics_Summary / Details_TagToolTip_AssignedCountFormat` | Bare count + plural noun reads "1 elementi" for a count of 1. | Compact status/count labels where docs/localization.md explicitly allows fixed plurals for Italian; rewriting them all into "Elementi: {0}" would lengthen status bars for little gain. Fixed only full messages with plural verbs/participles. |
| `FolderManager_ScanCompleteSuffix / FolderManager_ItemCountSuffix / FileChangeSync_ShowingSuffix / ThumbnailPicker_ItemCountSuffix / Duplicate_FileCountSuffix` | Suffix after a number in a separate Run/TextBlock ("elementi") is plural for 1. | Number and suffix are separate controls; Italian fixed plural is allowed by the doc, and there is no neutral Italian counter word. |
| `FileRecycler_MoveFailed_Message / FileRelocator_MoveFailed_Message` | "Verificare che non siano aperti" is plural when the count is 1. | "Impossibile spostare 1 file" itself is correct and the follow-up sentence is a generic instruction; acceptable. |
| `Statistics_NoTakenTime vs Group_TakenTime_None` | Same ja (撮影日時なし) rendered "Senza data di acquisizione" and "Nessuna data di acquisizione". | Each matches its own list: statistics rows use "Senza tag" / "Senza classificazione", group headers use "Nessuna estensione" / "Nessuna cartella" (B aligned the latter). |
| `Group_Date_YearMonthFormat` | Month not zero-padded. | Handled separately (CI test change), per reconcile brief. |
| `Viewer_ContextRecreateThumbnail (en)` | en-B dropped the ellipsis that ja-B added. | Outside Italian; Italian follows the ja master. Flag for the en reconciler. |

</details>
