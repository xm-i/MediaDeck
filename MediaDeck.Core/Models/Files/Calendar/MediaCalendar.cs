namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// 検索結果を日ごとに数えた結果。日・月・年の件数を引けます。
/// </summary>
public sealed class MediaCalendar {
	private readonly Dictionary<DateOnly, CalendarDayCount> _days;
	private readonly IReadOnlyDictionary<CalendarPeriod, int> _periodCounts;
	private readonly Dictionary<int, CalendarPeriodCount[]> _months;

	/// <summary>
	/// 1 つのファイルが 1 つの日にだけ現れる場合の、<see cref="MediaCalendar"/> クラスの新しいインスタンスを初期化します。月と年の件数は日の件数の合計です。
	/// </summary>
	/// <param name="days">日ごとの件数。同じ日が 2 回以上現れてはいけません。</param>
	/// <param name="undatedCount">日付のないファイルの件数。</param>
	public MediaCalendar(IReadOnlyCollection<CalendarDayCount> days, int undatedCount)
		: this(days, SumByPeriod(days), days.Sum(x => x.Count), undatedCount) {
	}

	/// <summary>
	/// 1 つのファイルが複数の日に現れる場合の、<see cref="MediaCalendar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="days">日ごとの件数。同じ日が 2 回以上現れてはいけません。</param>
	/// <param name="periodCounts">月と年ごとの件数。</param>
	/// <param name="datedCount">日付のあるファイルの件数。</param>
	/// <param name="undatedCount">日付のないファイルの件数。</param>
	public MediaCalendar(IEnumerable<CalendarDayCount> days, IReadOnlyDictionary<CalendarPeriod, int> periodCounts, int datedCount, int undatedCount) {
		ArgumentNullException.ThrowIfNull(days);
		ArgumentNullException.ThrowIfNull(periodCounts);
		this._days = days.ToDictionary(x => x.Date);
		this._periodCounts = periodCounts;
		this.DatedCount = datedCount;
		this.UndatedCount = undatedCount;
		this.Years = this._periodCounts
			.Where(x => x.Key.Month is null)
			.OrderByDescending(x => x.Key.Year)
			.Select(x => new CalendarPeriodCount(x.Key, x.Value))
			.ToArray();
		this._months = this._periodCounts
			.Where(x => x.Key.Month is not null)
			.GroupBy(x => x.Key.Year)
			.ToDictionary(
				g => g.Key,
				g => g.OrderByDescending(x => x.Key.Month).Select(x => new CalendarPeriodCount(x.Key, x.Value)).ToArray());
	}

	/// <summary>
	/// 1 件もない集計結果を取得します。
	/// </summary>
	public static MediaCalendar Empty {
		get;
	} = new([], 0);

	/// <summary>
	/// 日付のあるファイルの件数を取得します。
	/// </summary>
	public int DatedCount {
		get;
	}

	/// <summary>
	/// 日付のないファイルの件数を取得します。
	/// </summary>
	public int UndatedCount {
		get;
	}

	/// <summary>
	/// ファイルのある年と件数を、新しい順に取得します。
	/// </summary>
	public IReadOnlyList<CalendarPeriodCount> Years {
		get;
	}

	/// <summary>
	/// 指定した年の、ファイルのある月と件数を、新しい順に取得します。
	/// </summary>
	/// <param name="year">年。</param>
	/// <returns>月と件数。</returns>
	public IReadOnlyList<CalendarPeriodCount> GetMonths(int year) {
		return this._months.TryGetValue(year, out var months) ? months : [];
	}

	/// <summary>
	/// 指定した日の件数を取得します。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>件数。1 件もない日は <c>null</c>。</returns>
	public CalendarDayCount? GetDay(DateOnly date) {
		return this._days.GetValueOrDefault(date);
	}

	/// <summary>
	/// 指定した期間の件数を取得します。
	/// </summary>
	/// <param name="period">期間。</param>
	/// <returns>件数。</returns>
	public int GetCount(CalendarPeriod period) {
		return period is { Month: { } month, Day: { } day }
			? this.GetDay(new DateOnly(period.Year, month, day))?.Count ?? 0
			: this._periodCounts.GetValueOrDefault(period);
	}

	/// <summary>
	/// 指定した月から最も近い、ファイルのある月を探します。前後に同じだけ離れている場合は新しいほうを選びます。
	/// </summary>
	/// <param name="month">探す基準の月（その月の 1 日）。</param>
	/// <returns>見つかった月の 1 日。日付のあるファイルが 1 件もない場合は <c>null</c>。</returns>
	public DateOnly? FindNearestMonth(DateOnly month) {
		var target = GetMonthNumber(month.Year, month.Month);
		return this._months.Values
			.SelectMany(x => x)
			.Select(x => new DateOnly(x.Period.Year, x.Period.Month ?? 1, 1))
			.OrderBy(x => Math.Abs(GetMonthNumber(x.Year, x.Month) - target))
			.ThenByDescending(x => x)
			.Select(x => (DateOnly?)x)
			.FirstOrDefault();
	}

	/// <summary>
	/// 日の件数を、月と年ごとに合計します。
	/// </summary>
	/// <param name="days">日ごとの件数。</param>
	/// <returns>月と年ごとの件数。</returns>
	private static Dictionary<CalendarPeriod, int> SumByPeriod(IReadOnlyCollection<CalendarDayCount> days) {
		ArgumentNullException.ThrowIfNull(days);
		var counts = new Dictionary<CalendarPeriod, int>();
		foreach (var day in days) {
			foreach (var period in (CalendarPeriod[])[CalendarPeriod.YearOf(day.Date), CalendarPeriod.MonthOf(day.Date)]) {
				counts[period] = counts.GetValueOrDefault(period) + day.Count;
			}
		}
		return counts;
	}

	/// <summary>
	/// 月の差を求めるための通し番号を取得します。
	/// </summary>
	/// <param name="year">年。</param>
	/// <param name="month">月。</param>
	/// <returns>通し番号。</returns>
	private static int GetMonthNumber(int year, int month) {
		return (year * 12) + month;
	}
}