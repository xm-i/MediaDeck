using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Image.Views;

/// <summary>
/// 詳細ビューアの画像プレビュー。ホイールで拡大縮小、ドラッグで移動、ダブルクリックで全体表示と等倍を切り替えます。
/// </summary>
public sealed partial class ImageDetailViewerPreviewControlView : ImageDetailViewerPreviewControlViewUserControl {
	private const double WheelZoomStep = 1.25;
	private const double MaxZoomFactor = 32.0;
	private const double DoubleTapFallbackZoom = 2.0;
	private const double ZoomTolerance = 0.01;
	private const int WheelDeltaPerNotch = 120;

	private uint? _dragPointerId;
	private Point _dragStartPoint;
	private double _dragStartTranslateX;
	private double _dragStartTranslateY;

	/// <summary>
	/// <see cref="ImageDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ImageDetailViewerPreviewControlView() {
		this.InitializeComponent();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (newViewModel == null) {
			this.PreviewImage.Source = null;
		}
		this.ResetZoom();
		this.Bindings.Update();
	}

	/// <summary>
	/// 現在の拡大率（1 が全体表示）を取得します。
	/// </summary>
	private double ZoomFactor {
		get {
			return this.ImageTransform.ScaleX;
		}
	}

	/// <summary>
	/// 画像の読み込み完了時に全体表示へ戻します。
	/// </summary>
	private void PreviewImage_ImageOpened(object sender, RoutedEventArgs e) {
		this.ResetZoom();
	}

	/// <summary>
	/// 表示領域のサイズ変更時に、はみ出しを抑えるようクリップと位置を更新します。
	/// </summary>
	private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.Viewport.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
		this.ClampTranslation();
	}

	/// <summary>
	/// ホイールでカーソル位置を中心に拡大縮小します。
	/// </summary>
	private void Viewport_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		var point = e.GetCurrentPoint(this.Viewport);
		var delta = point.Properties.MouseWheelDelta;
		if (delta == 0 || point.Properties.IsHorizontalMouseWheel) {
			return;
		}
		// 詳細ビューア側のホイール操作（前後のファイルへの移動）には渡さない
		e.Handled = true;
		var factor = Math.Pow(WheelZoomStep, (double)delta / WheelDeltaPerNotch);
		this.ZoomAt(this.ZoomFactor * factor, point.Position);
	}

	/// <summary>
	/// 拡大中に左ボタンで押したとき、ドラッグでの移動を始めます。
	/// </summary>
	private void Viewport_PointerPressed(object sender, PointerRoutedEventArgs e) {
		var point = e.GetCurrentPoint(this.Viewport);
		if (!point.Properties.IsLeftButtonPressed || this.ZoomFactor <= 1 + ZoomTolerance) {
			return;
		}
		if (this.Viewport.CapturePointer(e.Pointer)) {
			this._dragPointerId = e.Pointer.PointerId;
			this._dragStartPoint = point.Position;
			this._dragStartTranslateX = this.ImageTransform.TranslateX;
			this._dragStartTranslateY = this.ImageTransform.TranslateY;
			this.ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeAll);
			e.Handled = true;
		}
	}

	/// <summary>
	/// ドラッグ中はポインターの移動量だけ画像を動かします。
	/// </summary>
	private void Viewport_PointerMoved(object sender, PointerRoutedEventArgs e) {
		if (this._dragPointerId != e.Pointer.PointerId) {
			return;
		}
		var position = e.GetCurrentPoint(this.Viewport).Position;
		this.ImageTransform.TranslateX = this._dragStartTranslateX + (position.X - this._dragStartPoint.X);
		this.ImageTransform.TranslateY = this._dragStartTranslateY + (position.Y - this._dragStartPoint.Y);
		this.ClampTranslation();
		e.Handled = true;
	}

	/// <summary>
	/// ボタンを離したらドラッグを終えます。
	/// </summary>
	private void Viewport_PointerReleased(object sender, PointerRoutedEventArgs e) {
		if (this._dragPointerId != e.Pointer.PointerId) {
			return;
		}
		this.Viewport.ReleasePointerCapture(e.Pointer);
		this.EndDrag();
		e.Handled = true;
	}

	/// <summary>
	/// キャプチャを失ったらドラッグを終えます。
	/// </summary>
	private void Viewport_PointerCaptureLost(object sender, PointerRoutedEventArgs e) {
		if (this._dragPointerId == e.Pointer.PointerId) {
			this.EndDrag();
		}
	}

	/// <summary>
	/// ダブルクリックで全体表示と等倍（画像の 1 ピクセルを画面の 1 ピクセルで表示）を切り替えます。
	/// 画像が表示領域より小さく等倍が全体表示より小さくなる場合は 2 倍に拡大します。
	/// </summary>
	private void Viewport_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		if (this.ZoomFactor > 1 + ZoomTolerance) {
			this.ResetZoom();
			return;
		}
		var actualSize = this.GetActualPixelZoomFactor();
		var target = actualSize > 1 + ZoomTolerance ? actualSize : DoubleTapFallbackZoom;
		this.ZoomAt(target, e.GetPosition(this.Viewport));
	}

	/// <summary>
	/// 指定した拡大率に、表示領域上の指定位置を中心として拡大縮小します。全体表示より小さくはしません。
	/// </summary>
	/// <param name="zoomFactor">拡大率（1 が全体表示）。</param>
	/// <param name="anchor">拡大縮小の中心にする表示領域上の位置。</param>
	private void ZoomAt(double zoomFactor, Point anchor) {
		var oldZoom = this.ZoomFactor;
		var newZoom = Math.Clamp(zoomFactor, 1.0, Math.Max(MaxZoomFactor, this.GetActualPixelZoomFactor()));
		if (Math.Abs(newZoom - oldZoom) < double.Epsilon) {
			return;
		}

		// 拡大縮小の前後で、カーソルの下にある画像上の点が動かないよう移動量を合わせる
		var centerX = this.Viewport.ActualWidth / 2;
		var centerY = this.Viewport.ActualHeight / 2;
		var localX = (anchor.X - centerX - this.ImageTransform.TranslateX) / oldZoom;
		var localY = (anchor.Y - centerY - this.ImageTransform.TranslateY) / oldZoom;
		this.ImageTransform.ScaleX = newZoom;
		this.ImageTransform.ScaleY = newZoom;
		this.ImageTransform.TranslateX = anchor.X - centerX - (localX * newZoom);
		this.ImageTransform.TranslateY = anchor.Y - centerY - (localY * newZoom);
		this.ClampTranslation();
	}

	/// <summary>
	/// 全体表示に戻します。
	/// </summary>
	private void ResetZoom() {
		this.EndDrag();
		this.ImageTransform.ScaleX = 1;
		this.ImageTransform.ScaleY = 1;
		this.ImageTransform.TranslateX = 0;
		this.ImageTransform.TranslateY = 0;
	}

	/// <summary>
	/// 拡大した画像の端が表示領域の内側に入り込まないよう、移動量を制限します。
	/// </summary>
	private void ClampTranslation() {
		var zoom = this.ZoomFactor;
		var maxX = Math.Max(0, ((this.PreviewImage.ActualWidth * zoom) - this.Viewport.ActualWidth) / 2);
		var maxY = Math.Max(0, ((this.PreviewImage.ActualHeight * zoom) - this.Viewport.ActualHeight) / 2);
		this.ImageTransform.TranslateX = Math.Clamp(this.ImageTransform.TranslateX, -maxX, maxX);
		this.ImageTransform.TranslateY = Math.Clamp(this.ImageTransform.TranslateY, -maxY, maxY);
	}

	/// <summary>
	/// 等倍表示（画像の 1 ピクセルを画面の 1 ピクセルで表示）になる拡大率を取得します。求められない場合は 1 を返します。
	/// </summary>
	/// <returns>全体表示を 1 としたときの等倍の拡大率。</returns>
	private double GetActualPixelZoomFactor() {
		if (this.PreviewImage.Source is not BitmapSource bitmap || bitmap.PixelWidth <= 0 || bitmap.PixelHeight <= 0) {
			return 1;
		}
		var displayedLongSide = Math.Max(this.PreviewImage.ActualWidth, this.PreviewImage.ActualHeight);
		if (displayedLongSide <= 0) {
			return 1;
		}
		var rasterizationScale = this.XamlRoot?.RasterizationScale ?? 1.0;
		// EXIF の向きで縦横が入れ替わっても同じ値になるよう、長辺どうしで比べる
		var pixelLongSide = Math.Max(bitmap.PixelWidth, bitmap.PixelHeight);
		return pixelLongSide / (displayedLongSide * rasterizationScale);
	}

	/// <summary>
	/// ドラッグの状態とカーソルを元に戻します。
	/// </summary>
	private void EndDrag() {
		this._dragPointerId = null;
		this.ProtectedCursor = null;
	}
}

/// <summary>
/// <see cref="ImageDetailViewerPreviewControlView"/> の基底クラス。
/// </summary>
public class ImageDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel> {
}