namespace MediaDeck.ViewModels.Preferences;

/// <summary>
/// 設定ウィンドウに表示するカテゴリの種別。
/// </summary>
public enum ConfigPageKind {
	/// <summary>
	/// 環境（外観・アプリデータ・アップデート）
	/// </summary>
	Environment,

	/// <summary>
	/// UI
	/// </summary>
	Ui,

	/// <summary>
	/// 表示する項目
	/// </summary>
	DisplayItems,

	/// <summary>
	/// 言語
	/// </summary>
	Language,

	/// <summary>
	/// スキャン
	/// </summary>
	Scan,

	/// <summary>
	/// サムネイル
	/// </summary>
	Thumbnail,

	/// <summary>
	/// 検索
	/// </summary>
	Search,

	/// <summary>
	/// 外部プログラム
	/// </summary>
	Execution,

	/// <summary>
	/// フォルダ（FFmpeg など）
	/// </summary>
	Folder,
}