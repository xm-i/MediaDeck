using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 300px サムネイル（Stage 1）を即座に表示し、停止後に表示領域サイズへ合わせた大きいサムネイル（Stage 2）へ
/// 2 レイヤーで無縫に差し替える共通プレビューコントロール。
/// </summary>
public sealed partial class ProgressiveThumbnailPreviewControl : UserControl {
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	private readonly SerialDisposable _itemDisposable = new();
	private IMediaItemViewModel? _currentItem;
	private bool _isLoaded;
	private bool _isStage2Deferred;
	private bool _useLayerAAsActive = true;
	private long _loadGeneration;
	private long _stageRequestId;
	private DetailImageDecodePlan? _appliedPlan;
	private DetailImageDecodePlan? _pendingPlan;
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
	/// Stage 2 のバックグラウンド読み込みに使用する非アクティブ画像レイヤーを取得します。
	/// </summary>
	private Microsoft.UI.Xaml.Controls.Image InactiveImageLayer {
		get {
			return this._useLayerAAsActive ? this.ImageLayerB : this.ImageLayerA;
		}
	}

	/// <summary>
	/// <see cref="ProgressiveThumbnailPreviewControl"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ProgressiveThumbnailPreviewControl() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示対象のアイテムを設定し、Stage 1（300px）の即時表示と必要に応じて Stage 2 の読み込みを開始します。
	/// </summary>
	/// <param name="item">表示対象のメディアアイテム ViewModel。null の場合は表示をクリアします。</param>
	/// <param name="startStage2Immediately">Stage 2（大きいサムネイル）を即座に開始するかどうか。</param>
	public void SetItem(IMediaItemViewModel? item, bool startStage2Immediately) {
		this.StopResizeDebounceTimer();
		this.ClearLayers();
		this._itemDisposable.Disposable = null;

		if (item is null || IsMediaItemDisposed(item)) {
			this._currentItem = null;
			return;
		}

		this._currentItem = item;
		this._isStage2Deferred = !startStage2Immediately;

		if (this._isLoaded) {
			this.SubscribeItem(item);
		}

		this.ApplyStage1Thumbnail(item);

		if (startStage2Immediately && this._isLoaded) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// 保留中の Stage 2（大きいサムネイル）の読み込みを開始します。
	/// </summary>
	public void Promote() {
		if (!this._isStage2Deferred) {
			return;
		}
		this._isStage2Deferred = false;
		if (this._isLoaded && this._currentItem is not null) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// 表示中の画像と内部状態をすべてクリアします。
	/// </summary>
	public void Clear() {
		this.StopResizeDebounceTimer();
		this._itemDisposable.Disposable = null;
		this._currentItem = null;
		this.ClearLayers();
	}

	/// <summary>
	/// コントロールロード時の初期化処理。未購読・未開始のステージがあれば開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this.AttachXamlRoot();
		if (this._currentItem is not { } item || IsMediaItemDisposed(item)) {
			return;
		}

		this.SubscribeItem(item);

		if (this._appliedPlan is null) {
			this.ApplyStage1Thumbnail(item);
			if (!this._isStage2Deferred) {
				this.TryStartLargeThumbnailLoad();
			}
		} else if (!this._isStage2Deferred
			&& this._appliedPlan is { Stage: DetailImageLoadStage.Thumbnail }
			&& this._pendingPlan is null) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// コントロールアンロード時のクリーンアップ処理。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._isLoaded = false;
		this.StopResizeDebounceTimer();
		this._itemDisposable.Disposable = null;
		this.DetachXamlRoot();
		this.ClearLayers();
	}

	/// <summary>
	/// アイテムのサムネイル URI 変更を購読します。
	/// </summary>
	/// <param name="item">購読対象のアイテム。</param>
	private void SubscribeItem(IMediaItemViewModel item) {
		if (IsMediaItemDisposed(item)) {
			this._itemDisposable.Disposable = null;
			return;
		}

		var cd = new CompositeDisposable();
		try {
			item.ThumbnailFilePath
				.Skip(1)
				.Subscribe(_ => this.ReloadCurrentItem())
				.AddTo(cd);
			item.LargeThumbnailFilePath
				.Skip(1)
				.Subscribe(_ => this.ReloadCurrentItem())
				.AddTo(cd);
			this._itemDisposable.Disposable = cd;
		} catch (ObjectDisposedException) {
			cd.Dispose();
			this._itemDisposable.Disposable = null;
		}
	}

	/// <summary>
	/// サムネイル再生成等で URI が更新された場合に現在のアイテムを再読み込みします。
	/// </summary>
	private void ReloadCurrentItem() {
		if (!this._isLoaded || this._currentItem is not { } item) {
			return;
		}
		if (IsMediaItemDisposed(item)) {
			this.Clear();
			return;
		}

		var startStage2 = !this._isStage2Deferred;
		this.StopResizeDebounceTimer();
		this.ClearLayers();
		this._isStage2Deferred = !startStage2;
		this.ApplyStage1Thumbnail(item);
		if (startStage2) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// Stage 1（300px サムネイル）をアクティブレイヤーへ即座に適用します。
	/// </summary>
	/// <param name="item">表示対象のアイテム。</param>
	private void ApplyStage1Thumbnail(IMediaItemViewModel item) {
		TransparencyBackground.SetThumbnailPath(this.BackdropA, item.ThumbnailFilePath.Value);
		TransparencyBackground.SetThumbnailPath(this.BackdropB, item.ThumbnailFilePath.Value);
		var thumbPlan = DetailImageLoadPlanner.CreateThumbnailPlan(
			item.ThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height);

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
	/// Stage 2（表示領域サイズに最適化された大きいサムネイル）のバックグラウンド読み込みを開始します。
	/// </summary>
	private void TryStartLargeThumbnailLoad() {
		if (!this._isLoaded
			|| this._isStage2Deferred
			|| this._currentItem is not { } item
			|| IsMediaItemDisposed(item)) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			item.ThumbnailFilePath.Value,
			item.LargeThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			item.FileModel.LargeThumbnailSize,
			this.RootGrid.ActualWidth,
			this.RootGrid.ActualHeight,
			scale,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height,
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
	/// 非アクティブレイヤーで大きいサムネイルをデコードし、完了後に無縫で差し替えます。
	/// </summary>
	/// <param name="plan">読み込むデコード計画。</param>
	private void StartBackgroundLayerLoad(DetailImageDecodePlan plan) {
		if (!Uri.TryCreate(plan.Uri, UriKind.Absolute, out var uri)) {
			return;
		}

		var generation = this._loadGeneration;
		var requestId = ++this._stageRequestId;
		this._pendingPlan = plan;

		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
		};
		if (plan.DecodePixelWidth > 0) {
			bitmap.DecodePixelWidth = plan.DecodePixelWidth;
		}
		if (plan.DecodePixelHeight > 0) {
			bitmap.DecodePixelHeight = plan.DecodePixelHeight;
		}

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
		bitmap.UriSource = uri;

		var inactive = this.InactiveImageLayer;
		inactive.Opacity = 0;
		inactive.Visibility = Visibility.Visible;
		inactive.Source = bitmap;
	}

	/// <summary>
	/// 表示領域のサイズ変更時に Stage 2 の開始または再デコード判定を行います。
	/// </summary>
	private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (!this._isLoaded || this._isStage2Deferred || this._currentItem is null) {
			return;
		}

		if (this._appliedPlan is { Stage: DetailImageLoadStage.Thumbnail } && this._pendingPlan is null) {
			this.TryStartLargeThumbnailLoad();
			return;
		}

		this.ScheduleResizeUpgradeCheck();
	}

	/// <summary>
	/// 表示領域の拡大や DPI 変化に応じて、より高解像度な大きいサムネイルへの再デコードをデバウンス付きでスケジュールします。
	/// </summary>
	private void ScheduleResizeUpgradeCheck() {
		if (!this._isLoaded
			|| this._isStage2Deferred
			|| this._currentItem is not { } item
			|| IsMediaItemDisposed(item)
			|| this._appliedPlan is not { IsFullResolution: false } currentPlan) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			item.ThumbnailFilePath.Value,
			item.LargeThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			item.FileModel.LargeThumbnailSize,
			this.RootGrid.ActualWidth,
			this.RootGrid.ActualHeight,
			scale,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height,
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

	private void OnResizeDebounceTimerTick(DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded) {
			return;
		}
		this.TryStartLargeThumbnailLoad();
	}

	private void StopResizeDebounceTimer() {
		this._resizeDebounceTimer?.Stop();
	}

	private void ClearLayers() {
		this._loadGeneration++;
		this._stageRequestId++;
		this._isStage2Deferred = false;
		this._appliedPlan = null;
		this._pendingPlan = null;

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

	private static bool IsMediaItemDisposed(IMediaItemViewModel item) {
		return item is IDisposableBase { DisposeState: not DisposeState.NotDisposed }
			|| item.ThumbnailFilePath.IsCompletedOrDisposed
			|| item.LargeThumbnailFilePath.IsCompletedOrDisposed;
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
}