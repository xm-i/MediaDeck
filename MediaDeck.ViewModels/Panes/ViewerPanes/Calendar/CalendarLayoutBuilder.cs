using System.Globalization;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Calendar;

namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 日ごとの集計結果から、カレンダー表示のマス・カード・年月の一覧を作るクラス。
/// </summary>
/// <param name="stringProvider">多言語リソースプロバイダー。</param>
/// <param name="firstDayOfWeek">週の始まりの曜日。</param>
public sealed class CalendarLayoutBuilder(IStringProvider stringProvider, DayOfWeek firstDayOfWeek) {
	/// <summary>1 週間の日数</summary>
	private const int DaysPerWeek = 7;

	/// <summary>1 年の月数</summary>
	private const int MonthsPerYear = 12;

	/// <summary>年表示の色の濃さの段階が 1 つ上がる件数</summary>
	private static readonly int[] LevelThresholds = [1, 10, 50, 100];

	/// <summary>
	/// 曜日の名前を、週の始まりから順に取得します。
	/// </summary>
	/// <returns>曜日の短い名前。</returns>
	public IReadOnlyList<string> BuildWeekdayNames() {
		var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
		return Enumerable.Range(0, DaysPerWeek).Select(x => names[((int)firstDayOfWeek + x) % DaysPerWeek]).ToArray();
	}

	/// <summary>
	/// 月表示のマスを作ります。1 日の前と末日の後ろを空きマスで埋め、週単位で揃えます。
	/// </summary>
	/// <param name="calendar">日ごとの集計結果。</param>
	/// <param name="month">表示する月の 1 日。</param>
	/// <param name="today">今日の日付。</param>
	/// <param name="getThumbnail">その日を代表するファイルの ID から、サムネイルを求める関数。</param>
	/// <returns>マスの一覧。</returns>
	public IReadOnlyList<CalendarDayCell> BuildMonth(MediaCalendar calendar, DateOnly month, DateOnly today, Func<long, CalendarDayThumbnail?> getThumbnail) {
		return this.LayOutMonth(month, CalendarDayCell.CreateBlank, (index, date) => {
			var day = calendar.GetDay(date);
			var count = day?.Count ?? 0;
			var countText = this.FormatCount(count);
			return new CalendarDayCell(
				index,
				date,
				date.Day.ToString(CultureInfo.CurrentCulture),
				count,
				countText,
				FormatNumber(count),
				FormatShortCount(count),
				day is null ? null : getThumbnail(day.RepresentativeId),
				date == today,
				$"{date.ToString("D", CultureInfo.CurrentCulture)} {countText}");
		});
	}

	/// <summary>
	/// 年表示の月のカードを作ります。
	/// </summary>
	/// <param name="calendar">日ごとの集計結果。</param>
	/// <param name="year">表示する年。</param>
	/// <returns>1 月から 12 月までのカード。</returns>
	public IReadOnlyList<CalendarMonthCard> BuildYear(MediaCalendar calendar, int year) {
		return Enumerable.Range(1, MonthsPerYear).Select(x => {
			var month = new DateOnly(year, x, 1);
			var period = CalendarPeriod.MonthOf(month);
			var count = calendar.GetCount(period);
			var countText = this.FormatCount(count);
			return new CalendarMonthCard(
				month,
				CalendarPeriodFormatter.FormatMonthName(x),
				count > 0 ? countText : string.Empty,
				this.LayOutMonth<int?>(month, _ => null, (_, date) => GetLevel(calendar.GetDay(date)?.Count ?? 0)),
				$"{CalendarPeriodFormatter.Format(period, stringProvider)} {countText}");
		}).ToArray();
	}

