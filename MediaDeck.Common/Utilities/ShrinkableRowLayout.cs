namespace MediaDeck.Common.Utilities;

/// <summary>
/// 横 1 行に並べた要素を、使える幅に収める配置の計算です。幅が足りないときは、縮めてよい要素を長いものから縮めます。
/// 縮めてよい要素をすべて最小の幅にしても収まらないときは、後ろの要素から順に隠します。
/// </summary>
public static class ShrinkableRowLayout {
	/// <summary>
	/// 要素ごとの幅を計算します。
	/// </summary>
	/// <param name="availableWidth">全体で使える幅 (px)。制限がない場合は <see cref="double.PositiveInfinity"/></param>
	/// <param name="spacing">要素の間隔 (px)</param>
	/// <param name="minShrunkWidth">縮めた要素に残す最小の幅 (px)。要素が 1 つだけのときは、これより狭くなることがある</param>
	/// <param name="items">要素（左から並べる順）</param>
	/// <returns>要素ごとの幅 (px)。隠す要素は 0</returns>
	public static double[] CalculateWidths(double availableWidth, double spacing, double minShrunkWidth, IReadOnlyList<ShrinkableRowItem> items) {
		ArgumentNullException.ThrowIfNull(items);
		var widths = new double[items.Count];
		if (items.Count == 0 || availableWidth <= 0) {
			return widths;
		}

		var visibleCount = GetVisibleCount(availableWidth, spacing, minShrunkWidth, items);
		var visibleItems = items.Take(visibleCount).ToArray();
		var shrinkableWidth = availableWidth - (spacing * (visibleCount - 1)) - visibleItems.Where(x => !x.CanShrink).Sum(x => x.Width);
		var maxWidth = GetMaxWidth(shrinkableWidth, visibleItems.Where(x => x.CanShrink).Select(x => x.Width));
		for (var i = 0; i < visibleCount; i++) {
			widths[i] = Math.Min(availableWidth, items[i].CanShrink ? Math.Min(items[i].Width, maxWidth) : items[i].Width);
		}
		return widths;
	}

	/// <summary>
	/// 縮めてよい要素を最小の幅にしたときに、先頭から何個まで収まるかを求めます。
	/// </summary>
	/// <param name="availableWidth">全体で使える幅 (px)</param>
	/// <param name="spacing">要素の間隔 (px)</param>
	/// <param name="minShrunkWidth">縮めた要素に残す最小の幅 (px)</param>
	/// <param name="items">要素</param>
	/// <returns>収まる数。1 つも収まらない場合も、先頭の要素は使える幅に切り詰めて見せるため 1</returns>
	private static int GetVisibleCount(double availableWidth, double spacing, double minShrunkWidth, IReadOnlyList<ShrinkableRowItem> items) {
		var usedWidth = 0d;
		for (var i = 0; i < items.Count; i++) {
			usedWidth += (i == 0 ? 0 : spacing) + (items[i].CanShrink ? Math.Min(items[i].Width, minShrunkWidth) : items[i].Width);
			if (usedWidth > availableWidth) {
				return Math.Max(1, i);
			}
		}
		return items.Count;
	}

	/// <summary>
	/// 合計が使える幅に収まる、1 つあたりの幅の上限を求めます。上限より短い要素は縮めずに済みます。
	/// </summary>
	/// <param name="availableWidth">縮めてよい要素の全体で使える幅 (px)</param>
	/// <param name="itemWidths">縮めてよい要素の幅 (px)</param>
	/// <returns>幅の上限 (px)。縮めなくても収まる場合は <see cref="double.PositiveInfinity"/></returns>
	private static double GetMaxWidth(double availableWidth, IEnumerable<double> itemWidths) {
		var remainingWidths = itemWidths.Order().ToArray();
		var remainingWidth = availableWidth;
		for (var i = 0; i < remainingWidths.Length; i++) {
			var evenWidth = remainingWidth / (remainingWidths.Length - i);
			if (remainingWidths[i] > evenWidth) {
				return Math.Max(0, evenWidth);
			}
			remainingWidth -= remainingWidths[i];
		}
		return double.PositiveInfinity;
	}
}