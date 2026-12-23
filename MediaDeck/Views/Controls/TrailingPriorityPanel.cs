using MediaDeck.Common.Utilities;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 2 つの子要素を左から詰めて横に並べ、幅が足りないときは 1 つ目だけを縮めるパネルです。
/// </summary>
/// <remarks>
/// <c>Grid</c> の <c>Auto</c> 列では、2 つ目だけで幅を超えたときに省略記号が付かず途中で切れるため、専用のパネルにしています。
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
	/// 子要素の間隔 (px)。どちらかの幅が 0 のときは空けません。
	/// </summary>
	public double Spacing {
		get {
			return (double)this.GetValue(SpacingProperty);
		}
		set {
			this.SetValue(SpacingProperty, value);
		}
	}

	/// <summary>
	/// 幅が足りないときに縮める要素 (1 つ目の子要素)。
	/// </summary>
	private UIElement Leading {
		get {
			return this.Children[0];
		}
	}

	/// <summary>
	/// 幅を優先して確保する要素 (2 つ目の子要素)。
	/// </summary>
	private UIElement Trailing {
		get {
			return this.Children[1];
		}
	}

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		// 後ろの要素を先に測って幅を確保し、残りを前の要素に渡す
		this.Trailing.Measure(availableSize);
		var trailingSize = this.Trailing.DesiredSize;
		var leadingWidth = TrailingPriorityLayout.GetLeadingWidth(availableSize.Width, trailingSize.Width, this.Spacing);
		this.Leading.Measure(new Size(leadingWidth, availableSize.Height));
		var leadingSize = this.Leading.DesiredSize;

		var width = trailingSize.Width > 0
			? TrailingPriorityLayout.GetTrailingOffset(leadingSize.Width, this.Spacing) + trailingSize.Width
			: leadingSize.Width;
		return new Size(width, Math.Max(leadingSize.Height, trailingSize.Height));
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		// 前の要素には測ったときと同じ幅を渡す。省略後の文字の幅まで狭めると、もう一度省略されて文字がさらに減ることがあるため
		var leadingWidth = TrailingPriorityLayout.GetLeadingWidth(finalSize.Width, this.Trailing.DesiredSize.Width, this.Spacing);
		this.Leading.Arrange(new Rect(0, 0, leadingWidth, finalSize.Height));

		var trailingOffset = TrailingPriorityLayout.GetTrailingOffset(this.Leading.DesiredSize.Width, this.Spacing);
		this.Trailing.Arrange(new Rect(trailingOffset, 0, Math.Max(0, finalSize.Width - trailingOffset), finalSize.Height));
		return finalSize;
	}
}