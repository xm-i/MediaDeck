using System.Linq.Expressions;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// <see cref="MediaItem"/> の評価（<see cref="MediaItem.Rate"/>）に対する比較の式ツリーを、
/// 検索条件とフィルターで共通に生成するヘルパー。
/// </summary>
internal static class RateExpressions {
	/// <summary>
	/// 評価を指定した値と比べる式を生成します。
	/// </summary>
	/// <remarks>
	/// 未評価は画面では 0 と表示しますが、DB には -1 で保存され、0 のものもあります。
	/// 0 以下の値と比べるときは、1 未満をすべて 0（未評価）とみなします（<see cref="RateDisplayUtility.IsUnrated"/> と同じ判定）。
	/// </remarks>
	/// <param name="op">比較演算子。</param>
	/// <param name="rate">比較対象の評価。</param>
	/// <returns>EF Core SQLite に変換可能な比較式。</returns>
	public static Expression<Func<MediaItem, bool>> BuildComparison(SearchTypeComparison op, int rate) {
		if (!RateDisplayUtility.IsUnrated(rate)) {
			return SearchTypeConverters.BuildComparisonExpression<MediaItem, int>(op, x => x.Rate, rate);
		}
		return op switch {
			SearchTypeComparison.Equal or SearchTypeComparison.LessThanOrEqual => x => x.Rate < 1,
			SearchTypeComparison.GreaterThan => x => x.Rate >= 1,
			SearchTypeComparison.GreaterThanOrEqual => x => true,
			SearchTypeComparison.LessThan => x => false,
			_ => throw new ArgumentOutOfRangeException(nameof(op), op, "評価の比較に使えない検索タイプです。"),
		};
	}
}