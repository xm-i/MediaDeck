using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 幅に応じて列数が変わる、等幅の列に項目を並べるレイアウト（<see cref="ItemsRepeater"/> 用）。
/// </summary>
/// <remarks>
/// 折り返さないと 1 列に収まらない項目は、その項目だけ行全体を使う。
/// 行の高さは、その行でいちばん高い項目に合わせる。
/// すべての項目を測るため、項目数の少ない一覧だけに使うこと。
/// </remarks>
public sealed partial class AdaptiveTileLayout : NonVirtualizingLayout {
	/// <summary>
	/// 端数の丸めで列に収まらないと判定しないための許容誤差。
	/// </summary>
	private const double WidthTolerance = 0.5;

	/// <summary>
	/// 1 列に確保する最小の幅。
	/// </summary>
	public double MinColumnWidth {
		get;
		set;
	} = 150;

	/// <summary>
	/// 最大の列数。
	/// </summary>
	public int MaxColumns {
		get;
		set;
	} = 2;

	/// <summary>
	/// 列の間隔。
	/// </summary>
	public double ColumnSpacing {
		get;
		set;
	}

	/// <summary>
	/// 行の間隔。
	/// </summary>
	public double RowSpacing {
		get;
		set;
	}

	/// <inheritdoc />
	protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize) {
		var children = context.Children;
		var bounds = new Rect[children.Count];
		context.LayoutState = bounds;

		var hasWidth = double.IsFinite(availableSize.Width);
		var columns = hasWidth ? this.GetColumnCount(availableSize.Width) : 1;
		var columnWidth = hasWidth
			? Math.Max(0, (availableSize.Width - (this.ColumnSpacing * (columns - 1))) / columns)
			: double.PositiveInfinity;

		var column = 0;
		var top = 0.0;
		var rowHeight = 0.0;
		var maxWidth = 0.0;
		for (var i = 0; i < children.Count; i++) {
			var child = children[i];
			var isFullRow = columns == 1 || !FitsInColumn(child, columnWidth);
			if (column > 0 && (isFullRow || column >= columns)) {
				top += rowHeight + this.RowSpacing;
				column = 0;
				rowHeight = 0;
			}
			var width = isFullRow ? availableSize.Width : columnWidth;
			child.Measure(new Size(width, double.PositiveInfinity));
			var arrangeWidth = hasWidth ? width : child.DesiredSize.Width;
			var left = column == 0 ? 0 : column * (columnWidth + this.ColumnSpacing);
			bounds[i] = new Rect(left, top, arrangeWidth, child.DesiredSize.Height);
			maxWidth = Math.Max(maxWidth, arrangeWidth);
			rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
			column = isFullRow ? columns : column + 1;
		}

		return new Size(hasWidth ? availableSize.Width : maxWidth, top + rowHeight);
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize) {
		if (context.LayoutState is Rect[] bounds) {
			var children = context.Children;
			for (var i = 0; i < Math.Min(children.Count, bounds.Length); i++) {
				children[i].Arrange(bounds[i]);
			}
		}
		return finalSize;
	}

	/// <summary>
	/// 使える幅に並べられる列数を返します。
	/// </summary>
	/// <param name="availableWidth">使える幅。</param>
	/// <returns>1 以上、<see cref="MaxColumns"/> 以下の列数。</returns>
	private int GetColumnCount(double availableWidth) {
		var columns = (int)Math.Floor((availableWidth + this.ColumnSpacing) / (this.MinColumnWidth + this.ColumnSpacing));
		return Math.Clamp(columns, 1, Math.Max(1, this.MaxColumns));
	}

	/// <summary>
	/// 項目を折り返さずに 1 列の幅へ収められるかどうかを返します。
	/// </summary>
	/// <param name="child">対象の項目。</param>
	/// <param name="columnWidth">1 列の幅。</param>
	/// <returns>1 列に収まる場合は <see langword="true"/>。</returns>
	private static bool FitsInColumn(UIElement child, double columnWidth) {
		child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		return child.DesiredSize.Width <= columnWidth + WidthTolerance;
	}
}