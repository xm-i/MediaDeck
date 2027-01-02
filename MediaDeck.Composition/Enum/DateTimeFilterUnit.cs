namespace MediaDeck.Composition.Enum;

/// <summary>
/// 日時のフィルターで、今日からの長さを数える単位。フィルターの設定に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum DateTimeFilterUnit {
	/// <summary>
	/// 日
	/// </summary>
	Day = 0,

	/// <summary>
	/// 週
	/// </summary>
	Week = 1,

	/// <summary>
	/// か月
	/// </summary>
	Month = 2,

	/// <summary>
	/// 年
	/// </summary>
	Year = 3
}