using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// 日時のフィルターの条件式を作るクラス。
/// </summary>
internal static class DateTimeFilterExpressions {
	/// <summary>
	/// 日時のフィルターの条件式を作ります。
	/// </summary>
	/// <remarks>
	/// 期間や長さで絞り込むときは、日時が記録されていないファイルは一致しない。
	/// </remarks>
	/// <param name="filter">日時のフィルターアイテムオブジェクト</param>
	/// <param name="today">今日の日付。「過去 30 日以内」などの基準にする</param>
	/// <returns>条件式。期間や長さが決まっていないフィルターでは、何も一致しない条件</returns>
	public static Expression<Func<MediaItem, bool>> Build(DateTimeFilterItemObject filter, DateOnly today) {
		var selector = GetSelector(filter.Target);
		var body = filter.Mode switch {
			DateTimeFilterMode.HasValue => Expression.NotEqual(selector.Body, Expression.Constant(null, typeof(DateTime?))),
			DateTimeFilterMode.HasNoValue => Expression.Equal(selector.Body, Expression.Constant(null, typeof(DateTime?))),
			_ => BuildPeriodBody(selector.Body, filter, today),
		};
		return body is null ? _ => false : Expression.Lambda<Func<MediaItem, bool>>(body, selector.Parameters);
	}

	/// <summary>
	/// 期間に入っているかどうかを調べる式を作ります。
	/// </summary>
	/// <param name="value">比べる日時</param>
	/// <param name="filter">日時のフィルターアイテムオブジェクト</param>
	/// <param name="today">今日の日付</param>
	/// <returns>条件式の本体。期間が決まっていない場合は <c>null</c></returns>
	private static BinaryExpression? BuildPeriodBody(Expression value, DateTimeFilterItemObject filter, DateOnly today) {
		var (first, last) = GetPeriod(filter, today);
		var start = first is { } firstDay
			? Expression.GreaterThanOrEqual(value, Expression.Constant(firstDay.ToDateTime(TimeOnly.MinValue), typeof(DateTime?)))
			: null;
		// 最後の日の終わりまでを含める。日付で表せる最後の日には翌日がないため、その日の終わりと比べる
		var end = last is { } lastDay
			? Expression.LessThanOrEqual(value, Expression.Constant(lastDay.ToDateTime(TimeOnly.MaxValue), typeof(DateTime?)))
			: null;
		return start is not null && end is not null ? Expression.AndAlso(start, end) : start ?? end;
	}

	/// <summary>
	/// 絞り込む期間の最初の日と最後の日を求めます。
	/// </summary>
	/// <param name="filter">日時のフィルターアイテムオブジェクト</param>
	/// <param name="today">今日の日付</param>
	/// <returns>最初の日と最後の日（どちらもその日を含む）。制限しない側は <c>null</c></returns>
	private static (DateOnly? First, DateOnly? Last) GetPeriod(DateTimeFilterItemObject filter, DateOnly today) {
		switch (filter.Mode) {
			case DateTimeFilterMode.Range:
				return (filter.From, filter.To);
			case DateTimeFilterMode.Within when filter.Amount is { } amount and >= 0:
				return (Subtract(today, amount, filter.Unit), today);
			case DateTimeFilterMode.Before when filter.Amount is { } amount and >= 0:
				var boundary = Subtract(today, amount, filter.Unit);
				return (null, boundary > DateOnly.MinValue ? boundary.AddDays(-1) : boundary);
			default:
				return (null, null);
		}
	}

	/// <summary>
	/// 日付から、指定した長さだけさかのぼります。
	/// </summary>
	/// <param name="date">日付</param>
	/// <param name="amount">長さ</param>
	/// <param name="unit">長さの単位</param>
	/// <returns>さかのぼった日付。日付で表せる範囲を超える場合は、日付で表せる最初の日</returns>
	private static DateOnly Subtract(DateOnly date, int amount, DateTimeFilterUnit unit) {
		if (unit is DateTimeFilterUnit.Day or DateTimeFilterUnit.Week) {
			var days = unit == DateTimeFilterUnit.Week ? amount * 7L : amount;
			return days >= date.DayNumber ? DateOnly.MinValue : date.AddDays(-(int)days);
		}
		var months = unit == DateTimeFilterUnit.Year ? amount * 12L : amount;
		return months >= ((date.Year - 1) * 12) + date.Month - 1 ? DateOnly.MinValue : date.AddMonths(-(int)months);
	}

	/// <summary>
	/// 比べる日時を取り出す式を取得します。
	/// </summary>
	/// <param name="target">比べる日時</param>
	/// <returns>日時を取り出す式</returns>
	private static Expression<Func<MediaItem, DateTime?>> GetSelector(DateTimeFilterTarget target) {
		return target switch {
			DateTimeFilterTarget.TakenTime => x => x.TakenTime,
			DateTimeFilterTarget.CreationTime => x => x.CreationTime,
			DateTimeFilterTarget.ModifiedTime => x => x.ModifiedTime,
			DateTimeFilterTarget.RegisteredTime => x => x.RegisteredTime,
			DateTimeFilterTarget.LastAccessTime => x => x.LastAccessTime,
			DateTimeFilterTarget.LastViewedTime => x => x.LastViewedTime,
			_ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
		};
	}
}