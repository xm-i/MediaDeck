namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// プロパティ検索条件の入力・表示形式を表す列挙型。
/// </summary>
public enum MediaItemPropertyInputKind {
	/// <summary>
	/// 自由文字列
	/// </summary>
	Text,

	/// <summary>
	/// 数値
	/// </summary>
	Number,

	/// <summary>
	/// 日時
	/// </summary>
	DateTime,

	/// <summary>
	/// 列挙値
	/// </summary>
	Enum,

	/// <summary>
	/// はい・いいえ
	/// </summary>
	Boolean,

	/// <summary>
	/// 単位付きファイルサイズ
	/// </summary>
	FileSize,

	/// <summary>
	/// 再生時間
	/// </summary>
	Duration,
}