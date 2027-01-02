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
/// <item>行の中の条件は、フォルダやアルバムも含めてすべてその行の中だけで AND で結びます。</item>
/// <item>行同士は OR で結びます。</item>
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
	/// 同じ行の中で重なる条件と、前の行と同じ内容の行を取り除きます。検索結果は変わりません。
	/// </summary>
	/// <param name="conditions">検索条件の一覧（直接書き換えます）</param>
	public static void RemoveDuplicates(IList<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var rows = new List<HashSet<string>>();
		for (var rowIndex = 0; rowIndex < GetRowCount(conditions); rowIndex++) {
			var (start, length) = GetRowRange(conditions, rowIndex);
			var row = new HashSet<string>(StringComparer.Ordinal);
			for (var i = start; i < start + length;) {
				if (row.Add(conditions[i].GetIdentity())) {
					i++;
				} else {
					conditions.RemoveAt(i);
					length--;
				}
			}
			if (rows.Exists(x => x.SetEquals(row))) {
				// 空になった行の区切りは、最後にまとめて取り除く
				for (; length > 0; length--) {
					conditions.RemoveAt(start);
				}
			} else {
				rows.Add(row);
			}
		}
		Normalize(conditions);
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
	/// 検索条件の一覧の行数を取得します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <returns>行数（区切りがなければ 1）。</returns>
	public static int GetRowCount(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		return conditions.Count(x => x is OrSeparatorSearchCondition) + 1;
	}

	/// <summary>
	/// 指定した行の範囲（開始位置と長さ）を取得します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="rowIndex">行番号（0 始まり）。</param>
	/// <returns>行の開始位置と長さ。存在しない行番号の場合は末尾位置と長さ 0。</returns>
	public static (int Start, int Length) GetRowRange(IList<ISearchCondition> conditions, int rowIndex) {
		ArgumentNullException.ThrowIfNull(conditions);
		ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
		var row = 0;
		var start = 0;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is not OrSeparatorSearchCondition) {
				continue;
			}
			if (row == rowIndex) {
				return (start, i - start);
			}
			row++;
			start = i + 1;
		}
		return row == rowIndex ? (start, conditions.Count - start) : (conditions.Count, 0);
	}

	/// <summary>
	/// 指定した行の中で条件に一致する既存要素を取り除き、新しい条件を配置します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="rowIndex">行番号（0 始まり）。</param>
	/// <param name="removePredicate">取り除く条件の判定。</param>
	/// <param name="condition">配置する条件。</param>
	public static void ReplaceInRow(IList<ISearchCondition> conditions, int rowIndex, Func<ISearchCondition, bool> removePredicate, ISearchCondition condition) {
		ArgumentNullException.ThrowIfNull(conditions);
		ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
		ArgumentNullException.ThrowIfNull(removePredicate);
		ArgumentNullException.ThrowIfNull(condition);

		if (rowIndex >= GetRowCount(conditions)) {
			AddToRow(conditions, rowIndex, condition);
			return;
		}

		var (start, length) = GetRowRange(conditions, rowIndex);
		var insertIndex = -1;
		var remainingLength = length;
		for (var i = start + length - 1; i >= start; i--) {
			if (removePredicate(conditions[i])) {
				conditions.RemoveAt(i);
				insertIndex = i;
				remainingLength--;
			}
		}

		conditions.Insert(insertIndex >= 0 ? insertIndex : start + remainingLength, condition);
	}

	/// <summary>
	/// 指定したターゲット（特定行・新規行・すべての行）に従って条件を適用します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="target">適用先のターゲット。</param>
	/// <param name="removePredicate">行内で置き換え対象として取り除く条件の判定。</param>
	/// <param name="createCondition">適用する条件を生成する関数（全行適用時は行ごとに呼ばれます）。</param>
	public static void ApplyToTarget(
		IList<ISearchCondition> conditions,
		SearchConditionRowTarget target,
		Func<ISearchCondition, bool> removePredicate,
		Func<ISearchCondition> createCondition) {
		ArgumentNullException.ThrowIfNull(conditions);
		ArgumentNullException.ThrowIfNull(removePredicate);
		ArgumentNullException.ThrowIfNull(createCondition);

		foreach (var rowIndex in ResolveRowIndexes(conditions, target)) {
			ReplaceInRow(conditions, rowIndex, removePredicate, createCondition());
		}
	}

	/// <summary>
	/// フォルダやタグなど、選んだ値の条件を検索条件に反映します。
	/// </summary>
	/// <remarks>
	/// 左ペイン・詳細ペイン・統計のどこから選んでも同じ動きになるよう、値を選んで検索する操作はすべてこのメソッドを使います。
	/// </remarks>
	/// <param name="conditions">検索条件の一覧（直接書き換えます）。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、OR の行も含めて今の条件をすべて外し、選んだ値だけにします。</param>
	/// <param name="createConditions">選んだ値の条件を生成する関数（全行に足すときは行ごとに呼ばれます）。</param>
	public static void ApplyValue(
		IList<ISearchCondition> conditions,
		SearchConditionRowTarget? addTo,
		Func<IReadOnlyList<ISearchCondition>> createConditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		ArgumentNullException.ThrowIfNull(createConditions);

		if (addTo is not { } target) {
			conditions.Clear();
			target = SearchConditionRowTarget.FirstRow;
		}
		foreach (var rowIndex in ResolveRowIndexes(conditions, target)) {
			foreach (var condition in createConditions()) {
				AddValueToRow(conditions, rowIndex, condition);
			}
		}
	}

	/// <summary>
	/// 選んだ値の条件を、指定した行に足します。同じ内容の条件が既にある行には足しません。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="rowIndex">行番号（0 始まり）。</param>
	/// <param name="condition">足す条件。</param>
	private static void AddValueToRow(IList<ISearchCondition> conditions, int rowIndex, ISearchCondition condition) {
		switch (condition) {
			// フォルダとアルバムは、行の中でどちらか 1 つだけを使う。場所も 1 つだけを使う。選び直したときは入れ替える
			case IRepositorySearchCondition:
				ReplaceInRow(conditions, rowIndex, x => x is IRepositorySearchCondition, condition);
				return;
			case AddressSearchCondition:
				ReplaceInRow(conditions, rowIndex, x => x is AddressSearchCondition, condition);
				return;
		}
		var (start, length) = GetRowRange(conditions, rowIndex);
		var identity = condition.GetIdentity();
		if (conditions.Skip(start).Take(length).Any(x => x.GetIdentity() == identity)) {
			return;
		}
		AddToRow(conditions, rowIndex, condition);
	}

	/// <summary>
	/// ターゲットが指す行の番号を取得します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="target">適用先のターゲット。</param>
	/// <returns>行番号（0 始まり）の一覧。まだない行の番号を含むことがあります。</returns>
	private static int[] ResolveRowIndexes(IList<ISearchCondition> conditions, SearchConditionRowTarget target) {
		return target.Kind switch {
			SearchConditionRowTargetKind.Row => [target.RowIndex],
			SearchConditionRowTargetKind.NewRow => [target.RowIndex >= 0 ? target.RowIndex : GetRowCount(conditions)],
			SearchConditionRowTargetKind.AllRows => [.. Enumerable.Range(0, Math.Max(GetRowCount(conditions), target.RowIndex))],
			_ => throw new ArgumentOutOfRangeException(nameof(target)),
		};
	}

	/// <summary>
	/// 指定した行を、その行の直前の区切りごと削除します（先頭の行は削除しません）。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="rowIndex">削除する行の番号（0 始まり）。</param>
	public static void RemoveRow(IList<ISearchCondition> conditions, int rowIndex) {
		ArgumentNullException.ThrowIfNull(conditions);
		if (rowIndex <= 0) {
			return;
		}
		var current = 0;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is not OrSeparatorSearchCondition) {
				continue;
			}
			current++;
			if (current == rowIndex) {
				conditions.RemoveAt(i);
				while (i < conditions.Count && conditions[i] is not OrSeparatorSearchCondition) {
					conditions.RemoveAt(i);
				}
				return;
			}
		}
	}

	/// <summary>
	/// スマートアルバム等へ保存できる実条件かどうかを判定します。
	/// </summary>
	/// <remarks>
	/// OR 区切りおよびダイアログ確定前の未確定スタブは保存対象外とします。
	/// </remarks>
	/// <param name="condition">判定対象の検索条件。</param>
	/// <returns>保存できる条件であれば <see langword="true"/>。</returns>
	public static bool IsSaveableCondition(ISearchCondition condition) {
		return condition is not OrSeparatorSearchCondition && !condition.IsUnconfiguredStub();
	}

	/// <summary>
	/// 保存できる検索条件が 1 件以上含まれているかどうかを判定します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <returns>保存できる条件が 1 件以上あれば <see langword="true"/>。</returns>
	public static bool HasSaveableConditions(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		return conditions.Any(IsSaveableCondition);
	}

	/// <summary>
	/// 未確定スタブを除外し、不要な OR 区切りを取り除いた保存用の検索条件スナップショットを作成します。
	/// </summary>
	/// <param name="conditions">元の検索条件の一覧。</param>
	/// <returns>正規化済みの保存用検索条件一覧。保存できる条件がない場合は空リスト。</returns>
	public static List<ISearchCondition> CreateSaveableSnapshot(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var snapshot = conditions
			.Where(x => !x.IsUnconfiguredStub())
			.ToList();
		Normalize(snapshot);
		return snapshot;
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

		var rowBodies = Split(conditions)
			.Select(row => row
				.Select(x => ToBody(x, parameter))
				.OfType<Expression>()
				.ToArray())
			.Where(row => row.Length > 0)
			.ToArray();

		if (rowBodies.Length == 0) {
			return null;
		}

		return Expression.Lambda<Func<MediaItem, bool>>(rowBodies.Select(AndAll).Aggregate(Expression.OrElse), parameter);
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