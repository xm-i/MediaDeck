using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 子要素を、幅いっぱいに並べるパネルです。
/// 1 段に収まるときは、それぞれの内容に必要な幅に余りを均等に加えて並べます。収まらないときは、同じ幅の列にそろえて次の段に折り返します。
/// </summary>
public sealed partial class FilledWrapPanel : Panel {
	/// <summary>
	/// 1 段に並べる数。
	/// </summary>
	private int _columnCount = 1;

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		var totalWidth = 0d;
		var maxWidth = 0d;
		var rowHeight = 0d;
		foreach (var child in this.Children) {
			child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			totalWidth += child.DesiredSize.Width;
			maxWidth = Math.Max(maxWidth, child.DesiredSize.Width);
			rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
		}
		this._columnCount = GetColumnCount(this.Children.Count, totalWidth, maxWidth, availableSize.Width);
		return new Size(Math.Min(totalWidth, availableSize.Width), rowHeight * this.GetRowCount());
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		var count = this.Children.Count;
		if (count == 0) {
			return finalSize;
		}
		var rowCount = this.GetRowCount();
		var rowHeight = finalSize.Height / rowCount;
		var extraWidth = (finalSize.Width - this.Children.Sum(x => x.DesiredSize.Width)) / count;
		var x = 0d;
		for (var i = 0; i < count; i++) {
			var child = this.Children[i];
			if (i % this._columnCount == 0) {
				x = 0;
			}
			var width = rowCount == 1 ? Math.Max(0, child.DesiredSize.Width + extraWidth) : finalSize.Width / this._columnCount;
			child.Arrange(new Rect(x, i / this._columnCount * rowHeight, width, rowHeight));
			x += width;
		}
		return finalSize;
	}

	/// <summary>
	/// 段の数を求めます。
	/// </summary>
	/// <returns>段の数。</returns>
	private int GetRowCount() {
		return (this.Children.Count + this._columnCount - 1) / this._columnCount;
	}

	/// <summary>
	/// 1 段に並べる数を求めます。折り返すときは、段ごとの数がなるべくそろうように、段の数を増やしながら収まる並べ方を探します。
	/// </summary>
	/// <param name="count">子要素の数。</param>
	/// <param name="totalWidth">すべての子要素に必要な幅の合計。</param>
	/// <param name="maxWidth">最も幅の広い子要素に必要な幅。</param>
	/// <param name="availableWidth">使える幅。</param>
	/// <returns>1 段に並べる数（1 以上）。</returns>
	private static int GetColumnCount(int count, double totalWidth, double maxWidth, double availableWidth) {
		if (totalWidth <= availableWidth) {
			return Math.Max(1, count);
		}
		for (var rowCount = 2; rowCount < count; rowCount++) {
			var columnCount = (count + rowCount - 1) / rowCount;
			if (maxWidth * columnCount <= availableWidth) {
				return columnCount;
			}
		}
		return 1;
	}
}