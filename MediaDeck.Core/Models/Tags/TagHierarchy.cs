namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// タグの親子関係（ID と親 ID の組）を扱う計算をまとめたクラス。
/// </summary>
public static class TagHierarchy {
	/// <summary>
	/// 指定したタグ自身と、その子孫タグの ID を返します。
	/// </summary>
	/// <param name="parentIds">タグ ID と親タグ ID の組</param>
	/// <param name="tagId">起点のタグ ID</param>
	/// <returns>起点を先頭にした ID の一覧</returns>
	public static IReadOnlyList<int> GetSelfAndDescendantIds(IEnumerable<(int TagId, int? ParentTagId)> parentIds, int tagId) {
		var childrenLookup = parentIds
			.Where(x => x.ParentTagId != null)
			.ToLookup(x => x.ParentTagId!.Value, x => x.TagId);
		var result = new List<int> { tagId };
		var visited = new HashSet<int> { tagId };
		var queue = new Queue<int>();
		queue.Enqueue(tagId);
		while (queue.Count > 0) {
			foreach (var child in childrenLookup[queue.Dequeue()]) {
				// 万一循環していても止まるよう、訪問済みは辿らない
				if (visited.Add(child)) {
					result.Add(child);
					queue.Enqueue(child);
				}
			}
		}
		return result;
	}

	/// <summary>
	/// 指定したタグの親として、<paramref name="newParentId"/> を設定できるかを返します。
	/// 自分自身や自分の子孫を親にすると循環するため設定できません。
	/// </summary>
	/// <param name="getParentId">タグ ID から親タグ ID を引く関数（存在しないタグは <c>null</c>）</param>
	/// <param name="tagId">親を変更するタグの ID</param>
	/// <param name="newParentId">新しい親タグの ID。親を外す場合は <c>null</c></param>
	/// <returns>設定できる場合は <c>true</c></returns>
	public static bool CanSetParent(Func<int, int?> getParentId, int tagId, int? newParentId) {
		ArgumentNullException.ThrowIfNull(getParentId);
		var visited = new HashSet<int>();
		for (var current = newParentId; current is { } id; current = getParentId(id)) {
			if (id == tagId || !visited.Add(id)) {
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 指定したタグの祖先を、近い順（親、祖父母…）に返します。
	/// </summary>
	/// <param name="getParentId">タグ ID から親タグ ID を引く関数（存在しないタグは <c>null</c>）</param>
	/// <param name="tagId">起点のタグ ID</param>
	/// <returns>祖先タグの ID の一覧</returns>
	public static IReadOnlyList<int> GetAncestorIds(Func<int, int?> getParentId, int tagId) {
		ArgumentNullException.ThrowIfNull(getParentId);
		var result = new List<int>();
		var visited = new HashSet<int> { tagId };
		for (var current = getParentId(tagId); current is { } id && visited.Add(id); current = getParentId(id)) {
			result.Add(id);
		}
		return result;
	}

	/// <summary>
	/// 項目を、親の直後に子が続く木の順（深さ優先）に並べ替え、各項目の深さを付けて返します。
	/// 親が一覧に含まれない項目は最上位として扱います。兄弟同士は元の順序を保ちます。
	/// </summary>
	/// <typeparam name="T">項目の型</typeparam>
	/// <param name="items">並べ替える項目（兄弟の順序の基準）</param>
	/// <param name="getId">項目からタグ ID を取得する関数</param>
	/// <param name="getParentId">項目から親タグ ID を取得する関数</param>
	/// <returns>木の順に並べた項目と深さ（最上位は 0）</returns>
	public static IReadOnlyList<(T Item, int Depth)> OrderAsTree<T>(IReadOnlyList<T> items, Func<T, int> getId, Func<T, int?> getParentId) {
		ArgumentNullException.ThrowIfNull(items);
		ArgumentNullException.ThrowIfNull(getId);
		ArgumentNullException.ThrowIfNull(getParentId);

		var ids = items.Select(getId).ToHashSet();
		var childrenLookup = items
			.Where(x => getParentId(x) is { } parentId && ids.Contains(parentId))
			.ToLookup(x => getParentId(x)!.Value);
		var result = new List<(T, int)>(items.Count);
		var visited = new HashSet<int>();

		void Visit(T item, int depth) {
			if (!visited.Add(getId(item))) {
				return;
			}
			result.Add((item, depth));
			foreach (var child in childrenLookup[getId(item)]) {
				Visit(child, depth + 1);
			}
		}

		foreach (var item in items.Where(x => getParentId(x) is not { } parentId || !ids.Contains(parentId))) {
			Visit(item, 0);
		}
		// 循環していて最上位から辿れなかった項目も落とさずに最上位として並べる
		foreach (var item in items) {
			Visit(item, 0);
		}
		return result;
	}
}