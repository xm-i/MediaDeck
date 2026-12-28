using MediaDeck.Common.Utilities;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 子要素を左から詰めて横に並べ、幅が足りないときは前の要素から縮めるパネルです。
/// </summary>
/// <remarks>
/// <c>Grid</c> の <c>Auto</c> 列では、後ろの要素だけで幅を超えたときに省略記号が付かず途中で切れるため、専用のパネルにしています。
/// </remarks>
public sealed partial class TrailingPriorityPanel : Panel {
	/// <summary>
	/// 子要素の間隔の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty SpacingProperty =
		DependencyProperty.Register(
			nameof(Spacing),
			typeof(double),
			typeof(TrailingPriorityPanel),
			new PropertyMetadata(0d, (d, _) => ((TrailingPriorityPanel)d).InvalidateMeasure()));

	/// <summary>
	/// 子要素の間隔 (px)。幅が 0 の要素の前後では空けません。
	/// </summary>
	public double Spacing {
		get {
			return (double)this.GetValue(SpacingProperty);
		}
		set {
			this.SetValue(SpacingProperty, value);
		}
	}

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		// 後ろの要素から順に測って幅を確保し、残りを前の要素に渡す
		var remainingWidth = availableSize.Width;
		var height = 0d;
		for (var i = this.Children.Count - 1; i >= 0; i--) {
			var child = this.Children[i];
			child.Measure(new Size(remainingWidth, availableSize.Height));
			height = Math.Max(height, child.DesiredSize.Height);
			remainingWidth = TrailingPriorityLayout.GetLeadingWidth(remainingWidth, child.DesiredSize.Width, this.Spacing);
		}

		var width = 0d;
		foreach (var child in this.Children) {
			if (child.DesiredSize.Width > 0) {
				width = TrailingPriorityLayout.GetTrailingOffset(width, this.Spacing) + child.DesiredSize.Width;
			}
		}
		return new Size(width, height);
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		var measuredWidths = new double[this.Children.Count];
		var remainingWidth = finalSize.Width;
		for (var i = measuredWidths.Length - 1; i >= 0; i--) {
			measuredWidths[i] = remainingWidth;
			remainingWidth = TrailingPriorityLayout.GetLeadingWidth(remainingWidth, this.Children[i].DesiredSize.Width, this.Spacing);
		}

		var usedWidth = 0d;
		for (var i = 0; i < measuredWidths.Length; i++) {
			var child = this.Children[i];
			var offset = child.DesiredSize.Width > 0 ? TrailingPriorityLayout.GetTrailingOffset(usedWidth, this.Spacing) : usedWidth;
			// 測ったときと同じ幅を渡す。省略後の文字の幅まで狭めると、もう一度省略されて文字がさらに減ることがあるため
			var width = i < measuredWidths.Length - 1 ? measuredWidths[i] : Math.Max(0, finalSize.Width - offset);
			child.Arrange(new Rect(offset, 0, width, finalSize.Height));
			usedWidth = offset + child.DesiredSize.Width;
		}
		return finalSize;
	}
}