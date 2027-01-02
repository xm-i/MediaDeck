using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// <see cref="CalendarLayoutBuilder"/> のテスト。
/// </summary>
public class CalendarLayoutBuilderTests {
	private static readonly DateOnly Today = new(2026, 11, 16);

	private readonly MediaCalendar _calendar = new([
		new CalendarDayCount(new DateOnly(2026, 11, 1), 1, 1),
		new CalendarDayCount(new DateOnly(2026, 11, 16), 1234, 2),
		new CalendarDayCount(new DateOnly(2026, 3, 1), 5, 3),
		new CalendarDayCount(new DateOnly(2025, 12, 31), 6, 4),
	], 0);

	/// <summary>
	/// 週の始まりの曜日に合わせて、月の前後を空きマスで埋めることを検証します。
	/// 1 日が週の始まりと重なって空きのない月、うるう年でない 2 月（4 週ちょうど）、6 週にまたがる月を含みます。
	/// </summary>
	[Theory]
	[InlineData(2026, 11, DayOfWeek.Sunday, 0, 35)]
	[InlineData(2026, 11, DayOfWeek.Monday, 6, 42)]
	[InlineData(2026, 2, DayOfWeek.Sunday, 0, 28)]
	[InlineData(2026, 8, DayOfWeek.Sunday, 6, 42)]
	[InlineData(9999, 12, DayOfWeek.Sunday, 3, 35)]
	public void BuildMonth_FillsWeeksWithBlankCells(int year, int month, DayOfWeek firstDayOfWeek, int blanksBefore, int cellCount) {
		using var _ = new TestCultureScope("ja-JP");
		var cells = CreateBuilder(firstDayOfWeek).BuildMonth(this._calendar, new DateOnly(year, month, 1), Today, _ => null);

		cells.Count.ShouldBe(cellCount);
		cells.TakeWhile(x => !x.IsInMonth).Count().ShouldBe(blanksBefore);
		cells.Where(x => x.IsInMonth).Select(x => x.Date).ShouldBe(
			Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(x => (DateOnly?)new DateOnly(year, month, x)));
		// 等しいマスがあると、読み上げソフトなどが画面の部品をたどるときに画面が固まる
		cells.ShouldBeUnique();
	}

	/// <summary>
	/// 件数・サムネイル・今日の印が、その日のマスに入ることを検証します。
	/// </summary>
	[Fact]
	public void BuildMonth_SetsCountThumbnailAndToday() {
		using var _ = new TestCultureScope("ja-JP");
		var cells = CreateBuilder(DayOfWeek.Sunday).BuildMonth(this._calendar, new DateOnly(2026, 11, 1), Today, id => new CalendarDayThumbnail($"file:///{id}.webp", MediaType.Image, 32, 16));

		var first = cells[0];
		first.DayText.ShouldBe("1");
		first.Count.ShouldBe(1);
		first.Thumbnail.ShouldBe(new CalendarDayThumbnail("file:///1.webp", MediaType.Image, 32, 16));
		first.HasItemsAndIsNotToday.ShouldBeTrue();

		var empty = cells[1];
		empty.HasItems.ShouldBeFalse();
		empty.Thumbnail.ShouldBeNull();
		empty.HasItemsAndIsNotToday.ShouldBeFalse();

		var today = cells.Where(x => x.IsToday).ShouldHaveSingleItem();
		today.Date.ShouldBe(Today);
		today.HasItems.ShouldBeTrue();
		today.HasItemsAndIsNotToday.ShouldBeFalse();
		today.AccessibleName.ShouldStartWith("2026年11月16日");
	}

	/// <summary>
	/// 狭いマスに出す短い件数が、1,000 件以上のときだけ「1.2K」のような書き方になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(14, "14", "14")]
	[InlineData(999, "999", "999")]
	[InlineData(1000, "1,000", "1K")]
	[InlineData(1999, "1,999", "1.9K")]
	[InlineData(9999, "9,999", "9.9K")]
	[InlineData(20345, "20,345", "20K")]
	[InlineData(999999, "999,999", "999K")]
	[InlineData(1500000, "1,500,000", "1.5M")]
	[InlineData(int.MaxValue, "2,147,483,647", "2147M")]
	public void BuildMonth_SetsShorterCountTexts(int count, string expectedNumber, string expectedShort) {
		using var _ = new TestCultureScope("ja-JP");
		var calendar = new MediaCalendar([new CalendarDayCount(new DateOnly(2026, 11, 1), count, 1)], 0);

		var cell = CreateBuilder(DayOfWeek.Sunday).BuildMonth(calendar, new DateOnly(2026, 11, 1), Today, _ => null)[0];

		cell.Count.ShouldBe(count);
		cell.CountNumberText.ShouldBe(expectedNumber);
		cell.ShortCountText.ShouldBe(expectedShort);
	}

