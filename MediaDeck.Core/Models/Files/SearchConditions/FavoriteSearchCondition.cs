using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 「お気に入りだけを表示」する検索条件を、検索条件の一覧に付け外しする計算をまとめたクラス。
/// 専用の条件は持たず、お気に入りのプロパティ検索条件（<c>prop.IsFavorite</c>）を使います。
/// </summary>
public static class FavoriteSearchCondition {
	/// <summary>
	/// お気に入りのプロパティ名
	/// </summary>
	public const string PropertyName = "IsFavorite";

	/// <summary>
	/// 検索条件の一覧が、お気に入りだけを表示する状態かどうかを判定します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <returns>条件のあるすべての行に、お気に入りの条件が入っている場合は <c>true</c></returns>
	public static bool IsApplied(IEnumerable<ISearchCondition> conditions) {
		// 行同士は OR で結ばれるため、1 行でも入っていなければ、お気に入り以外も表示される
		var rows = SearchConditionRows.Split(conditions).Where(row => row.Count > 0).ToArray();
		return rows.Length > 0 && rows.All(row => row.Any(IsFavoriteOnly));
	}

	/// <summary>
	/// お気に入りだけを表示する条件を、すべての行に入れます。「お気に入り以外」などの食い違う条件は置き換えます。
	/// </summary>
	/// <param name="conditions">検索条件の一覧（直接書き換えます）</param>
	public static void Apply(IList<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		SearchConditionRows.ApplyToTarget(
			conditions,
			SearchConditionRowTarget.ForAllRows(SearchConditionRows.GetRowCount(conditions)),
			x => x is PropertySearchCondition property && IsFavoriteProperty(property),
			() => new PropertySearchCondition {
				PropertyName = PropertyName,
				Operator = SearchTypeComparison.Equal,
				Value = bool.TrueString,
				IsConfigured = true,
			});
	}

	/// <summary>
	/// お気に入りだけを表示する条件を、すべての行から外します。ほかの条件がない行は、行ごとなくします。
	/// </summary>
	/// <param name="conditions">検索条件の一覧（直接書き換えます）</param>
	public static void Remove(IList<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (IsFavoriteOnly(conditions[i])) {
				conditions.RemoveAt(i);
			}
		}
		SearchConditionRows.Normalize(conditions);
	}

	/// <summary>
	/// お気に入りだけに絞り込む条件かどうかを判定します。
	/// </summary>
	/// <param name="condition">検索条件</param>
	/// <returns>お気に入りだけに絞り込む条件の場合は <c>true</c></returns>
	private static bool IsFavoriteOnly(ISearchCondition condition) {
		return condition is PropertySearchCondition { IsConfigured: true } property
			&& IsFavoriteProperty(property)
			&& bool.TryParse(property.Value, out var value)
			&& value != property.IsExcluded;
	}

	/// <summary>
	/// お気に入りのプロパティ検索条件かどうかを判定します。
	/// </summary>
	/// <param name="condition">プロパティ検索条件</param>
	/// <returns>お気に入りのプロパティ検索条件の場合は <c>true</c></returns>
	private static bool IsFavoriteProperty(PropertySearchCondition condition) {
		return string.Equals(condition.PropertyName, PropertyName, StringComparison.OrdinalIgnoreCase);
	}
}