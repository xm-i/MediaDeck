namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// カレンダーの期間（年・年月・年月日のいずれか）。
/// </summary>
/// <param name="Year">年。</param>
/// <param name="Month">月。年全体の場合は <c>null</c>。</param>
/// <param name="Day">日。月全体または年全体の場合は <c>null</c>。</param>
public readonly record struct CalendarPeriod(int Year, int? Month = null, int? Day = null) {
	/// <summary>
	/// 指定した日を含む年の期間を作ります。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>年の期間。</returns>
	public static CalendarPeriod YearOf(DateOnly date) {
		return new CalendarPeriod(date.Year);
	}

	/// <summary>
	/// 指定した日を含む月の期間を作ります。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>月の期間。</returns>
	public static CalendarPeriod MonthOf(DateOnly date) {
		return new CalendarPeriod(date.Year, date.Month);
	}

	/// <summary>
	/// 指定した日の期間を作ります。
	/// </summary>
	/// <param name="date">日付。</param>
	/// <returns>1 日の期間。</returns>
	public static CalendarPeriod DayOf(DateOnly date) {
		return new CalendarPeriod(date.Year, date.Month, date.Day);
	}

	/// <summary>
	/// 期間の始まりと終わりの日時を取得します。
	/// </summary>
	/// <param name="start">始まりの日時（この日時を含む）。</param>
	/// <param name="end">終わりの日時（この日時を含まない）。</param>
	/// <returns>実在する期間の場合は <c>true</c>。保存された値が壊れているなど、実在しない日付の場合は <c>false</c>。</returns>
	public bool TryGetRange(out DateTime start, out DateTime end) {
		start = default;
		end = default;
		var month = this.Month ?? 1;
		var day = this.Day ?? 1;
		if ((this.Month is null && this.Day is not null)
			|| this.Year is < 1 or > 9999
			|| month is < 1 or > 12
			|| day < 1
			|| day > DateTime.DaysInMonth(this.Year, month)) {
			return false;
		}
		start = new DateTime(this.Year, month, day);
		// 9999 年の終わりは DateTime で表せないため、最大値で代える
		end = this switch {
			{ Day: not null } => start.Date == DateTime.MaxValue.Date ? DateTime.MaxValue : start.AddDays(1),
			{ Month: not null } => this is { Year: 9999, Month: 12 } ? DateTime.MaxValue : start.AddMonths(1),
			_ => this.Year == 9999 ? DateTime.MaxValue : start.AddYears(1),
		};
		return true;
	}
}