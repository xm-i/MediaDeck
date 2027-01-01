namespace MediaDeck.Common.Extensions;

/// <summary>
/// <see cref="Random"/> の拡張メソッド。
/// </summary>
public static class RandomEx {
	/// <summary>
	/// 位置をランダムに選びます。ほかに選べるものがあれば、今の位置は選びません。
	/// </summary>
	/// <param name="random">乱数。</param>
	/// <param name="count">件数。</param>
	/// <param name="currentIndex">今の位置（0 始まり）。ない場合は負の値。</param>
	/// <returns>選んだ位置（0 始まり）。件数が 0 の場合は -1。</returns>
	public static int NextOtherIndex(this Random random, int count, int currentIndex) {
		ArgumentNullException.ThrowIfNull(random);
		if (count <= 1) {
			return count - 1;
		}
		if (currentIndex < 0 || currentIndex >= count) {
			return random.Next(count);
		}
		var index = random.Next(count - 1);
		return index >= currentIndex ? index + 1 : index;
	}

	/// <summary>
	/// 一覧から 1 件をランダムに選びます。ほかに選べるものがあれば、今のものは選びません。
	/// </summary>
	/// <typeparam name="T">一覧の要素の型。</typeparam>
	/// <param name="random">乱数。</param>
	/// <param name="items">一覧。</param>
	/// <param name="isCurrent">今のものかどうかを判定する関数。</param>
	/// <returns>選んだもの。一覧が空の場合は null。</returns>
	public static T? NextOther<T>(this Random random, IReadOnlyList<T> items, Func<T, bool> isCurrent) where T : class {
		ArgumentNullException.ThrowIfNull(items);
		ArgumentNullException.ThrowIfNull(isCurrent);
		var currentIndex = 0;
		while (currentIndex < items.Count && !isCurrent(items[currentIndex])) {
			currentIndex++;
		}
		var index = random.NextOtherIndex(items.Count, currentIndex);
		return index < 0 ? null : items[index];
	}
}