	/// <summary>
	/// 年月の一覧を作ります。カレンダーのマスと同じく下へ行くほど新しくなるように年を古い順に並べ、表示中の年だけ、その下に月を並べます。
	/// </summary>
	/// <param name="calendar">日ごとの集計結果。</param>
	/// <param name="expandedYear">月も並べる年。</param>
	/// <returns>一覧の行。</returns>
	public IReadOnlyList<CalendarIndexItem> BuildIndex(MediaCalendar calendar, int expandedYear) {
		return calendar.Years
			.SelectMany(x => x.Period.Year == expandedYear ? [x, .. calendar.GetMonths(expandedYear)] : (CalendarPeriodCount[])[x])
			.Select(x => {
				var name = CalendarPeriodFormatter.Format(x.Period, stringProvider);
				return new CalendarIndexItem(
					x.Period,
					x.Period.Month is { } month ? CalendarPeriodFormatter.FormatMonthName(month) : name,
					FormatNumber(x.Count),
					$"{name} {this.FormatCount(x.Count)}");
			})
			.ToArray();
	}

	/// <summary>
	/// 件数を「24 件」のような文字列にします。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の件数。</returns>
	public string FormatCount(int count) {
		return stringProvider.GetPluralString("Common_ItemCountFormat", count, FormatNumber(count));
	}

	/// <summary>
	/// 件数を、年表示の色の濃さの段階（0～4）にします。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>0 件は 0、それ以外は <see cref="LevelThresholds"/> のうち件数以下のものの数。</returns>
	public static int GetLevel(int count) {
		return LevelThresholds.Count(x => count >= x);
	}

	/// <summary>
	/// 年表示の凡例を、段階の低い順に作ります。
	/// </summary>
	/// <returns>凡例の項目。</returns>
	public static IReadOnlyList<CalendarLegendItem> BuildLegend() {
		return [
			new CalendarLegendItem(0, FormatNumber(0)),
			.. LevelThresholds.Select((x, i) => new CalendarLegendItem(
				i + 1,
				i + 1 < LevelThresholds.Length ? $"{FormatNumber(x)}–{FormatNumber(LevelThresholds[i + 1] - 1)}" : $"{FormatNumber(x)}+")),
		];
	}

	/// <summary>
	/// 件数を、桁区切りの付いた数字にします。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の数字。</returns>
	private static string FormatNumber(int count) {
		return count.ToString("N0", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 件数を、狭い場所に収まるように「1.2K」「20K」「1.5M」のような短い文字列にします。端数は切り捨てます。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の短い件数。</returns>
	private static string FormatShortCount(int count) {
		return count switch {
			>= 1_000_000 => Format(1_000_000, "M"),
			>= 1_000 => Format(1_000, "K"),
			_ => FormatNumber(count),
		};

		// 小数は、数字が 1 桁のときだけ付ける（2 桁以上では幅が足りなくなるため）
		string Format(int unit, string symbol) {
			var value = count < unit * 10 ? count / (unit / 10) / 10m : count / unit;
			return $"{value.ToString("0.#", CultureInfo.CurrentCulture)}{symbol}";
		}
	}

	/// <summary>
	/// 月の日を週の始まりから並べ、前後の足りないマスを埋めます。
	/// </summary>
	/// <typeparam name="T">マスの型。</typeparam>
	/// <param name="month">月の 1 日。</param>
	/// <param name="createBlank">位置から、月の外のマスを作る関数。</param>
	/// <param name="create">位置と日付から、月の中のマスを作る関数。</param>
	/// <returns>7 の倍数の個数のマス。</returns>
	private T[] LayOutMonth<T>(DateOnly month, Func<int, T> createBlank, Func<int, DateOnly, T> create) {
		var offset = ((int)month.DayOfWeek - (int)firstDayOfWeek + DaysPerWeek) % DaysPerWeek;
		var days = DateTime.DaysInMonth(month.Year, month.Month);
		var length = (offset + days + DaysPerWeek - 1) / DaysPerWeek * DaysPerWeek;
		var cells = new T[length];
		for (var i = 0; i < length; i++) {
			var day = i - offset;
			cells[i] = day >= 0 && day < days ? create(i, month.AddDays(day)) : createBlank(i);
		}
		return cells;
	}
}