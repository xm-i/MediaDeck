namespace MediaDeck.Common.Utilities;

/// <summary>
/// 前後に並べた要素のうち、後ろの要素の幅を優先して確保する配置の計算です。幅が足りない分は前の要素が縮みます。
/// 3 つ以上の要素は、後ろから順に繰り返して計算します。
/// </summary>
public static class TrailingPriorityLayout {
	/// <summary>
	/// 前の要素が使える幅を計算します。
	/// </summary>
	/// <param name="availableWidth">全体で使える幅 (px)</param>
	/// <param name="trailingWidth">後ろの要素の幅 (px)。表示するものが無い場合は 0</param>
	/// <param name="spacing">2 つの要素の間隔 (px)</param>
	/// <returns>前の要素が使える幅 (px)。後ろの要素だけで埋まる場合は 0</returns>
	public static double GetLeadingWidth(double availableWidth, double trailingWidth, double spacing) {
		return trailingWidth > 0 ? Math.Max(0, availableWidth - trailingWidth - spacing) : availableWidth;
	}

	/// <summary>
	/// 後ろの要素を置く位置を計算します。
	/// </summary>
	/// <param name="leadingWidth">前の要素の幅 (px)。表示するものが無い場合は 0</param>
	/// <param name="spacing">2 つの要素の間隔 (px)</param>
	/// <returns>左端からの位置 (px)。前の要素が無い場合は間隔も空けずに 0</returns>
	public static double GetTrailingOffset(double leadingWidth, double spacing) {
		return leadingWidth > 0 ? leadingWidth + spacing : 0;
	}
}