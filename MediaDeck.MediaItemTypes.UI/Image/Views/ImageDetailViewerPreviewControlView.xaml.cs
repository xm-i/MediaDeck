using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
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
/// 並べて比較する画面では <see cref="IsComparisonMode"/> をオンにして使い、ほかの画像との連動と、拡大率に合わせた大きさでの読み込みを行います。
/// </summary>
public sealed partial class ImageDetailViewerPreviewControlView : ImageDetailViewerPreviewControlViewUserControl, IDeferredDetailPreview, ILinkableImagePreview {
	private const double WheelZoomStep = 1.25;
	private const double MaxZoomFactor = 32.0;
	private const double DoubleTapFallbackZoom = 2.0;
	private const double ZoomTolerance = 0.01;
	private const int WheelDeltaPerNotch = 120;
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	/// <summary>
	/// 比較中に、拡大縮小の操作が止まったとみなして読み込み直すまでの時間。
	/// </summary>
	private static readonly TimeSpan ZoomSettleInterval = TimeSpan.FromMilliseconds(200);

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
	private DetailImageDecodePlan? _failedPlan;
	private ImageViewState _requestedViewState = ImageViewState.Fit;
	private bool _isFullResolutionRequested;
	private bool _deferHighResOnNextViewModelChange;
	private bool _isHighResDeferred;
	private DispatcherQueueTimer? _reloadTimer;
	private XamlRoot? _attachedXamlRoot;

	/// <inheritdoc/>
	public event EventHandler<ImageViewStateChangedEventArgs>? ViewStateChanged;

