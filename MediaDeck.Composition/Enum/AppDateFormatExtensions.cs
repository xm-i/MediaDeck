namespace MediaDeck.Composition.Enum;

/// <summary>
/// <see cref="AppDateFormat"/> の拡張メソッド。
/// </summary>
public static class AppDateFormatExtensions {
	/// <summary>
	/// 日付の形式を、.NET の短い日付の書式（<c>yyyy/MM/dd</c> など）にします。
	/// </summary>
	/// <param name="format">日付の形式。</param>
	/// <returns>短い日付の書式。表示言語と地域設定に合わせる場合と、設定ファイルに未知の値がある場合は <see langword="null"/>。</returns>
	public static string? ToShortDatePattern(this AppDateFormat format) {
		return format switch {
			AppDateFormat.YearMonthDaySlash => "yyyy/MM/dd",
			AppDateFormat.YearMonthDayHyphen => "yyyy-MM-dd",
			AppDateFormat.YearMonthDayDot => "yyyy.MM.dd",
			AppDateFormat.DayMonthYearSlash => "dd/MM/yyyy",
			AppDateFormat.DayMonthYearHyphen => "dd-MM-yyyy",
			AppDateFormat.DayMonthYearDot => "dd.MM.yyyy",
			AppDateFormat.MonthDayYearSlash => "MM/dd/yyyy",
			_ => null,
		};
	}
}