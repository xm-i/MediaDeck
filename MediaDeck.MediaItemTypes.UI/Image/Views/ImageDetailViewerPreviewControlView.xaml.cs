using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Image.Views;

/// <summary>
/// 詳細ビューアの画像プレビュー。300px サムネイル→表示サイズデコード→ズーム時フルサイズの 3 段階読み込みと、
/// ホイール拡大縮小・ドラッグ移動・ダブルクリック等倍切替を提供します。
/// </summary>
public sealed partial class ImageDetailViewerPreviewControlView : ImageDetailViewerPreviewControlViewUserControl, IDeferredDetailPreview {
	private const double WheelZoomStep = 1.25;
	private const double MaxZoomFactor = 32.0;
	private const double DoubleTapFallbackZoom = 2.0;
	private const double ZoomTolerance = 0.01;
	private const int WheelDeltaPerNotch = 120;
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	private uint? _dragPointerId;
	private Point _dragStartPoint;
	private double _dragStartTranslateX;
	private double _dragStartTranslateY;

	private bool _isLoaded;
	private bool _useLayerAAsActive = true;
	private long _loadGeneration;
	private long _stageRequestId;
	private DetailImageDecodePlan? _appliedPlan;
	private DetailImageDecodePlan? _pendingPlan;
	private bool _isFullResolutionRequested;
	private bool _deferHighResOnNextViewModelChange;
	private bool _isHighResDeferred;
	private DispatcherQueueTimer? _resizeDebounceTimer;
	private XamlRoot? _attachedXamlRoot;

	/// <summary>
	/// 現在画面に表示中の画像レイヤーを取得します。
	/// </summary>
	private Microsoft.UI.Xaml.Controls.Image ActiveImageLayer {
		get {
			return this._useLayerAAsActive ? this.ImageLayerA : this.ImageLayerB;
		}
	}

	/// <summary>
	/// 次ステージのバックグラウンド読み込みに使用する非アクティブ画像レイヤーを取得します。
	/// </summary>
	private Microsoft.UI.Xaml.Controls.Image InactiveImageLayer {
		get {
			return this._useLayerAAsActive ? this.ImageLayerB : this.ImageLayerA;
		}
	}

