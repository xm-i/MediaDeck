namespace MediaDeck.Composition.Enum;

/// <summary>
/// 詳細ペインの日時項目から検索するときの粒度。設定ファイルには番号で保存する。
/// </summary>
public enum DetailDateSearchPrecision {
	/// <summary>
	/// 同じ日（既定値）。
	/// </summary>
	Day = 0,

	/// <summary>
	/// 同じ年。
	/// </summary>
	Year = 1,

	/// <summary>
	/// 同じ年月。
	/// </summary>
	Month = 2,

	/// <summary>
	/// 同じ時間帯（1 時間単位）。
	/// </summary>
	Hour = 3,

	/// <summary>
	/// 同じ分（1 分単位）。
	/// </summary>
	Minute = 4,

	/// <summary>
	/// 同じ秒（1 秒単位）。
	/// </summary>
	Second = 5,
}