	/// <summary>
	/// 年表示の 12 か月分のカードに、月の件数と、日ごとの件数の段階が入ることを検証します。
	/// </summary>
	[Fact]
	public void BuildYear_CreatesCardForEachMonth() {
		var cards = CreateBuilder(DayOfWeek.Sunday).BuildYear(this._calendar, 2026);

		cards.Select(x => x.Month).ShouldBe(Enumerable.Range(1, 12).Select(x => new DateOnly(2026, x, 1)));
		var november = cards[10];
		november.CountText.ShouldNotBeEmpty();
		november.DayLevels.Count.ShouldBe(35);
		november.DayLevels[0].ShouldBe(1);
		november.DayLevels[1].ShouldBe(0);
		november.DayLevels[15].ShouldBe(4);
		november.DayLevels[30].ShouldBeNull();
		cards[0].CountText.ShouldBeEmpty();
	}

	/// <summary>
	/// 件数の段階の境界を検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0)]
	[InlineData(1, 1)]
	[InlineData(9, 1)]
	[InlineData(10, 2)]
	[InlineData(49, 2)]
	[InlineData(50, 3)]
	[InlineData(99, 3)]
	[InlineData(100, 4)]
	public void GetLevel_ChangesAtBoundaries(int count, int expected) {
		CalendarLayoutBuilder.GetLevel(count).ShouldBe(expected);
	}

	/// <summary>
	/// 凡例の件数の範囲が、段階の境界と一致することを検証します。
	/// </summary>
	[Fact]
	public void BuildLegend_ShowsRangeOfEachLevel() {
		var legend = CalendarLayoutBuilder.BuildLegend();

		legend.Select(x => x.Level).ShouldBe([0, 1, 2, 3, 4]);
		legend.Select(x => x.Text).ShouldBe(["0", "1–9", "10–49", "50–99", "100+"]);
	}

	/// <summary>
	/// 年月の一覧で、年と月を古い順に並べ、月は表示中の年だけに並べることを検証します。
	/// </summary>
	[Fact]
	public void BuildIndex_ExpandsOnlyDisplayedYear() {
		var builder = CreateBuilder(DayOfWeek.Sunday);

		builder.BuildIndex(this._calendar, 2026).Select(x => x.Period).ShouldBe([
			new CalendarPeriod(2025), new CalendarPeriod(2026), new CalendarPeriod(2026, 3), new CalendarPeriod(2026, 11)]);
		builder.BuildIndex(this._calendar, 2025).Select(x => x.Period).ShouldBe([
			new CalendarPeriod(2025), new CalendarPeriod(2025, 12), new CalendarPeriod(2026)]);
		builder.BuildIndex(this._calendar, 2024).Select(x => x.Period).ShouldBe([new CalendarPeriod(2025), new CalendarPeriod(2026)]);
	}

	/// <summary>
	/// 曜日の名前が、週の始まりの曜日から並ぶことを検証します。
	/// </summary>
	[Fact]
	public void BuildWeekdayNames_StartsFromFirstDayOfWeek() {
		using var _ = new TestCultureScope("ja-JP");

		CreateBuilder(DayOfWeek.Sunday).BuildWeekdayNames().ShouldBe(["日", "月", "火", "水", "木", "金", "土"]);
		CreateBuilder(DayOfWeek.Monday).BuildWeekdayNames().ShouldBe(["月", "火", "水", "木", "金", "土", "日"]);
	}

	/// <summary>
	/// テスト対象を作ります。
	/// </summary>
	private static CalendarLayoutBuilder CreateBuilder(DayOfWeek firstDayOfWeek) {
		return new CalendarLayoutBuilder(new StubStringProvider(), firstDayOfWeek);
	}
}