	/// <summary>
	/// <see cref="ImageDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ImageDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <inheritdoc/>
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferHighResOnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ResetZoom();
				this.StopResizeDebounceTimer();
				this.ClearAllImageLayers();
				this.BeginLoadForCurrentViewModel(startStage2Immediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferHighResOnNextViewModelChange = false;
		}
	}

	/// <inheritdoc/>
	public void PromotePreview() {
		if (!this._isHighResDeferred) {
			return;
		}
		this._isHighResDeferred = false;
		if (this._isLoaded && this.ViewModel is { Exists: true }) {
			this.TryStartHighResLoad(this._isFullResolutionRequested);
		}
	}

	/// <summary>
	/// コントロールロード時の初期化処理。未開始の読み込みステージがあれば開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this.AttachXamlRoot();
		if (this.ViewModel is not { } vm) {
			return;
		}

		if (this._appliedPlan is null) {
			this.BeginLoadForCurrentViewModel(startStage2Immediately: !this._isHighResDeferred);
		} else if (!this._isHighResDeferred
			&& vm.Exists
			&& this._appliedPlan is { Stage: DetailImageLoadStage.Thumbnail }
			&& this._pendingPlan is null) {
			this.TryStartHighResLoad(this._isFullResolutionRequested);
		}
	}

	/// <summary>
	/// コントロールアンロード時の破棄処理。タイマー停止・イベント購読解除・画像ソース解放を行います。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		this._isLoaded = false;
		this.StopResizeDebounceTimer();
		this.DetachXamlRoot();
		this.ClearAllImageLayers();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.ResetZoom();
		this.StopResizeDebounceTimer();
		this.ClearAllImageLayers();
		if (newViewModel != null) {
			this.BeginLoadForCurrentViewModel(startStage2Immediately: !this._deferHighResOnNextViewModelChange);
		}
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
	/// 現在の ViewModel に対して Stage 1（300px サムネイル）の即時表示と、必要に応じて Stage 2（表示サイズデコード）の読み込みを開始します。
	/// </summary>
	/// <param name="startStage2Immediately">Stage 2 の読み込みを即座に開始するかどうか。</param>
	private void BeginLoadForCurrentViewModel(bool startStage2Immediately = true) {
		if (this.ViewModel is not { } vm) {
			return;
		}

		this._isFullResolutionRequested = false;
		this._isHighResDeferred = !startStage2Immediately;

		var thumbPlan = DetailImageLoadPlanner.CreateThumbnailPlan(
			vm.ThumbnailFilePath.Value,
			vm.FileModel.ThumbnailSize,
			(int?)vm.FileModel.Resolution?.Width,
			(int?)vm.FileModel.Resolution?.Height);

		this.ApplyThumbnailImmediately(thumbPlan);

		if (startStage2Immediately && this._isLoaded && vm.Exists) {
			this.TryStartHighResLoad(requireFullResolution: false);
		}
	}

	/// <summary>
	/// Stage 1 の軽量サムネイルをアクティブレイヤーへ即座に適用します。
	/// </summary>
	/// <param name="thumbPlan">サムネイルのデコード計画。</param>
	private void ApplyThumbnailImmediately(DetailImageDecodePlan thumbPlan) {
		if (!Uri.TryCreate(thumbPlan.Uri, UriKind.Absolute, out var uri)) {
			return;
		}

		var bitmap = CreateBitmapImage(uri, thumbPlan.DecodePixelWidth, thumbPlan.DecodePixelHeight);
		var active = this.ActiveImageLayer;
		var inactive = this.InactiveImageLayer;

		inactive.Source = null;
		inactive.Visibility = Visibility.Collapsed;
		inactive.Opacity = 0;

		active.Opacity = 1;
		active.Visibility = Visibility.Visible;
		active.Source = bitmap;
		this._appliedPlan = thumbPlan;
		this._pendingPlan = null;
	}

	/// <summary>
	/// Stage 2（表示サイズデコード）または Stage 3（フルサイズ）のバックグラウンド読み込みを開始します。
	/// </summary>
	/// <param name="requireFullResolution">フルサイズデコードを要求するかどうか。</param>
	private void TryStartHighResLoad(bool requireFullResolution) {
		if (!this._isLoaded || this.ViewModel is not { Exists: true } vm) {
			return;
		}

		var sourceUri = ResolveSourceUri(vm);
		if (string.IsNullOrEmpty(sourceUri)) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateHighResPlan(
			sourceUri,
			vm.FilePath,
			this.Viewport.ActualWidth,
			this.Viewport.ActualHeight,
			scale,
			(int?)vm.FileModel.Resolution?.Width,
			(int?)vm.FileModel.Resolution?.Height,
			requireFullResolution,
			out var plan)) {
			return;
		}

		if (this._appliedPlan is { } applied && applied == plan) {
			return;
		}
		if (this._pendingPlan is { } pending && (pending == plan || pending.IsFullResolution)) {
			return;
		}

		this.StartBackgroundLayerLoad(plan);
	}

	/// <summary>
	/// 非アクティブレイヤーで高解像度画像をデコードし、完了後にズーム・パン状態を維持したまま差し替えます。
	/// </summary>
	/// <param name="plan">読み込むデコード計画。</param>
	private void StartBackgroundLayerLoad(DetailImageDecodePlan plan) {
		if (!Uri.TryCreate(plan.Uri, UriKind.Absolute, out var uri)) {
			return;
		}

		var generation = this._loadGeneration;
		var requestId = ++this._stageRequestId;
		this._pendingPlan = plan;

		var bitmap = CreateBitmapImage(uri, plan.DecodePixelWidth, plan.DecodePixelHeight);
		RoutedEventHandler? openedHandler = null;
		ExceptionRoutedEventHandler? failedHandler = null;

		openedHandler = (_, _) => {
			bitmap.ImageOpened -= openedHandler;
			bitmap.ImageFailed -= failedHandler;

			if (!this._isLoaded || this._loadGeneration != generation || this._stageRequestId != requestId) {
				return;
			}

			var targetLayer = this.InactiveImageLayer;
			var oldLayer = this.ActiveImageLayer;

			targetLayer.Opacity = 1;
			oldLayer.Source = null;
			oldLayer.Visibility = Visibility.Collapsed;
			oldLayer.Opacity = 0;

			this._useLayerAAsActive = !this._useLayerAAsActive;
			this._appliedPlan = plan;
			this._pendingPlan = null;

			this.ClampTranslation();
		};

		failedHandler = (_, _) => {
			bitmap.ImageOpened -= openedHandler;
			bitmap.ImageFailed -= failedHandler;

			if (this._loadGeneration != generation || this._stageRequestId != requestId) {
				return;
			}

			var targetLayer = this.InactiveImageLayer;
			targetLayer.Source = null;
			targetLayer.Visibility = Visibility.Collapsed;
			targetLayer.Opacity = 0;
			this._pendingPlan = null;
		};

		bitmap.ImageOpened += openedHandler;
		bitmap.ImageFailed += failedHandler;

		var inactive = this.InactiveImageLayer;
		inactive.Opacity = 0;
		inactive.Visibility = Visibility.Visible;
		inactive.Source = bitmap;
	}

	/// <summary>
	/// ズーム操作時にフルサイズ画像が未読み込みであれば Stage 3 への昇格を開始します。
	/// </summary>
	private void EnsureFullResolutionLoaded() {
		if (this._isFullResolutionRequested || this.ViewModel is not { Exists: true }) {
			return;
		}

		this._isHighResDeferred = false;

		if (this._appliedPlan?.IsFullResolution == true || this._pendingPlan?.IsFullResolution == true) {
			this._isFullResolutionRequested = true;
			return;
		}

		this._isFullResolutionRequested = true;
		this.StopResizeDebounceTimer();
		this.TryStartHighResLoad(requireFullResolution: true);
	}

	/// <summary>
	/// 表示領域のサイズ変更時に、クリップ・位置更新と必要に応じた Stage 2 再デコードを行います。
	/// </summary>
	private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.Viewport.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
		this.ClampTranslation();

		if (!this._isLoaded || this._isHighResDeferred || this.ViewModel is not { Exists: true }) {
			return;
		}

		if (this._appliedPlan is { Stage: DetailImageLoadStage.Thumbnail } && this._pendingPlan is null) {
			this.TryStartHighResLoad(this._isFullResolutionRequested);
			return;
		}

		this.ScheduleResizeUpgradeCheck();
	}

	/// <summary>
	/// 表示領域の拡大や DPI 変化に応じて、より高解像度な再デコードが必要であればデバウンス後に実行します。
	/// </summary>
	private void ScheduleResizeUpgradeCheck() {
		if (!this._isLoaded
			|| this._isHighResDeferred
			|| this._isFullResolutionRequested
			|| this.ViewModel is not { Exists: true } vm
			|| this._appliedPlan is not { IsFullResolution: false } currentPlan) {
			return;
		}

		var sourceUri = ResolveSourceUri(vm);
		if (string.IsNullOrEmpty(sourceUri)) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateHighResPlan(
			sourceUri,
			vm.FilePath,
			this.Viewport.ActualWidth,
			this.Viewport.ActualHeight,
			scale,
			(int?)vm.FileModel.Resolution?.Width,
			(int?)vm.FileModel.Resolution?.Height,
			requireFullResolution: false,
			out var candidatePlan)) {
			return;
		}

		if (!DetailImageLoadPlanner.ShouldUpgradeDecodeSize(currentPlan, candidatePlan)) {
			return;
		}

		if (this._pendingPlan is { } pending && !DetailImageLoadPlanner.ShouldUpgradeDecodeSize(pending, candidatePlan)) {
			return;
		}

		if (this._resizeDebounceTimer is null) {
			this._resizeDebounceTimer = this.DispatcherQueue.CreateTimer();
			this._resizeDebounceTimer.Interval = ResizeDebounceInterval;
			this._resizeDebounceTimer.IsRepeating = false;
			this._resizeDebounceTimer.Tick += this.OnResizeDebounceTimerTick;
		}
		this._resizeDebounceTimer.Stop();
		this._resizeDebounceTimer.Start();
	}

	/// <summary>
	/// リサイズデバウンスタイマー満了時に高解像度再読み込みを試行します。
	/// </summary>
	private void OnResizeDebounceTimerTick(DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded) {
			return;
		}
		this.TryStartHighResLoad(this._isFullResolutionRequested);
	}

	/// <summary>
	/// リサイズデバウンスタイマーを停止します。
	/// </summary>
	private void StopResizeDebounceTimer() {
		this._resizeDebounceTimer?.Stop();
	}

	/// <summary>
	/// 両レイヤーの画像ソースと内部状態をすべてクリアします。
	/// </summary>
	private void ClearAllImageLayers() {
		this._loadGeneration++;
		this._stageRequestId++;
		this._appliedPlan = null;
		this._pendingPlan = null;
		this._isFullResolutionRequested = false;
		this._isHighResDeferred = false;

		this.ImageLayerA.Source = null;
		this.ImageLayerA.Visibility = Visibility.Collapsed;
		this.ImageLayerA.Opacity = 0;

		this.ImageLayerB.Source = null;
		this.ImageLayerB.Visibility = Visibility.Collapsed;
		this.ImageLayerB.Opacity = 0;
	}

	private void AttachXamlRoot() {
		this.DetachXamlRoot();
		this._attachedXamlRoot = this.XamlRoot;
		this._attachedXamlRoot?.Changed += this.OnXamlRootChanged;
	}

	private void DetachXamlRoot() {
		this._attachedXamlRoot?.Changed -= this.OnXamlRootChanged;
		this._attachedXamlRoot = null;
	}

	private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) {
		this.ScheduleResizeUpgradeCheck();
	}

	private static string? ResolveSourceUri(IMediaItemViewModel vm) {
		if (!string.IsNullOrEmpty(vm.LargeThumbnailFilePath.Value)) {
			return vm.LargeThumbnailFilePath.Value;
		}
		return Uri.TryCreate(vm.FilePath, UriKind.Absolute, out var uri) && uri.IsFile
			? uri.AbsoluteUri
			: null;
	}

	private static BitmapImage CreateBitmapImage(Uri uri, int decodeWidth, int decodeHeight) {
		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
		};
		if (decodeWidth > 0) {
			bitmap.DecodePixelWidth = decodeWidth;
		}
		if (decodeHeight > 0) {
			bitmap.DecodePixelHeight = decodeHeight;
		}
		bitmap.UriSource = uri;
		return bitmap;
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

		if (newZoom > 1 + ZoomTolerance) {
			this.EnsureFullResolutionLoaded();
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
		var active = this.ActiveImageLayer;
		var maxX = Math.Max(0, ((active.ActualWidth * zoom) - this.Viewport.ActualWidth) / 2);
		var maxY = Math.Max(0, ((active.ActualHeight * zoom) - this.Viewport.ActualHeight) / 2);
		this.ImageTransform.TranslateX = Math.Clamp(this.ImageTransform.TranslateX, -maxX, maxX);
		this.ImageTransform.TranslateY = Math.Clamp(this.ImageTransform.TranslateY, -maxY, maxY);
	}

	/// <summary>
	/// 等倍表示（画像の 1 ピクセルを画面の 1 ピクセルで表示）になる拡大率を取得します。求められない場合は 1 を返します。
	/// </summary>
	/// <returns>全体表示を 1 としたときの等倍の拡大率。</returns>
	private double GetActualPixelZoomFactor() {
		var active = this.ActiveImageLayer;
		var bitmap = active.Source as BitmapSource;
		var resolution = this.ViewModel?.FileModel.Resolution;
		return DetailImageLoadPlanner.CalculateActualPixelZoomFactor(
			(int?)resolution?.Width,
			(int?)resolution?.Height,
			bitmap?.PixelWidth ?? 0,
			bitmap?.PixelHeight ?? 0,
			active.ActualWidth,
			active.ActualHeight,
			this.XamlRoot?.RasterizationScale ?? 1.0);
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