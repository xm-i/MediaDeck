namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 重複グループ内のファイルを比較し、残す候補を選ぶ手がかりになる値に印を付けます。
/// </summary>
public static class DuplicateFileHighlighter {
	/// <summary>
	/// 最大値を持つ要素に印を付けます。すべて同じ値の場合や要素が 1 つ以下の場合は、どれにも印を付けません。
	/// </summary>
	/// <typeparam name="T">比較する値の型</typeparam>
	/// <param name="values">比較する値</param>
	/// <returns>各要素に印を付けるかどうか</returns>
	public static bool[] MarkLargest<T>(IReadOnlyList<T> values) where T : IComparable<T> {
		return Mark(values, preferLarger: true);
	}

	/// <summary>
	/// 最小値を持つ要素に印を付けます。すべて同じ値の場合や要素が 1 つ以下の場合は、どれにも印を付けません。
	/// </summary>
	/// <typeparam name="T">比較する値の型</typeparam>
	/// <param name="values">比較する値</param>
	/// <returns>各要素に印を付けるかどうか</returns>
	public static bool[] MarkSmallest<T>(IReadOnlyList<T> values) where T : IComparable<T> {
		return Mark(values, preferLarger: false);
	}

	/// <summary>
	/// 最大値または最小値を持つ要素に印を付けます。
	/// </summary>
	/// <typeparam name="T">比較する値の型</typeparam>
	/// <param name="values">比較する値</param>
	/// <param name="preferLarger">最大値に印を付ける場合は true、最小値の場合は false</param>
	/// <returns>各要素に印を付けるかどうか</returns>
	private static bool[] Mark<T>(IReadOnlyList<T> values, bool preferLarger) where T : IComparable<T> {
		var result = new bool[values.Count];
		if (values.Count < 2) {
			return result;
		}

		var best = values[0];
		var allSame = true;
		for (var i = 1; i < values.Count; i++) {
			var compared = values[i].CompareTo(best);
			if (compared != 0) {
				allSame = false;
			}
			if (preferLarger ? compared > 0 : compared < 0) {
				best = values[i];
			}
		}

		if (allSame) {
			return result;
		}

		for (var i = 0; i < values.Count; i++) {
			result[i] = values[i].CompareTo(best) == 0;
		}
		return result;
	}
}