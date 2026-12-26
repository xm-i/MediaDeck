using MediaDeck.Core.Models.Files.Calendar;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Calendar;

/// <summary>
/// <see cref="MediaCalendar"/> のテスト。
/// </summary>
public class MediaCalendarTests {
	private readonly MediaCalendar _calendar = new([
		new CalendarDayCount(new DateOnly(2026, 11, 15), 3, 1),
		new CalendarDayCount(new DateOnly(2026, 11, 16), 4, 2),
		new CalendarDayCount(new DateOnly(2026, 1, 1), 5, 3),
		new CalendarDayCount(new DateOnly(2024, 7, 7), 6, 4),
	], 7);

	/// <summary>
	/// 日・月・年の件数を、日ごとの件数から求められることを検証します。
	/// </summary>
	[Fact]
	public void GetCount_SumsDaysOfPeriod() {
		this._calendar.GetCount(new CalendarPeriod(2026, 11, 15)).ShouldBe(3);
		this._calendar.GetCount(new CalendarPeriod(2026, 11)).ShouldBe(7);
		this._calendar.GetCount(new CalendarPeriod(2026)).ShouldBe(12);
		this._calendar.GetCount(new CalendarPeriod(2025)).ShouldBe(0);
		this._calendar.GetCount(new CalendarPeriod(2026, 11, 1)).ShouldBe(0);
		this._calendar.DatedCount.ShouldBe(18);
		this._calendar.UndatedCount.ShouldBe(7);
	}

	/// <summary>
	/// ファイルのある年と月だけを、新しい順に返すことを検証します。
	/// </summary>
	[Fact]
	public void YearsAndMonths_AreNewestFirst() {
		this._calendar.Years.ShouldBe([new CalendarPeriodCount(new CalendarPeriod(2026), 12), new CalendarPeriodCount(new CalendarPeriod(2024), 6)]);
		this._calendar.GetMonths(2026).ShouldBe([new CalendarPeriodCount(new CalendarPeriod(2026, 11), 7), new CalendarPeriodCount(new CalendarPeriod(2026, 1), 5)]);
		this._calendar.GetMonths(2025).ShouldBeEmpty();
	}

	/// <summary>
	/// 最も近い月を探し、前後に同じだけ離れていれば新しいほうを選ぶことを検証します。
	/// </summary>
	[Theory]
	[InlineData(2026, 12, 2026, 11)]
	[InlineData(2026, 6, 2026, 11)]
	[InlineData(2026, 5, 2026, 1)]
	[InlineData(2025, 4, 2026, 1)]
	[InlineData(2000, 1, 2024, 7)]
	[InlineData(2024, 7, 2024, 7)]
	public void FindNearestMonth_PrefersNewerOnTie(int year, int month, int expectedYear, int expectedMonth) {
		this._calendar.FindNearestMonth(new DateOnly(year, month, 1)).ShouldBe(new DateOnly(expectedYear, expectedMonth, 1));
	}

	/// <summary>
	/// 日付のあるファイルが 1 件もなければ、近い月は見つからないことを検証します。
	/// </summary>
	[Fact]
	public void FindNearestMonth_ReturnsNullWhenNoDatedItems() {
		new MediaCalendar([], 3).FindNearestMonth(new DateOnly(2026, 1, 1)).ShouldBeNull();
	}
}