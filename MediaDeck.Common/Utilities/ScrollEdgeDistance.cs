namespace MediaDeck.Common.Utilities;

/// <summary>
/// 一覧の先頭側と末尾側に、あとどれだけスクロールできるか (px) を表します。スクロールできない方向は 0 になります。
/// </summary>
/// <param name="Leading">先頭側 (上または左) へスクロールできる量 (px)</param>
/// <param name="Trailing">末尾側 (下または右) へスクロールできる量 (px)</param>
public readonly record struct ScrollEdgeDistance(double Leading, double Trailing) {
	/// <summary>
	/// スクロールできるとみなす最小の量 (px)。小数の計算誤差で、端にいるのにスクロールできると判定するのを防ぎます。
	/// </summary>
	private const double MinimumDistance = 0.5;

	/// <summary>
	/// 項目の数で位置を表す一覧で、位置の先頭に必ず足される数 (余白の分と見出しの分で 1 つずつ)。
	/// </summary>
	/// <remarks>
	/// 余白も見出しも無い一覧では、一番上にいても位置が 0 ではなくこの値になります。
	/// </remarks>
	private const double ReservedItemCount = 2;

	/// <summary>
	/// 位置がピクセルで表される一覧の、端までの距離を計算します。
	/// </summary>
	/// <param name="offset">現在のスクロール位置 (px)</param>
	/// <param name="scrollableLength">スクロール位置の最大値 (px)</param>
	/// <returns>端までの距離</returns>
	public static ScrollEdgeDistance FromPixels(double offset, double scrollableLength) {
		// 中身や表示領域の大きさが変わった直後は、位置が最大値を超えていることがあるため範囲内に収める
		var length = Math.Max(0, scrollableLength);
		var position = Math.Clamp(offset, 0, length);
		return new(Normalize(position), Normalize(length - position));
	}

	/// <summary>
	/// 位置が項目の数で表される一覧 (<c>ListBox</c> の既定のパネルなど) の、端までの距離を計算します。
	/// </summary>
	/// <param name="offset">現在のスクロール位置 (項目の数)。一番上でも 0 にはならない</param>
	/// <param name="scrollableLength">スクロール位置の最大値 (項目の数)。スクロールできない一覧でも 0 にはならない</param>
	/// <param name="viewportItemCount">表示領域に収まっている項目の数</param>
	/// <param name="viewportLength">表示領域の長さ (px)</param>
	/// <returns>端までの距離</returns>
	public static ScrollEdgeDistance FromItems(double offset, double scrollableLength, double viewportItemCount, double viewportLength) {
		if (!(viewportItemCount > 0)) {
			return default;
		}
		var itemLength = viewportLength / viewportItemCount;
		return FromPixels((offset - ReservedItemCount) * itemLength, (scrollableLength - ReservedItemCount) * itemLength);
	}

	/// <summary>
	/// スクロールできるとみなせない量を 0 にそろえます。
	/// </summary>
	/// <param name="distance">端までの距離 (px)</param>
	/// <returns>0 以上の距離</returns>
	private static double Normalize(double distance) {
		return distance >= MinimumDistance ? distance : 0;
	}
}