using System.Numerics;

namespace MediaDeck.Core.Services.DuplicateFileDetector;

/// <summary>
/// 知覚ハッシュの近い画像をグループにまとめる計算をまとめたクラス。
/// </summary>
public static class SimilarImageGrouper {
	/// <summary>
	/// 知覚ハッシュの最大のハミング距離（64 ビット）
	/// </summary>
	public const int MaxDistance = 64;

	/// <summary>
	/// 2 つの知覚ハッシュの違うビット数（ハミング距離）を求めます。
	/// </summary>
	/// <param name="a">知覚ハッシュ</param>
	/// <param name="b">知覚ハッシュ</param>
	/// <returns>違うビット数（0 なら同じ）</returns>
	public static int Distance(long a, long b) {
		return BitOperations.PopCount(unchecked((ulong)(a ^ b)));
	}

	/// <summary>
	/// 違いがしきい値以下のもの同士をつないで、つながったまとまりごとにグループにします。
	/// </summary>
	/// <param name="items">ID と知覚ハッシュ</param>
	/// <param name="maxDistance">似ているとみなす最大の違うビット数</param>
	/// <returns>2 件以上のグループごとの ID</returns>
	public static IReadOnlyList<IReadOnlyList<long>> Group(IReadOnlyList<(long Id, long Hash)> items, int maxDistance) {
		ArgumentNullException.ThrowIfNull(items);
		var parent = new int[items.Count];
		for (var i = 0; i < parent.Length; i++) {
			parent[i] = i;
		}

		int Find(int x) {
			while (parent[x] != x) {
				parent[x] = parent[parent[x]];
				x = parent[x];
			}
			return x;
		}

		for (var i = 0; i < items.Count; i++) {
			var hash = items[i].Hash;
			for (var j = i + 1; j < items.Count; j++) {
				if (Distance(hash, items[j].Hash) > maxDistance) {
					continue;
				}
				var rootI = Find(i);
				var rootJ = Find(j);
				if (rootI != rootJ) {
					parent[rootJ] = rootI;
				}
			}
		}

		return Enumerable.Range(0, items.Count)
			.GroupBy(Find)
			.Where(g => g.Count() > 1)
			.Select(g => (IReadOnlyList<long>)g.Select(i => items[i].Id).ToList())
			.ToList();
	}
}