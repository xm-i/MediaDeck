using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 画像や映像のうち、一覧のサムネイルとして実際に見える範囲に枠を重ね、切り取られる部分を暗くするコントロール。
/// 画像や映像の表示領域と同じ場所・同じ大きさに重ねて使います。
/// </summary>
public sealed partial class ThumbnailVisibleAreaOverlay : UserControl {
	/// <summary>
	/// 画像や映像を表示している範囲の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ImageBoundsProperty =
		DependencyProperty.Register(
			nameof(ImageBounds),
			typeof(Rect),
			typeof(ThumbnailVisibleAreaOverlay),
			new PropertyMetadata(default(Rect), OnVisualPropertyChanged));

	/// <summary>
	/// 一覧で見える範囲の縦横比の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty VisibleAspectRatioProperty =
		DependencyProperty.Register(
			nameof(VisibleAspectRatio),
			typeof(double),
			typeof(ThumbnailVisibleAreaOverlay),
			new PropertyMetadata(double.NaN, OnVisualPropertyChanged));

	/// <summary>
	/// 画像や映像を表示している範囲を、このコントロールの幅と高さを 1 とした割合で取得または設定します。
	/// 表示していない場合は幅と高さを 0 にします。
	/// </summary>
	public Rect ImageBounds {
		get {
			return (Rect)this.GetValue(ImageBoundsProperty);
		}
		set {
			this.SetValue(ImageBoundsProperty, value);
		}
	}

	/// <summary>
	/// 一覧で見える範囲の縦横比（幅 ÷ 高さ）を取得または設定します。枠を出さない場合は <see cref="double.NaN"/> です。
	/// </summary>
	public double VisibleAspectRatio {
		get {
			return (double)this.GetValue(VisibleAspectRatioProperty);
		}
		set {
			this.SetValue(VisibleAspectRatioProperty, value);
		}
	}

	/// <summary>
	/// <see cref="ThumbnailVisibleAreaOverlay"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailVisibleAreaOverlay() {
		this.InitializeComponent();
		this.SizeChanged += (_, _) => this.UpdateFrame();
	}

	private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailVisibleAreaOverlay overlay) {
			overlay.UpdateFrame();
		}
	}

	/// <summary>
	/// 枠と、切り取られる部分の位置と大きさを、画像や映像に合わせます。
	/// </summary>
	private void UpdateFrame() {
		var bounds = this.ImageBounds;
		var width = bounds.Width * this.ActualWidth;
		var height = bounds.Height * this.ActualHeight;
		var (visibleWidth, visibleHeight) = ThumbnailDisplaySelector.GetVisibleSize(width, height, this.VisibleAspectRatio);
		if (visibleWidth <= 0 || visibleHeight <= 0) {
			this.ImageArea.Visibility = Visibility.Collapsed;
			return;
		}

		Canvas.SetLeft(this.ImageArea, bounds.X * this.ActualWidth);
		Canvas.SetTop(this.ImageArea, bounds.Y * this.ActualHeight);
		this.ImageArea.Width = width;
		this.ImageArea.Height = height;
		this.VisibleColumn.Width = new GridLength(visibleWidth);
		this.VisibleRow.Height = new GridLength(visibleHeight);
		this.ImageArea.Visibility = Visibility.Visible;
		// 映像は拡大すると表示領域からはみ出すため、外側には描かない
		this.Clip = new RectangleGeometry { Rect = new Rect(0, 0, this.ActualWidth, this.ActualHeight) };
	}
}