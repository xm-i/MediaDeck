using System.Globalization;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// カレンダーの期間を、表示言語の書式の文字列にするクラス。
/// </summary>
public static class CalendarPeriodFormatter {
	/// <summary>
	/// 期間を表示用の文字列にします（年は「2026年」、月は「2026年11月」、日は「2026/11/15」のような書式）。
	/// </summary>
	/// <param name="period">期間。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示用の文字列。実在しない期間の場合は空文字。</returns>
	public static string Format(CalendarPeriod period, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(stringProvider);
		if (!period.TryGetRange(out var start, out _)) {
			return string.Empty;
		}
		return period switch {
			{ Day: not null } => start.ToString("d", CultureInfo.CurrentCulture),
			{ Month: not null } => start.ToString("Y", CultureInfo.CurrentCulture),
			_ => stringProvider.GetString("Calendar_YearFormat", start.Year),
		};
	}

	/// <summary>
	/// 月の名前だけを、月表示の目次や年表示の見出しに使う文字列にします（「11月」「Nov」など）。
	/// </summary>
	/// <param name="month">月（1～12）。</param>
	/// <returns>表示用の文字列。</returns>
	public static string FormatMonthName(int month) {
		return CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month);
	}

	/// <summary>
	/// 日を、年を省いた「11月15日」のような文字列にします。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>表示用の文字列。</returns>
	public static string FormatMonthDay(DateOnly date) {
		return date.ToString("M", CultureInfo.CurrentCulture);
	}
}