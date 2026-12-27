using System.Globalization;
using MediaDeck.Core.Models.Files.Calendar;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Calendar;

/// <summary>
/// <see cref="CalendarPeriod"/> と <see cref="CalendarPeriodFormatter"/> のテスト。
/// </summary>
public class CalendarPeriodTests {
	/// <summary>
	/// 年・月・日の範囲が、終わりを含まない範囲になることを検証します（うるう年、年の終わり、<see cref="DateTime"/> で表せる最後の年を含む）。
	/// </summary>
	[Theory]
	[InlineData(2026, null, null, "2026-01-01", "2027-01-01")]
	[InlineData(2026, 12, null, "2026-12-01", "2027-01-01")]
	[InlineData(2024, 2, 29, "2024-02-29", "2024-03-01")]
	[InlineData(2026, 12, 31, "2026-12-31", "2027-01-01")]
	[InlineData(1, null, null, "0001-01-01", "0002-01-01")]
	public void TryGetRange_ReturnsHalfOpenRange(int year, int? month, int? day, string start, string end) {
		new CalendarPeriod(year, month, day).TryGetRange(out var actualStart, out var actualEnd).ShouldBeTrue();

		actualStart.ShouldBe(DateTime.Parse(start, CultureInfo.InvariantCulture));
		actualEnd.ShouldBe(DateTime.Parse(end, CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// 翌日や翌年を表せない最後の年でも、例外にならずに範囲を返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(9999, null, null)]
	[InlineData(9999, 12, null)]
	[InlineData(9999, 12, 31)]
	public void TryGetRange_EndsAtMaxValueInLastYear(int year, int? month, int? day) {
		new CalendarPeriod(year, month, day).TryGetRange(out _, out var end).ShouldBeTrue();

		end.ShouldBe(DateTime.MaxValue);
	}

	/// <summary>
	/// 保存された値が壊れているなど、実在しない期間では範囲を返さず、表示も空になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, null, null)]
	[InlineData(10000, null, null)]
	[InlineData(2026, 0, null)]
	[InlineData(2026, 13, null)]
	[InlineData(2026, 2, 29)]
	[InlineData(2026, 2, 0)]
	[InlineData(2026, null, 5)]
	public void TryGetRange_RejectsNonexistentPeriod(int year, int? month, int? day) {
		var period = new CalendarPeriod(year, month, day);

		period.TryGetRange(out _, out _).ShouldBeFalse();
		CalendarPeriodFormatter.Format(period, new StubStringProvider()).ShouldBeEmpty();
	}

	/// <summary>
	/// 期間を表示言語の書式にすることを検証します。
	/// </summary>
	[Theory]
	[InlineData("ja-JP", "2026年11月", "2026/11/15", "11月", "11月15日")]
	[InlineData("en-US", "November 2026", "11/15/2026", "Nov", "November 15")]
	[InlineData("de-DE", "November 2026", "15.11.2026", "Nov", "15. November")]
	public void Format_UsesCurrentCulture(string culture, string month, string day, string monthName, string monthDay) {
		using var _ = new TestCultureScope(culture);
		var date = new DateOnly(2026, 11, 15);
		var strings = new StubStringProvider();

		CalendarPeriodFormatter.Format(CalendarPeriod.MonthOf(date), strings).ShouldBe(month);
		CalendarPeriodFormatter.Format(CalendarPeriod.DayOf(date), strings).ShouldBe(day);
		CalendarPeriodFormatter.Format(CalendarPeriod.YearOf(date), strings).ShouldBe("Calendar_YearFormat");
		CalendarPeriodFormatter.FormatMonthName(11).ShouldBe(monthName);
		CalendarPeriodFormatter.FormatMonthDay(date).ShouldBe(monthDay);
	}
}