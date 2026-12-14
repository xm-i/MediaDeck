using System.Linq.Expressions;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索条件の一覧を OR の行として扱うための計算をまとめたクラス。
/// </summary>
/// <remarks>
/// 検索条件の一覧は <see cref="OrSeparatorSearchCondition"/> で行に区切られます。
/// <list type="bullet">
/// <item>行の中の条件は AND で結びます。</item>
/// <item>行同士は OR で結びます。</item>
/// <item>フォルダ・アルバムの条件（<see cref="IRepositorySearchCondition"/>）はどの行にあってもすべての行に共通の条件として AND で結びます。</item>
/// <item>除外の条件（<see cref="IExcludableSearchCondition.IsExcluded"/>）は一致しないものを残します。</item>
/// </list>
/// </remarks>
public static class SearchConditionRows {
	/// <summary>
	/// 検索条件の一覧を行に分けます。区切りは含みません。空の行も（並びの位置を保つため）そのまま返します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <returns>行ごとの検索条件。区切りがなければ 1 行</returns>
	public static IReadOnlyList<IReadOnlyList<ISearchCondition>> Split(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var rows = new List<IReadOnlyList<ISearchCondition>>();
		var current = new List<ISearchCondition>();
		foreach (var condition in conditions) {
			if (condition is OrSeparatorSearchCondition) {
				rows.Add(current);
				current = [];
			} else {
				current.Add(condition);
			}
		}
		rows.Add(current);
		return rows;
	}

	/// <summary>
	/// 先頭・末尾・連続した区切りを取り除き、空の行をなくします。
	/// </summary>
	/// <param name="conditions">検索条件の一覧（直接書き換えます）</param>
	/// <returns>取り除いた場合は true</returns>
	public static bool Normalize(IList<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var removed = false;
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (conditions[i] is not OrSeparatorSearchCondition) {
				continue;
			}
			var isFirst = i == 0;
			var isLast = i == conditions.Count - 1;
			if (isFirst || isLast || conditions[i - 1] is OrSeparatorSearchCondition) {
				conditions.RemoveAt(i);
				removed = true;
			}
		}
		return removed;
	}

	/// <summary>
	/// 指定した行の末尾に条件を追加するときの位置を取得します。行が足りない場合は区切りを足して新しい行の位置を返します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧（行が足りない場合は区切りを追加します）</param>
	/// <param name="rowIndex">行の番号（0 始まり）</param>
	/// <returns>挿入する位置</returns>
	public static int PrepareInsertIndex(IList<ISearchCondition> conditions, int rowIndex) {
		ArgumentNullException.ThrowIfNull(conditions);
		ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
		var row = 0;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is OrSeparatorSearchCondition) {
				if (row == rowIndex) {
					return i;
				}
				row++;
			}
		}
		// 指定した行が最後の行、または行が足りない場合は末尾に足す
		for (; row < rowIndex; row++) {
			conditions.Add(new OrSeparatorSearchCondition());
		}
		return conditions.Count;
	}

	/// <summary>
	/// 指定した行の末尾に条件を追加します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <param name="rowIndex">行の番号（0 始まり）</param>
	/// <param name="condition">追加する条件</param>
	public static void AddToRow(IList<ISearchCondition> conditions, int rowIndex, ISearchCondition condition) {
		var index = PrepareInsertIndex(conditions, rowIndex);
		conditions.Insert(index, condition);
	}

	/// <summary>
	/// 先頭の行にある条件のうち、指定した条件に合うものを取得します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <param name="predicate">条件</param>
	/// <returns>先頭の行の条件</returns>
	public static IEnumerable<ISearchCondition> FirstRow(IEnumerable<ISearchCondition> conditions, Func<ISearchCondition, bool> predicate) {
		return conditions.TakeWhile(x => x is not OrSeparatorSearchCondition).Where(predicate);
	}

	/// <summary>
	/// 検索条件の一覧から、メディアアイテムを絞り込む条件式を組み立てます。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <returns>条件式。絞り込む条件がない場合は null</returns>
	public static Expression<Func<MediaItem, bool>>? BuildPredicate(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var parameter = Expression.Parameter(typeof(MediaItem), "m");
		var rows = Split(conditions);

		var common = rows
			.SelectMany(x => x)
			.OfType<IRepositorySearchCondition>()
			.Select(x => ToBody(x, parameter))
			.OfType<Expression>()
			.ToArray();

		var rowBodies = rows
			.Select(row => row
				.Where(x => x is not IRepositorySearchCondition)
				.Select(x => ToBody(x, parameter))
				.OfType<Expression>()
				.ToArray())
			.ToArray();

		var parts = new List<Expression>(common);
		// 条件のない行は「すべて一致」なので、そのような行があれば OR 全体が常に一致する（1 行だけのときも同じ）
		if (rowBodies.All(row => row.Length > 0)) {
			parts.Add(rowBodies.Select(AndAll).Aggregate(Expression.OrElse));
		}

		return parts.Count == 0 ? null : Expression.Lambda<Func<MediaItem, bool>>(AndAll(parts.ToArray()), parameter);
	}

	/// <summary>
	/// 条件の本体を、共通の引数に置き換えて取り出します。除外の条件は反転します。
	/// </summary>
	private static Expression? ToBody(ISearchCondition condition, ParameterExpression parameter) {
		var predicate = condition.WherePredicate;
		if (predicate == null) {
			return null;
		}
		var body = new ParameterReplacer(predicate.Parameters[0], parameter).Visit(predicate.Body);
		return condition is IExcludableSearchCondition { IsExcluded: true } ? Expression.Not(body) : body;
	}

	private static Expression AndAll(Expression[] expressions) {
		return expressions.Aggregate(Expression.AndAlso);
	}

	/// <summary>
	/// 式の中の引数を別の引数に置き換えます。
	/// </summary>
	private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor {
		protected override Expression VisitParameter(ParameterExpression node) {
			return node == from ? to : base.VisitParameter(node);
		}
	}
}