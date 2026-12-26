using System.Globalization;
using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Calendar;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// カレンダー表示で選んだ期間（年・年月・年月日）のメディアアイテムを探す検索条件。年を指定しない場合は、日時のないものを探します。
/// </summary>
/// <remarks>
/// カレンダー表示に戻ったときに、カレンダーから加えた条件だけを外せるよう、プロパティの条件とは別の種類にしています。
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("calendarperiod")]
[Inject(InjectServiceLifetime.Transient)]
public class CalendarPeriodSearchCondition : IExcludableSearchCondition {
	/// <summary>
	/// 日付の基準
	/// </summary>
	public CalendarDateBasis Basis {
		get;
		set;
	}

	/// <summary>
	/// 年。日時のないものを探す場合は <c>null</c>
	/// </summary>
	public int? Year {
		get;
		set;
	}

	/// <summary>
	/// 月。年全体の場合は <c>null</c>
	/// </summary>
	public int? Month {
		get;
		set;
	}

	/// <summary>
	/// 日。月全体または年全体の場合は <c>null</c>
	/// </summary>
	public int? Day {
		get;
		set;
	}

	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	/// <summary>
	/// 探す期間を取得します。日時のないものを探す場合は <c>null</c> です。
	/// </summary>
	/// <returns>期間。</returns>
	public CalendarPeriod? GetPeriod() {
		return this.Year is { } year ? new CalendarPeriod(year, this.Month, this.Day) : null;
	}

	/// <inheritdoc />
	public string DisplayText {
		get {
			var period = this.Year is { } year
				? string.Create(CultureInfo.InvariantCulture, $"{year:D4}{(this.Month is { } month ? $"-{month:D2}" : string.Empty)}{(this.Day is { } day ? $"-{day:D2}" : string.Empty)}")
				: "None";
			return $"{(this.IsExcluded ? "NOT " : string.Empty)}CalendarPeriod={this.Basis}:{period}";
		}
	}

	/// <inheritdoc />
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			if (this.GetPeriod() is not { } period) {
				return this.Basis switch {
					CalendarDateBasis.TakenTime => m => m.TakenTime == null,
					CalendarDateBasis.ViewedTime => m => !m.ViewHistories.Any(),
					// ほかの日時は、どのファイルにもある
					_ => m => false,
				};
			}
			if (!period.TryGetRange(out var start, out var end)) {
				return m => false;
			}
			return this.Basis switch {
				CalendarDateBasis.TakenTime => m => m.TakenTime >= start && m.TakenTime < end,
				CalendarDateBasis.CreationTime => m => m.CreationTime >= start && m.CreationTime < end,
				CalendarDateBasis.ModifiedTime => m => m.ModifiedTime >= start && m.ModifiedTime < end,
				CalendarDateBasis.RegisteredTime => m => m.RegisteredTime >= start && m.RegisteredTime < end,
				CalendarDateBasis.LastAccessTime => m => m.LastAccessTime >= start && m.LastAccessTime < end,
				CalendarDateBasis.ViewedTime => m => m.ViewHistories.Any(h => h.ViewedTime >= start && h.ViewedTime < end),
				_ => m => false,
			};
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		return false;
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new CalendarPeriodSearchCondition {
			Basis = this.Basis,
			Year = this.Year,
			Month = this.Month,
			Day = this.Day,
			IsExcluded = isExcluded
		};
	}

	/// <summary>
	/// 期間を探す検索条件を作ります。
	/// </summary>
	/// <param name="basis">日付の基準。</param>
	/// <param name="period">期間。日時のないものを探す場合は <c>null</c>。</param>
	/// <returns>検索条件。</returns>
	public static CalendarPeriodSearchCondition Create(CalendarDateBasis basis, CalendarPeriod? period) {
		return new CalendarPeriodSearchCondition {
			Basis = basis,
			Year = period?.Year,
			Month = period?.Month,
			Day = period?.Day
		};
	}

	/// <summary>
	/// 期間の条件をすべての行に加えます（行ごとに期間外のファイルが混ざらないようにするため）。
	/// 加える期間を丸ごと含む条件（月の条件に対する、その月の日など）が既にあれば、意味が変わらないため置き換えます。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="basis">日付の基準。</param>
	/// <param name="period">期間。日時のないものを探す場合は <c>null</c>。</param>
	public static void ApplyToAllRows(IList<ISearchCondition> conditions, CalendarDateBasis basis, CalendarPeriod? period) {
		SearchConditionRows.ApplyToTarget(
			conditions,
			SearchConditionRowTarget.ForAllRows(),
			x => x is CalendarPeriodSearchCondition { IsExcluded: false } existing && existing.Basis == basis && Contains(existing.GetPeriod(), period),
			() => Create(basis, period));
	}

	/// <summary>
	/// すべての行に入っている期間の条件（<see cref="ApplyToAllRows"/> で加えたもの）を外します。
	/// 一部の行だけにある条件は、利用者が別の条件と組み合わせたものなので残します。除外の条件も残します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <returns>外した条件。なければ <c>null</c>。</returns>
	public static CalendarPeriodSearchCondition? RemoveFromAllRows(IList<ISearchCondition> conditions) {
		var rows = SearchConditionRows.Split(conditions);
		var target = rows[0]
			.OfType<CalendarPeriodSearchCondition>()
			.FirstOrDefault(x => !x.IsExcluded && rows.All(row => row.OfType<CalendarPeriodSearchCondition>().Any(x.IsSameAs)));
		if (target is null) {
			return null;
		}
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (conditions[i] is CalendarPeriodSearchCondition condition && target.IsSameAs(condition)) {
				conditions.RemoveAt(i);
			}
		}
		return target;
	}

	/// <summary>
	/// 同じ内容の条件かどうかを判定します。
	/// </summary>
	/// <param name="other">比べる条件。</param>
	/// <returns>同じ内容の場合は <c>true</c>。</returns>
	private bool IsSameAs(CalendarPeriodSearchCondition other) {
		return this.IsExcluded == other.IsExcluded && this.Basis == other.Basis && this.GetPeriod() == other.GetPeriod();
	}

	/// <summary>
	/// 期間が、別の期間を丸ごと含むかどうかを判定します。
	/// </summary>
	/// <param name="outer">含む側の期間。</param>
	/// <param name="inner">含まれる側の期間。</param>
	/// <returns>丸ごと含む場合は <c>true</c>。</returns>
	private static bool Contains(CalendarPeriod? outer, CalendarPeriod? inner) {
		if (outer is not { } outerPeriod || inner is not { } innerPeriod) {
			return outer is null && inner is null;
		}
		return outerPeriod.TryGetRange(out var outerStart, out var outerEnd)
			&& innerPeriod.TryGetRange(out var innerStart, out var innerEnd)
			&& outerStart <= innerStart
			&& innerEnd <= outerEnd;
	}
}