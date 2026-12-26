namespace MediaDeck.Composition.Enum;

/// <summary>
/// 日付の形式の設定。名前は、年・月・日の順と区切りの記号を表す。
/// </summary>
public enum AppDateFormat {
	/// <summary>
	/// 表示言語と Windows の地域設定に合わせる
	/// </summary>
	Default = 0,

	/// <summary>
	/// 2026/12/31
	/// </summary>
	YearMonthDaySlash = 1,

	/// <summary>
	/// 2026-12-31
	/// </summary>
	YearMonthDayHyphen = 2,

	/// <summary>
	/// 2026.12.31
	/// </summary>
	YearMonthDayDot = 3,

	/// <summary>
	/// 31/12/2026
	/// </summary>
	DayMonthYearSlash = 4,

	/// <summary>
	/// 31-12-2026
	/// </summary>
	DayMonthYearHyphen = 5,

	/// <summary>
	/// 31.12.2026
	/// </summary>
	DayMonthYearDot = 6,

	/// <summary>
	/// 12/31/2026
	/// </summary>
	MonthDayYearSlash = 7
}