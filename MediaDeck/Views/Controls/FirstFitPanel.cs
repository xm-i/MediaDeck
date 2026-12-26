using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 子要素のうち、幅に収まる最初の 1 つだけを出すパネルです。どれも収まらないときは、最後の 1 つを出します。
/// </summary>
/// <remarks>
/// 同じ内容を、長い書き方から短い書き方の順に並べて使います。
/// </remarks>
public sealed partial class FirstFitPanel : Panel {
	/// <summary>
	/// 出す子要素
	/// </summary>
	private UIElement? _shown;

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		this._shown = null;
		var last = this.Children.LastOrDefault();
		foreach (var child in this.Children) {
			// 最後の 1 つは、収まらないときに省略記号を付けられるように、実際の幅で測る
			child.Measure(child == last ? availableSize : new Size(double.PositiveInfinity, availableSize.Height));
			if (this._shown is null && (child == last || child.DesiredSize.Width <= availableSize.Width)) {
				this._shown = child;
			}
		}
		return this._shown?.DesiredSize ?? default;
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		foreach (var child in this.Children) {
			child.Arrange(child == this._shown ? new Rect(0, 0, finalSize.Width, finalSize.Height) : new Rect(0, 0, 0, 0));
		}
		return finalSize;
	}
}