using System.Linq.Expressions;
using MediaDeck.Composition.Database;
using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Composition.Enum;

/// <summary>
/// 検索タイプ(含む/含まない)
/// </summary>
public enum SearchTypeInclude {
	/// <summary>
	/// 含むものを検索
	/// </summary>
	Include,

	/// <summary>
	/// 含まないものを検索
	/// </summary>
	Exclude
}

/// <summary>
/// 検索タイプ(比較)
/// </summary>
public enum SearchTypeComparison {
	/// <summary>
	/// 超
	/// </summary>
	GreaterThan,

	/// <summary>
	/// 以上
	/// </summary>
	GreaterThanOrEqual,

	/// <summary>
	/// 同値
	/// </summary>
	Equal,

	/// <summary>
	/// 以下
	/// </summary>
	LessThanOrEqual,

	/// <summary>
	/// 未満
	/// </summary>
	LessThan,

	/// <summary>
	/// 含む
	/// </summary>
	Contains
}

public static class SearchTypeConverters {
	/// <summary>
	/// 検索タイプに対応する比較Expressionボディを生成する。
	/// </summary>
	/// <remarks>
	/// <see cref="SearchTypeComparison.Contains"/> は文字列専用のため、<see cref="BuildComparisonExpression"/> で扱う。
	/// </remarks>
	public static Expression BuildComparisonBody(SearchTypeComparison searchType, Expression left, Expression right) {
		return searchType switch {
			SearchTypeComparison.GreaterThan => Expression.GreaterThan(left, right),
			SearchTypeComparison.GreaterThanOrEqual => Expression.GreaterThanOrEqual(left, right),
			SearchTypeComparison.Equal => Expression.Equal(left, right),
			SearchTypeComparison.LessThanOrEqual => Expression.LessThanOrEqual(left, right),
			SearchTypeComparison.LessThan => Expression.LessThan(left, right),
			_ => throw new ArgumentOutOfRangeException(nameof(searchType))
		};
	}

	/// <summary>
	/// 「2024-05-01」（その日の始まりから終わりまで）のように幅のある値との比較Expressionボディを生成する。
	/// </summary>
	/// <remarks>
	/// 「より後」は範囲の終わり以降、「以前」は範囲の終わりより前になる（「2024-05-01 より後」に 5 月 1 日の昼を含めず、「2024-05-01 以前」に含める）。
	/// </remarks>
	/// <param name="searchType">検索タイプ</param>
	/// <param name="left">比べる値</param>
	/// <param name="start">範囲の始まり（この値を含む）</param>
	/// <param name="end">範囲の終わり（この値を含まない）</param>
	/// <returns>Expressionボディ</returns>
	public static Expression BuildRangeComparisonBody(SearchTypeComparison searchType, Expression left, Expression start, Expression end) {
		return searchType switch {
			SearchTypeComparison.GreaterThan => Expression.GreaterThanOrEqual(left, end),
			SearchTypeComparison.GreaterThanOrEqual => Expression.GreaterThanOrEqual(left, start),
			SearchTypeComparison.Equal => Expression.AndAlso(Expression.GreaterThanOrEqual(left, start), Expression.LessThan(left, end)),
			SearchTypeComparison.LessThanOrEqual => Expression.LessThan(left, end),
			SearchTypeComparison.LessThan => Expression.LessThan(left, start),
			_ => throw new ArgumentOutOfRangeException(nameof(searchType))
		};
	}

	/// <summary>
	/// 検索タイプに対応する比較Expression（MediaItemのプロパティと定数値の比較）を生成する。
	/// </summary>
	/// <remarks>
	/// 文字列の「含む」は、英字の大文字と小文字を区別しない <c>LIKE</c> で比べる。
	/// </remarks>
	/// <typeparam name="T">比較する値の型</typeparam>
	/// <param name="searchType">検索タイプ</param>
	/// <param name="propertySelector">MediaItemのプロパティセレクター</param>
	/// <param name="value">比較する定数値</param>
	/// <returns>Expression&lt;Func&lt;MediaItem, bool&gt;&gt;</returns>
	public static Expression<Func<TEntity, bool>> BuildComparisonExpression<TEntity, T>(
		SearchTypeComparison searchType,
		Expression<Func<TEntity, T>> propertySelector,
		T value) {
		var param = propertySelector.Parameters[0];
		var left = propertySelector.Body;
		var body = searchType == SearchTypeComparison.Contains && value is string text
			? BuildLikeBody(left, SqliteLikePattern.Contains(text))
			: BuildComparisonBody(searchType, left, Expression.Constant(value, typeof(T)));
		return Expression.Lambda<Func<TEntity, bool>>(body, param);
	}

	/// <summary>
	/// 文字列がパターンに一致するかどうかを <c>LIKE</c> で調べるExpressionボディを生成する。
	/// </summary>
	/// <param name="text">調べる文字列</param>
	/// <param name="pattern">パターン</param>
	/// <returns>Expressionボディ</returns>
	private static MethodCallExpression BuildLikeBody(Expression text, string pattern) {
		return Expression.Call(
			typeof(DbFunctionsExtensions),
			nameof(DbFunctionsExtensions.Like),
			null,
			Expression.Constant(EF.Functions),
			text,
			Expression.Constant(pattern),
			Expression.Constant(SqliteLikePattern.EscapeCharacter));
	}
}