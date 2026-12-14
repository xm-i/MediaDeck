using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

public static class SearchConditionExtensions {
	/// <summary>
	/// 検索条件を引数に渡されたクエリに適用して返却する。OR の行や除外の扱いは <see cref="SearchConditionRows"/> に従う。
	/// </summary>
	/// <param name="query">絞り込みクエリを適用するクエリ</param>
	/// <param name="conditions">適用する検索条件</param>
	/// <returns>検索条件適用後クエリ</returns>
	public static IQueryable<MediaItem> Where(this IQueryable<MediaItem> query, IEnumerable<ISearchCondition> conditions) {
		var predicate = SearchConditionRows.BuildPredicate(conditions);
		return predicate == null ? query : query.Where(predicate);
	}
}