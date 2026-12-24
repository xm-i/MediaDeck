using System.Collections.Generic;
using MediaDeck.Common.Utilities;
using MediaDeck.ViewModels.ImageComparison;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.ImageComparison;

/// <summary>
/// 比較する画像のタイルを、画像がいちばん大きく映る列数で、同じ大きさに並べるパネルです。
/// </summary>
public sealed partial class ImageComparisonTilePanel : Panel {
	/// <summary>
	/// 各タイルで、画像の下の説明に使う高さの目安を取得または設定します。列数を決めるときに使います。
	/// </summary>
	public double CaptionHeight {
		get;
		set;
	}

	/// <summary>
	/// タイルの間隔を取得または設定します。
	/// </summary>
	public double Spacing {
		get;
		set;
	}

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		var size = new Size(ToFinite(availableSize.Width), ToFinite(availableSize.Height));
		var (width, height) = ComparisonTileLayout.GetTileSize(this.Children.Count, this.SelectColumnCount(size), size.Width, size.Height, this.Spacing);
		foreach (var child in this.Children) {
			child.Measure(new Size(width, height));
		}
		return size;
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		var columns = this.SelectColumnCount(finalSize);
		var (width, height) = ComparisonTileLayout.GetTileSize(this.Children.Count, columns, finalSize.Width, finalSize.Height, this.Spacing);
		for (var i = 0; i < this.Children.Count; i++) {
			var x = i % columns * (width + this.Spacing);
			var y = i / columns * (height + this.Spacing);
			this.Children[i].Arrange(new Rect(x, y, width, height));
		}
		return finalSize;
	}

	/// <summary>
	/// 画像がいちばん大きく映る列数を選びます。
	/// </summary>
	/// <param name="size">並べる領域の大きさ。</param>
	/// <returns>列数。</returns>
	private int SelectColumnCount(Size size) {
		var aspectRatios = new List<double>(this.Children.Count);
		foreach (var child in this.Children) {
			aspectRatios.Add(child is ContentPresenter { Content: ImageComparisonItemViewModel item } ? item.AspectRatio : 1);
		}
		return ComparisonTileLayout.SelectColumnCount(aspectRatios, size.Width, size.Height, this.CaptionHeight, this.Spacing);
	}

	/// <summary>
	/// 大きさの制限がないときは 0 として扱います。画面いっぱいに並べるためのパネルなので、制限がない場所では使いません。
	/// </summary>
	/// <param name="length">使える長さ。</param>
	/// <returns>有限の長さ。</returns>
	private static double ToFinite(double length) {
		return double.IsFinite(length) ? length : 0;
	}
}