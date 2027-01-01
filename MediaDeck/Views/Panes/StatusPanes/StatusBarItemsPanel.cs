using System.Collections.Generic;
using MediaDeck.Common.Utilities;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.Views.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.StatusPanes;

/// <summary>
/// ステータスバーに、選択中のファイルの情報を 1 行に並べるパネル。
/// 幅が足りないときは、ファイル名などの長さが変わる項目を縮め、それでも入らない項目は右から隠します。
/// </summary>
public sealed partial class StatusBarItemsPanel : Panel {
	/// <summary>
	/// 縮めた項目に残す最小の幅 (px)
	/// </summary>
	private const double MinShrunkWidth = 64;

	/// <summary>
	/// 表示する情報の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ItemsProperty =
		DependencyProperty.Register(
			nameof(Items),
			typeof(IReadOnlyList<StatusBarItem>),
			typeof(StatusBarItemsPanel),
			new PropertyMetadata(null, (d, _) => ((StatusBarItemsPanel)d).UpdateElements()));

	/// <summary>
	/// 項目の間隔の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty SpacingProperty =
		DependencyProperty.Register(
			nameof(Spacing),
			typeof(double),
			typeof(StatusBarItemsPanel),
			new PropertyMetadata(0d, (d, _) => ((StatusBarItemsPanel)d).InvalidateMeasure()));

	private readonly List<MediaCardItemElement> _elements = [];

	/// <summary>
	/// 項目ごとの幅。隠す項目は 0
	/// </summary>
	private double[] _widths = [];

	/// <summary>
	/// 表示する情報（左から表示する順）を取得または設定します。
	/// </summary>
	public IReadOnlyList<StatusBarItem>? Items {
		get {
			return (IReadOnlyList<StatusBarItem>?)this.GetValue(ItemsProperty);
		}

		set {
			this.SetValue(ItemsProperty, value);
		}
	}

	/// <summary>
	/// 項目の間隔 (px) を取得または設定します。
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
		// 縮めないときの幅を測ってから、縮める項目と隠す項目だけを測り直す
		foreach (var child in this.Children) {
			child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
		}
		var naturalWidths = this.Children.Select(x => x.DesiredSize.Width).ToArray();
		this._widths = ShrinkableRowLayout.CalculateWidths(
			availableSize.Width,
			this.Spacing,
			MinShrunkWidth,
			naturalWidths.Select((x, i) => new ShrinkableRowItem(x, this.Items is { } items && i < items.Count && items[i].CanShrink)).ToArray());

		var width = 0d;
		var height = 0d;
		for (var i = 0; i < this._widths.Length; i++) {
			var child = this.Children[i];
			height = Math.Max(height, child.DesiredSize.Height);
			if (this._widths[i] < naturalWidths[i]) {
				child.Measure(new Size(this._widths[i], this._widths[i] > 0 ? availableSize.Height : 0));
			}
			if (this._widths[i] > 0) {
				width += (i == 0 ? 0 : this.Spacing) + child.DesiredSize.Width;
			}
		}
		return new Size(width, height);
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		var offset = 0d;
		for (var i = 0; i < this._widths.Length; i++) {
			var child = this.Children[i];
			if (this._widths[i] <= 0) {
				child.Arrange(new Rect(offset, 0, 0, 0));
				continue;
			}
			// 測ったときと同じ幅を渡す。省略後の文字の幅まで狭めると、もう一度省略されて文字がさらに減ることがあるため
			child.Arrange(new Rect(offset, 0, this._widths[i], finalSize.Height));
			offset += child.DesiredSize.Width + this.Spacing;
		}
		return finalSize;
	}

	/// <summary>
	/// 表示する情報を部品に反映します。項目の並びが前と同じときは、部品を作り直さずに文字だけを書き換えます。
	/// </summary>
	private void UpdateElements() {
		var items = this.Items ?? [];
		if (!this._elements.Select(x => x.ItemId).SequenceEqual(items.Select(x => x.ItemId))) {
			this._elements.Clear();
			this.Children.Clear();
			foreach (var item in items) {
				var element = new MediaCardItemElement(item.ItemId, item.IsPrimary ? "MediaCardNameTextStyle" : "MediaCardInfoTextStyle", "MediaCardInfoIconStyle");
				element.Element.VerticalAlignment = VerticalAlignment.Center;
				this._elements.Add(element);
				this.Children.Add(element.Element);
			}
		}
		for (var i = 0; i < items.Count; i++) {
			this._elements[i].Update(items[i].Content);
			ToolTipService.SetToolTip(this._elements[i].Element, items[i].ToolTip);
		}
	}
}