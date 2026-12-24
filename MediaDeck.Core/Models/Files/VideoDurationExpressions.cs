using System.Linq.Expressions;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// <see cref="MediaItem"/> の動画再生時間（<see cref="VideoFile.Duration"/>）に対する
/// 比較・範囲・バケット分類の式ツリーを共通生成するヘルパー。
/// </summary>
internal static class VideoDurationExpressions {
	/// <summary>
	/// 単一比較演算子に基づく再生時間フィルタ式を生成します。
	/// 非動画または再生時間未取得のアイテムは一致しません。
	/// </summary>
	/// <param name="op">比較演算子。</param>
	/// <param name="seconds">比較対象の秒数。</param>
	/// <returns>EF Core SQLite に変換可能な比較式。</returns>
	public static Expression<Func<MediaItem, bool>> BuildComparison(SearchTypeComparison op, double seconds) {
		var (param, hasDuration, durationValue) = CreateAccess();
		var comparison = SearchTypeConverters.BuildComparisonBody(op, durationValue, Expression.Constant(seconds, typeof(double)));
		var body = Expression.AndAlso(hasDuration, comparison);
		return Expression.Lambda<Func<MediaItem, bool>>(body, param);
	}

	/// <summary>
	/// 下限・上限に基づく再生時間範囲フィルタ式を生成します。
	/// 非動画または再生時間未取得のアイテムは一致しません。
	/// </summary>
	/// <param name="minSeconds">最小秒数（以上）。下限なしの場合は <c>null</c>。</param>
	/// <param name="maxSeconds">最大秒数（以下）。上限なしの場合は <c>null</c>。</param>
	/// <returns>EF Core SQLite に変換可能な範囲式。</returns>
	public static Expression<Func<MediaItem, bool>> BuildRange(double? minSeconds, double? maxSeconds) {
		if (!minSeconds.HasValue && !maxSeconds.HasValue) {
			throw new InvalidOperationException("At least one of minSeconds or maxSeconds must be specified.");
		}

		var (param, hasDuration, durationValue) = CreateAccess();
		Expression? rangeCondition = null;

		if (minSeconds is { } min) {
			rangeCondition = Expression.GreaterThanOrEqual(durationValue, Expression.Constant(min, typeof(double)));
		}
		if (maxSeconds is { } max) {
			var maxCondition = Expression.LessThanOrEqual(durationValue, Expression.Constant(max, typeof(double)));
			rangeCondition = rangeCondition is null
				? maxCondition
				: Expression.AndAlso(rangeCondition, maxCondition);
		}

		var body = Expression.AndAlso(hasDuration, rangeCondition!);
		return Expression.Lambda<Func<MediaItem, bool>>(body, param);
	}

	/// <summary>
	/// 閾値配列に基づき、再生時間帯バケットのランク（0: 未設定/0以下、1..N+1: 各区間）を返す式を生成します。
	/// </summary>
	/// <param name="thresholds">昇順の閾値（秒）配列。</param>
	/// <returns>EF Core SQLite に変換可能なランク式。</returns>
	public static Expression<Func<MediaItem, int>> BuildBucketRank(IReadOnlyList<double> thresholds) {
		var (param, hasDuration, durationValue) = CreateAccess();

		Expression bucketExpr = Expression.Constant(thresholds.Count + 1);
		for (var i = thresholds.Count - 1; i >= 0; i--) {
			bucketExpr = Expression.Condition(
				Expression.LessThan(durationValue, Expression.Constant(thresholds[i])),
				Expression.Constant(i + 1),
				bucketExpr);
		}

		var hasPositiveDuration = Expression.AndAlso(
			hasDuration,
			Expression.GreaterThan(durationValue, Expression.Constant(0d)));

		var expr = Expression.Condition(
			hasPositiveDuration,
			bucketExpr,
			Expression.Constant(0));

		return Expression.Lambda<Func<MediaItem, int>>(expr, param);
	}

	private static (ParameterExpression Param, Expression HasDuration, Expression DurationValue) CreateAccess() {
		var param = Expression.Parameter(typeof(MediaItem), "m");
		var videoFileProp = Expression.Property(param, nameof(MediaItem.VideoFile));
		var videoFileNotNull = Expression.NotEqual(videoFileProp, Expression.Constant(null, typeof(VideoFile)));
		var durationProp = Expression.Property(videoFileProp, nameof(VideoFile.Duration));
		var hasValueProp = Expression.Property(durationProp, nameof(Nullable<double>.HasValue));
		var valueProp = Expression.Property(durationProp, nameof(Nullable<double>.Value));
		return (param, Expression.AndAlso(videoFileNotNull, hasValueProp), valueProp);
	}
}