	/// <summary>
	/// 並べて比較する画面で使うかどうかを取得または設定します。画面に表示する前に設定してください。
	/// 何枚も並べるとメモリーを多く使うため、オンの場合は拡大率に合う大きさだけを読み込み、全体表示に戻したら大きな画像を手放します。
	/// </summary>
	public bool IsComparisonMode {
		get;
		set;
	}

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
				this.StopReloadTimer();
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
	public void ApplyViewState(ImageViewState state) {
		if (this._dragPointerId is not null) {
			this.Viewport.ReleasePointerCaptures();
			this.EndDrag();
		}
		var isZoomChanged = IsZoomChanged(this._requestedViewState, state);
		this._requestedViewState = state;
		this.RestoreViewState();
		if (isZoomChanged) {
			this.ScheduleComparisonReload();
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
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._isLoaded = false;
		this.StopReloadTimer();
		this.DetachXamlRoot();
		this.ClearAllImageLayers();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.ResetZoom();
		this.StopReloadTimer();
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
	/// 現在の表示位置と拡大率を取得します。
	/// </summary>
	private ImageViewState ViewState {
		get {
			var active = this.ActiveImageLayer;
			return ImageViewState.FromTranslation(this.ZoomFactor, this.ImageTransform.TranslateX, this.ImageTransform.TranslateY, active.ActualWidth, active.ActualHeight);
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
		// 高解像度では元の画像を読み込むため、透明な部分があるかどうかは、どの段階でもサムネイルの名前から判定する
		TransparencyBackground.SetThumbnailPath(this.BackdropA, vm.ThumbnailFilePath.Value);
		TransparencyBackground.SetThumbnailPath(this.BackdropB, vm.ThumbnailFilePath.Value);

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
		if (this.IsComparisonMode) {
			this.UpdateComparisonResolution(vm, sourceUri);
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
	/// 比較中に、今の拡大率に合う大きさの画像を読み込みます。すでに足りている場合は、余分な読み込みを取りやめます。
	/// </summary>
	/// <param name="vm">表示している画像の ViewModel。</param>
	/// <param name="sourceUri">読み込む画像の URI。</param>
	private void UpdateComparisonResolution(IMediaItemViewModel vm, string sourceUri) {
		this.StopReloadTimer();
		if (!DetailImageLoadPlanner.TryCreateZoomedPlan(
			sourceUri,
			vm.FilePath,
			this.Viewport.ActualWidth,
			this.Viewport.ActualHeight,
			this.XamlRoot?.RasterizationScale ?? 1.0,
			this.ZoomFactor,
			(int?)vm.FileModel.Resolution?.Width,
			(int?)vm.FileModel.Resolution?.Height,
			out var plan)
			// 読み込めなかった画像を、操作のたびに読み込み直さない
			|| plan == this._failedPlan) {
			return;
		}

		var isFit = this.ViewState.IsFit;
		if (this._pendingPlan is { } pending && !DetailImageLoadPlanner.ShouldReloadForZoom(pending, plan, isFit)) {
			return;
		}
		if (this._appliedPlan is { } applied && !DetailImageLoadPlanner.ShouldReloadForZoom(applied, plan, isFit)) {
			this.CancelPendingLoad();
			return;
		}
		this.StartBackgroundLayerLoad(plan);
	}

	/// <summary>
	/// 読み込み中の画像があれば取りやめ、表示中の画像をそのまま使います。
	/// </summary>
	private void CancelPendingLoad() {
		if (this._pendingPlan is null) {
			return;
		}
		this._stageRequestId++;
		this._pendingPlan = null;
		ClearImageLayer(this.InactiveImageLayer);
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

			if (this.IsComparisonMode) {
				this.RestoreViewState();
			} else {
				this.ClampTranslation();
			}
		};

		failedHandler = (_, _) => {
			bitmap.ImageOpened -= openedHandler;
			bitmap.ImageFailed -= failedHandler;

			if (this._loadGeneration != generation || this._stageRequestId != requestId) {
				return;
			}

			ClearImageLayer(this.InactiveImageLayer);
			this._pendingPlan = null;
			this._failedPlan = plan;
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
		this.StopReloadTimer();
		this.TryStartHighResLoad(requireFullResolution: true);
	}

	/// <summary>
	/// 表示領域のサイズ変更時に、クリップ・位置更新と必要に応じた Stage 2 再デコードを行います。
	/// </summary>
	private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.Viewport.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
		if (this.IsComparisonMode) {
			this.RestoreViewState();
		} else {
			this.ClampTranslation();
		}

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
		if (this.IsComparisonMode) {
			this.ScheduleComparisonReload();
			return;
		}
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

		this.RestartReloadTimer(ResizeDebounceInterval);
	}

	/// <summary>
	/// 比較中に拡大率や表示領域が変わったとき、操作が止まってから、今の拡大率に合う大きさで読み込み直します。
	/// </summary>
	private void ScheduleComparisonReload() {
		if (this._isLoaded && this.ViewModel is { Exists: true }) {
			this.RestartReloadTimer(ZoomSettleInterval);
		}
	}

	/// <summary>
	/// 再読み込みを予約します。すでに予約がある場合は、時間を計り直します。
	/// </summary>
	/// <param name="interval">再読み込みするまでの時間。</param>
	private void RestartReloadTimer(TimeSpan interval) {
		if (this._reloadTimer is null) {
			this._reloadTimer = this.DispatcherQueue.CreateTimer();
			this._reloadTimer.IsRepeating = false;
			this._reloadTimer.Tick += this.OnReloadTimerTick;
		}
		this._reloadTimer.Stop();
		this._reloadTimer.Interval = interval;
		this._reloadTimer.Start();
	}

	/// <summary>
	/// 予約した時間が過ぎたら、高解像度再読み込みを試行します。
	/// </summary>
	private void OnReloadTimerTick(DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded) {
			return;
		}
		this.TryStartHighResLoad(this._isFullResolutionRequested);
	}

	/// <summary>
	/// 予約した再読み込みを取りやめます。
	/// </summary>
	private void StopReloadTimer() {
		this._reloadTimer?.Stop();
	}

	/// <summary>
	/// 両レイヤーの画像ソースと内部状態をすべてクリアします。
	/// </summary>
	private void ClearAllImageLayers() {
		this._loadGeneration++;
		this._stageRequestId++;
		this._appliedPlan = null;
		this._pendingPlan = null;
		this._failedPlan = null;
		this._isFullResolutionRequested = false;
		this._isHighResDeferred = false;

		ClearImageLayer(this.ImageLayerA);
		ClearImageLayer(this.ImageLayerB);
	}

	/// <summary>
	/// 画像レイヤーを隠し、画像を手放します。
	/// </summary>
	/// <param name="layer">対象の画像レイヤー。</param>
	private static void ClearImageLayer(Microsoft.UI.Xaml.Controls.Image layer) {
		layer.Source = null;
		layer.Visibility = Visibility.Collapsed;
		layer.Opacity = 0;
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
		return string.IsNullOrEmpty(vm.FilePath) ? null : FileUriUtility.ToFileUri(vm.FilePath);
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
		// ビューア側のホイール操作（内部ビューアでの前後のファイルへの移動など）には渡さない
		e.Handled = true;
		var factor = Math.Pow(WheelZoomStep, (double)delta / WheelDeltaPerNotch);
		var previous = this.ViewState;
		this.ZoomAt(this.ZoomFactor * factor, point.Position);
		this.NotifyViewStateChanged(previous);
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
		var previous = this.ViewState;
		this.ImageTransform.TranslateX = this._dragStartTranslateX + (position.X - this._dragStartPoint.X);
		this.ImageTransform.TranslateY = this._dragStartTranslateY + (position.Y - this._dragStartPoint.Y);
		this.ClampTranslation();
		this.NotifyViewStateChanged(previous);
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
		var previous = this.ViewState;
		if (this.ZoomFactor > 1 + ZoomTolerance) {
			this.ResetZoom();
		} else {
			var actualSize = this.GetActualPixelZoomFactor();
			var target = actualSize > 1 + ZoomTolerance ? actualSize : DoubleTapFallbackZoom;
			this.ZoomAt(target, e.GetPosition(this.Viewport));
		}
		this.NotifyViewStateChanged(previous);
	}

	/// <summary>
	/// 比較中に、利用者の操作で表示位置か拡大率が変わったことを通知し、拡大率に合う大きさでの読み込みを予約します。
	/// </summary>
	/// <param name="previous">操作前の表示位置と拡大率。</param>
	private void NotifyViewStateChanged(ImageViewState previous) {
		var current = this.ViewState;
		if (!this.IsComparisonMode || current == previous) {
			return;
		}
		this._requestedViewState = current;
		if (IsZoomChanged(previous, current)) {
			this.ScheduleComparisonReload();
		}
		this.ViewStateChanged?.Invoke(this, new ImageViewStateChangedEventArgs(previous, current));
	}

	/// <summary>
	/// 拡大率が変わったかどうかを判定します。
	/// </summary>
	/// <param name="previous">変更前の表示位置と拡大率。</param>
	/// <param name="current">変更後の表示位置と拡大率。</param>
	/// <returns>拡大率が変わった場合は <c>true</c>。</returns>
	private static bool IsZoomChanged(ImageViewState previous, ImageViewState current) {
		return Math.Abs(current.ZoomFactor - previous.ZoomFactor) > double.Epsilon;
	}

	/// <summary>
	/// 比較中に、表示領域や画像の大きさが変わっても同じ部分が映るよう、指定された表示位置と拡大率に合わせ直します。
	/// 画像の表示の大きさがまだ決まっていないときは、決まったとき（<see cref="ImageLayer_SizeChanged"/>）に合わせます。
	/// </summary>
	private void RestoreViewState() {
		var active = this.ActiveImageLayer;
		if (active.ActualWidth <= 0 || active.ActualHeight <= 0) {
			return;
		}
		var state = this._requestedViewState with {
			ZoomFactor = this.ClampZoom(this._requestedViewState.ZoomFactor)
		};
		var (translateX, translateY) = state.ToTranslation(active.ActualWidth, active.ActualHeight);
		this.ImageTransform.ScaleX = state.ZoomFactor;
		this.ImageTransform.ScaleY = state.ZoomFactor;
		this.ImageTransform.TranslateX = translateX;
		this.ImageTransform.TranslateY = translateY;
		this.ClampTranslation();
	}

	/// <summary>
	/// 比較中に画像の表示の大きさが決まったら、指定された表示位置に合わせます。
	/// </summary>
	private void ImageLayer_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (this.IsComparisonMode && ReferenceEquals(sender, this.ActiveImageLayer)) {
			this.RestoreViewState();
		}
	}

	/// <summary>
	/// 拡大率を、全体表示から、上限（等倍がそれより大きい場合は等倍）までに制限します。
	/// </summary>
	/// <param name="zoomFactor">拡大率（1 が全体表示）。</param>
	/// <returns>制限した拡大率。</returns>
	private double ClampZoom(double zoomFactor) {
		return Math.Clamp(zoomFactor, 1.0, Math.Max(MaxZoomFactor, this.GetActualPixelZoomFactor()));
	}

	/// <summary>
	/// 指定した拡大率に、表示領域上の指定位置を中心として拡大縮小します。全体表示より小さくはしません。
	/// </summary>
	/// <param name="zoomFactor">拡大率（1 が全体表示）。</param>
	/// <param name="anchor">拡大縮小の中心にする表示領域上の位置。</param>
	private void ZoomAt(double zoomFactor, Point anchor) {
		var oldZoom = this.ZoomFactor;
		var newZoom = this.ClampZoom(zoomFactor);
		if (Math.Abs(newZoom - oldZoom) < double.Epsilon) {
			return;
		}

		if (newZoom > 1 + ZoomTolerance && !this.IsComparisonMode) {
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
		this._requestedViewState = ImageViewState.Fit;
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