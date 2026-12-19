using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using FlyleafLib.MediaFramework.MediaStream;
using FlyleafLib.MediaPlayer;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.Services;
using MediaDeck.MediaItemTypes.Video.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.MediaItemTypes.UI.Video.Controls;

/// <summary>
/// 動画再生を行う共通プレイヤーコントロール。
/// </summary>
public sealed partial class VideoPlayerControl : UserControl, INotifyPropertyChanged, IDisposable {
	/// <summary>
	/// スキップボタンで進める・戻す時間。
	/// </summary>
	public static readonly TimeSpan SkipButtonStep = TimeSpan.FromSeconds(10);

	private const string VolumeGlyph = "\uE767";
	private const string MuteGlyph = "\uE74F";
	private static readonly TimeSpan IdlePlayerReleaseDelay = TimeSpan.FromSeconds(60);
	private static readonly TimeSpan ThumbnailResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	private sealed record ProgressiveThumbnailRequest(
		string SmallUri,
		string? LargeUri,
		int SmallThumbnailSize,
		int? LargeThumbnailSize,
		int? SourceWidth,
		int? SourceHeight);

	private readonly SymbolIcon _iconPlay = new(Symbol.Play);
	private readonly SymbolIcon _iconPause = new(Symbol.Pause);
	private readonly VideoPlayerAudioSyncCoordinator _audioSyncCoordinator;
	private readonly VideoPlayerOpenCoordinator _openCoordinator = new();
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _idleReleaseTimer;
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _thumbnailResizeDebounceTimer;
	private XamlRoot? _attachedXamlRoot;
	private CancellationTokenSource? _loadCts;
	private Player? _ownedPlayer;
	private long _inflightPlayerOpenVersion;
	private int _curTimeNotifyPending;
	private bool _isUserInteractingWithSlider;
	private bool _isThumbnailDismissedForPlayback;
	private bool _isLargeThumbnailDeferred;
	private bool _isLoaded;
	private bool _useThumbnailLayerAAsActive = true;
	private long _thumbnailLoadGeneration;
	private long _thumbnailStageRequestId;
	private ProgressiveThumbnailRequest? _progressiveThumbnailRequest;
	private DetailImageDecodePlan? _appliedThumbnailPlan;
	private DetailImageDecodePlan? _pendingThumbnailPlan;
	private bool _hasThumbnailContent;
	private double _pendingSpeed = 1.0;
	private bool _pendingLoopPlayback;
	private bool _hasPendingSpeed;
	private bool _hasPendingLoopPlayback;
	private bool _isUnloaded;
	private bool _isDisposed;
	private string? _currentFilePath;
	private long? _repeatStartTicks;
	private long? _repeatEndTicks;
	private bool _isRepeatSeeking;

	/// <summary>
	/// プロパティ変更通知イベント。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// プレイヤーの現在再生位置が変更されたときに発生します。
	/// </summary>
	public event EventHandler<TimeSpan>? CurTimeChanged;

	/// <summary>
	/// 「現在のフレームをサムネイルに設定」が選ばれたときに、その再生位置を通知します。
	/// </summary>
	public event EventHandler<TimeSpan>? SetThumbnailRequested;

	/// <summary>
	/// 拡張操作（スキップ・再生速度・「…」メニュー）を表示するかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ShowExtendedControlsProperty =
		DependencyProperty.Register(
			nameof(ShowExtendedControls),
			typeof(bool),
			typeof(VideoPlayerControl),
			new PropertyMetadata(false, (d, e) => ((VideoPlayerControl)d).UpdateExtendedControlsVisibility()));

	/// <summary>
	/// コマ送り・コマ戻しとスキップのボタンを表示するかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ShowFrameControlsProperty =
		DependencyProperty.Register(
			nameof(ShowFrameControls),
			typeof(bool),
			typeof(VideoPlayerControl),
			new PropertyMetadata(false, (d, e) => ((VideoPlayerControl)d).UpdateExtendedControlsVisibility()));

	/// <summary>
	/// プレイヤープロパティの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty PlayerProperty =
		DependencyProperty.Register(
			nameof(Player),
			typeof(Player),
			typeof(VideoPlayerControl),
			new PropertyMetadata(null, (d, e) => ((VideoPlayerControl)d).OnPlayerChanged(e.OldValue as Player, e.NewValue as Player)));

	/// <summary>
	/// サムネイル画像ソースの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ThumbnailSourceProperty =
		DependencyProperty.Register(
			nameof(ThumbnailSource),
			typeof(ImageSource),
			typeof(VideoPlayerControl),
			new PropertyMetadata(null, (d, e) => ((VideoPlayerControl)d).OnThumbnailSourceChanged(e.NewValue as ImageSource)));

	/// <summary>
	/// 現在画面に表示中のサムネイルレイヤーを取得します。
	/// </summary>
	private Microsoft.UI.Xaml.Controls.Image ActiveThumbnailLayer {
		get {
			return this._useThumbnailLayerAAsActive ? this.imgThumbnailA : this.imgThumbnailB;
		}
	}

	/// <summary>
	/// Stage 2 のバックグラウンド読み込みに使用する非アクティブサムネイルレイヤーを取得します。
	/// </summary>
	private Microsoft.UI.Xaml.Controls.Image InactiveThumbnailLayer {
		get {
			return this._useThumbnailLayerAAsActive ? this.imgThumbnailB : this.imgThumbnailA;
		}
	}

	/// <summary>
	/// サムネイル表示状態の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ThumbnailVisibilityProperty =
		DependencyProperty.Register(
			nameof(ThumbnailVisibility),
			typeof(Visibility),
			typeof(VideoPlayerControl),
			new PropertyMetadata(Visibility.Collapsed));

	/// <summary>
	/// 音量制御状態モデルの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty AudioStateProperty =
		DependencyProperty.Register(
			nameof(AudioState),
			typeof(VideoPlayerAudioStateModel),
			typeof(VideoPlayerControl),
			new PropertyMetadata(null, (d, e) => ((VideoPlayerControl)d).OnAudioStateChanged(e.NewValue as VideoPlayerAudioStateModel)));

	/// <summary>
	/// 拡張操作（スキップ・再生速度・「…」メニュー）を表示するかどうかを取得または設定します。
	/// </summary>
	public bool ShowExtendedControls {
		get {
			return (bool)this.GetValue(ShowExtendedControlsProperty);
		}

		set {
			this.SetValue(ShowExtendedControlsProperty, value);
		}
	}

	/// <summary>
	/// コマ送り・コマ戻しとスキップのボタンを表示するかどうかを取得または設定します（サムネイル作成画面向け）。
	/// </summary>
	public bool ShowFrameControls {
		get {
			return (bool)this.GetValue(ShowFrameControlsProperty);
		}

		set {
			this.SetValue(ShowFrameControlsProperty, value);
		}
	}

	/// <summary>
	/// 再生プレイヤーを取得または設定します。
	/// </summary>
	public Player? Player {
		get {
			return (Player?)this.GetValue(PlayerProperty);
		}

		set {
			this.SetValue(PlayerProperty, value);
		}
	}

	/// <summary>
	/// 再生プレイヤーが利用可能かどうかを取得します。
	/// </summary>
	public bool IsPlayerReady {
		get {
			return this.Player != null;
		}
	}

	/// <summary>
	/// 再生・シーク・スキップ等の操作を受け付けられる状態かどうかを取得します（遅延待機中を含む）。
	/// </summary>
	public bool CanInteractWithPlayback {
		get {
			return this.Player is { IsDisposed: false, CanPlay: true }
				|| this._openCoordinator.HasDeferredMedia;
		}
	}

	/// <summary>
	/// 音量・ミュート操作を受け付けられるかどうかを取得します。
	/// </summary>
	public bool CanControlAudio {
		get {
			return this.IsPlayerReady || this.AudioState != null;
		}
	}

	/// <summary>
	/// UI に表示する動画の総再生時間（Ticks）を取得します。
	/// </summary>
	public long DisplayDurationTicks {
		get {
			if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false, Duration: > 0 } player) {
				return player.Duration;
			}
			return this._openCoordinator.DeferredDurationTicks;
		}
	}

	/// <summary>
	/// UI に表示する現在の再生位置（Ticks）を取得または設定します。
	/// </summary>
	public long DisplayCurTimeTicks {
		get {
			if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false } player) {
				return player.CurTime;
			}
			return this._openCoordinator.DeferredCurTimeTicks;
		}
		set {
			if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false, CanPlay: true } player) {
				player.CurTime = value;
				return;
			}

			if (this._isUserInteractingWithSlider
				&& this._openCoordinator.HasDeferredMedia
				&& value != this._openCoordinator.DeferredCurTimeTicks) {
				this._isUserInteractingWithSlider = false;
				var request = this._openCoordinator.RequestSeek(value);
				this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
				if (request is { } req) {
					_ = this.ExecuteOpenRequestAsync(req);
				}
			}
		}
	}

	/// <summary>
	/// サムネイル画像ソースを取得または設定します。
	/// </summary>
	public ImageSource? ThumbnailSource {
		get {
			return (ImageSource?)this.GetValue(ThumbnailSourceProperty);
		}

		set {
			this.SetValue(ThumbnailSourceProperty, value);
		}
	}

	/// <summary>
	/// サムネイルの表示状態を取得または設定します。
	/// </summary>
	public Visibility ThumbnailVisibility {
		get {
			return (Visibility)this.GetValue(ThumbnailVisibilityProperty);
		}

		set {
			this.SetValue(ThumbnailVisibilityProperty, value);
		}
	}

	/// <summary>
	/// 同期対象の音量制御状態モデルを取得または設定します。
	/// </summary>
	public VideoPlayerAudioStateModel? AudioState {
		get {
			return (VideoPlayerAudioStateModel?)this.GetValue(AudioStateProperty);
		}

		set {
			this.SetValue(AudioStateProperty, value);
		}
	}

	/// <summary>
	/// 現在の音量（0〜100）を取得または設定します。
	/// </summary>
	public int Volume {
		get {
			return this._audioSyncCoordinator.Volume;
		}

		set {
			this._audioSyncCoordinator.SetVolumeFromUi(value);
		}
	}

	/// <summary>
	/// 現在ミュート中かどうかを取得または設定します。
	/// </summary>
	public bool IsMuted {
		get {
			return this._audioSyncCoordinator.IsMuted;
		}

		set {
			this._audioSyncCoordinator.SetMuteFromUi(value);
		}
	}

	/// <summary>
	/// <see cref="VideoPlayerControl"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoPlayerControl() {
		this._audioSyncCoordinator = new VideoPlayerAudioSyncCoordinator(
			this.ApplyAudioToPlayer,
			this.OnAudioDisplayValuesChanged,
			this.InvokeOnUiThread);
		this.InitializeComponent();
		this.rootGrid.DataContext = this;
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
		this.UpdateButtonState();
		this.UpdateMuteIcon();
		this.UpdateSpeedLabel();
		this.UpdateExtendedControlsVisibility();

		this.sliderProgress.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(this.OnSliderPointerAction), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(this.OnSliderPointerAction), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(this.OnSliderKeyAction), handledEventsToo: true);
	}

	/// <summary>
	/// 300px サムネイルを即座に表示し、必要に応じて裏で表示サイズに合わせた大きいサムネイルを読み込んで差し替える 2 段階表示を開始します。
	/// </summary>
	/// <param name="smallThumbnailUri">小さいサムネイルの URI。</param>
	/// <param name="largeThumbnailUri">大きいサムネイルの URI。</param>
	/// <param name="smallThumbnailSize">小さいサムネイルの作成サイズ。</param>
	/// <param name="largeThumbnailSize">大きいサムネイルの作成サイズ（上限）。</param>
	/// <param name="sourceWidth">元動画の幅（不明時は null）。</param>
	/// <param name="sourceHeight">元動画の高さ（不明時は null）。</param>
	/// <param name="startStage2Immediately">Stage 2（大きいサムネイル）の読み込みを即座に開始するかどうか。false の場合は <see cref="PromoteLargeThumbnail"/> まで保留します。</param>
	public void SetProgressiveThumbnail(
		string? smallThumbnailUri,
		string? largeThumbnailUri,
		int smallThumbnailSize,
		int? largeThumbnailSize,
		int? sourceWidth,
		int? sourceHeight,
		bool startStage2Immediately = true) {
		this.StopThumbnailResizeDebounceTimer();
		this.ClearThumbnailLayers();

		if (string.IsNullOrEmpty(smallThumbnailUri)) {
			this.UpdateThumbnailVisibility();
			return;
		}

		this._isLargeThumbnailDeferred = !startStage2Immediately;
		this._progressiveThumbnailRequest = new ProgressiveThumbnailRequest(
			smallThumbnailUri,
			largeThumbnailUri,
			smallThumbnailSize,
			largeThumbnailSize,
			sourceWidth,
			sourceHeight);

		var thumbPlan = DetailImageLoadPlanner.CreateThumbnailPlan(
			smallThumbnailUri,
			smallThumbnailSize,
			sourceWidth,
			sourceHeight);

		if (!Uri.TryCreate(thumbPlan.Uri, UriKind.Absolute, out var smallUri)) {
			this._progressiveThumbnailRequest = null;
			this.UpdateThumbnailVisibility();
			return;
		}

		var smallBitmap = CreateThumbnailBitmapImage(smallUri, thumbPlan.DecodePixelWidth, thumbPlan.DecodePixelHeight);
		var active = this.ActiveThumbnailLayer;
		active.Opacity = 1;
		active.Visibility = Visibility.Visible;
		active.Source = smallBitmap;
		this._appliedThumbnailPlan = thumbPlan;
		this._hasThumbnailContent = true;
		this.UpdateThumbnailVisibility();

		if (startStage2Immediately && this._isLoaded && !this._isUnloaded && !this._isDisposed) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// 保留中の Stage 2（大きいサムネイル）の読み込みを開始します。
	/// </summary>
	public void PromoteLargeThumbnail() {
		if (!this._isLargeThumbnailDeferred) {
			return;
		}
		this._isLargeThumbnailDeferred = false;
		if (this._isLoaded && !this._isUnloaded && !this._isDisposed) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// 表示中のサムネイルおよび進行中の段階的読み込みをすべてクリアします。
	/// </summary>
	public void ClearThumbnail() {
		this.StopThumbnailResizeDebounceTimer();
		this.ClearThumbnailLayers();
		this.UpdateThumbnailVisibility();
	}

	/// <summary>
	/// <see cref="ThumbnailSource"/> 直接指定時の後方互換ハンドラ。
	/// </summary>
	/// <param name="source">設定された画像ソース。</param>
	private void OnThumbnailSourceChanged(ImageSource? source) {
		this.StopThumbnailResizeDebounceTimer();
		this.ClearThumbnailLayers();

		if (source != null) {
			var active = this.ActiveThumbnailLayer;
			active.Opacity = 1;
			active.Visibility = Visibility.Visible;
			active.Source = source;
			this._hasThumbnailContent = true;
		}

		this.UpdateThumbnailVisibility();
	}

	/// <summary>
	/// Stage 2（表示サイズに最適化された大きいサムネイル）のバックグラウンド読み込みを開始します。
	/// </summary>
	private void TryStartLargeThumbnailLoad() {
		if (!this._isLoaded
			|| this._isUnloaded
			|| this._isDisposed
			|| this._isLargeThumbnailDeferred
			|| this._isThumbnailDismissedForPlayback
			|| this._openCoordinator.State is VideoPlayerLoadState.Opening or VideoPlayerLoadState.Opened
			|| this.Player?.Status == Status.Playing
			|| this._progressiveThumbnailRequest is not { } req) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			req.SmallUri,
			req.LargeUri,
			req.SmallThumbnailSize,
			req.LargeThumbnailSize,
			this.thumbnailHost.ActualWidth,
			this.thumbnailHost.ActualHeight,
			scale,
			req.SourceWidth,
			req.SourceHeight,
			out var plan)) {
			return;
		}

		if (this._appliedThumbnailPlan is { } applied && applied == plan) {
			return;
		}
		if (this._pendingThumbnailPlan is { } pending && (pending == plan || pending.IsFullResolution)) {
			return;
		}

		this.StartBackgroundThumbnailLayerLoad(plan);
	}

	/// <summary>
	/// 非アクティブサムネイルレイヤーで大きいサムネイルをデコードし、完了後に無縫で差し替えます。
	/// </summary>
	/// <param name="plan">読み込むデコード計画。</param>
	private void StartBackgroundThumbnailLayerLoad(DetailImageDecodePlan plan) {
		if (!Uri.TryCreate(plan.Uri, UriKind.Absolute, out var uri)) {
			return;
		}

		var generation = this._thumbnailLoadGeneration;
		var requestId = ++this._thumbnailStageRequestId;
		this._pendingThumbnailPlan = plan;

		var bitmap = CreateThumbnailBitmapImage(uri, plan.DecodePixelWidth, plan.DecodePixelHeight);
		RoutedEventHandler? openedHandler = null;
		ExceptionRoutedEventHandler? failedHandler = null;

		openedHandler = (_, _) => {
			bitmap.ImageOpened -= openedHandler;
			bitmap.ImageFailed -= failedHandler;

			if (!this._isLoaded
				|| this._isUnloaded
				|| this._isDisposed
				|| this._isThumbnailDismissedForPlayback
				|| this._thumbnailLoadGeneration != generation
				|| this._thumbnailStageRequestId != requestId) {
				return;
			}

			var targetLayer = this.InactiveThumbnailLayer;
			var oldLayer = this.ActiveThumbnailLayer;

			targetLayer.Opacity = 1;
			oldLayer.Source = null;
			oldLayer.Visibility = Visibility.Collapsed;
			oldLayer.Opacity = 0;

			this._useThumbnailLayerAAsActive = !this._useThumbnailLayerAAsActive;
			this._appliedThumbnailPlan = plan;
			this._pendingThumbnailPlan = null;
		};

		failedHandler = (_, _) => {
			bitmap.ImageOpened -= openedHandler;
			bitmap.ImageFailed -= failedHandler;

			if (this._thumbnailLoadGeneration != generation || this._thumbnailStageRequestId != requestId) {
				return;
			}

			var targetLayer = this.InactiveThumbnailLayer;
			targetLayer.Source = null;
			targetLayer.Visibility = Visibility.Collapsed;
			targetLayer.Opacity = 0;
			this._pendingThumbnailPlan = null;
		};

		bitmap.ImageOpened += openedHandler;
		bitmap.ImageFailed += failedHandler;

		var inactive = this.InactiveThumbnailLayer;
		inactive.Opacity = 0;
		inactive.Visibility = Visibility.Visible;
		inactive.Source = bitmap;
	}

	/// <summary>
	/// サムネイル表示領域のサイズ変更時に Stage 2 の読み込み開始または再デコード判定を行います。
	/// </summary>
	private void ThumbnailHost_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (!this._isLoaded || this._isLargeThumbnailDeferred || this._isThumbnailDismissedForPlayback || this._progressiveThumbnailRequest is null) {
			return;
		}

		if (this._appliedThumbnailPlan is { Stage: DetailImageLoadStage.Thumbnail } && this._pendingThumbnailPlan is null) {
			this.TryStartLargeThumbnailLoad();
			return;
		}

		this.ScheduleThumbnailResizeUpgradeCheck();
	}

	/// <summary>
	/// 表示領域の拡大や DPI 変化に応じて、より高解像度な大きいサムネイルへの再デコードをデバウンス付きでスケジュールします。
	/// </summary>
	private void ScheduleThumbnailResizeUpgradeCheck() {
		if (!this._isLoaded
			|| this._isUnloaded
			|| this._isDisposed
			|| this._isLargeThumbnailDeferred
			|| this._isThumbnailDismissedForPlayback
			|| this._progressiveThumbnailRequest is not { } req
			|| this._appliedThumbnailPlan is not { IsFullResolution: false } currentPlan) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		if (!DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			req.SmallUri,
			req.LargeUri,
			req.SmallThumbnailSize,
			req.LargeThumbnailSize,
			this.thumbnailHost.ActualWidth,
			this.thumbnailHost.ActualHeight,
			scale,
			req.SourceWidth,
			req.SourceHeight,
			out var candidatePlan)) {
			return;
		}

		if (!DetailImageLoadPlanner.ShouldUpgradeDecodeSize(currentPlan, candidatePlan)) {
			return;
		}

		if (this._pendingThumbnailPlan is { } pending && !DetailImageLoadPlanner.ShouldUpgradeDecodeSize(pending, candidatePlan)) {
			return;
		}

		if (this._thumbnailResizeDebounceTimer is null) {
			this._thumbnailResizeDebounceTimer = this.DispatcherQueue.CreateTimer();
			this._thumbnailResizeDebounceTimer.Interval = ThumbnailResizeDebounceInterval;
			this._thumbnailResizeDebounceTimer.IsRepeating = false;
			this._thumbnailResizeDebounceTimer.Tick += this.OnThumbnailResizeDebounceTimerTick;
		}
		this._thumbnailResizeDebounceTimer.Stop();
		this._thumbnailResizeDebounceTimer.Start();
	}

	/// <summary>
	/// サムネイルのリサイズデバウンスタイマー満了時に Stage 2 の再読み込みを試行します。
	/// </summary>
	private void OnThumbnailResizeDebounceTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded) {
			return;
		}
		this.TryStartLargeThumbnailLoad();
	}

	/// <summary>
	/// サムネイル用リサイズデバウンスタイマーを停止します。
	/// </summary>
	private void StopThumbnailResizeDebounceTimer() {
		this._thumbnailResizeDebounceTimer?.Stop();
	}

	/// <summary>
	/// 両サムネイルレイヤーと段階的読み込み状態をすべてクリアします。
	/// </summary>
	private void ClearThumbnailLayers() {
		this._thumbnailLoadGeneration++;
		this._thumbnailStageRequestId++;
		this._isLargeThumbnailDeferred = false;
		this._progressiveThumbnailRequest = null;
		this._appliedThumbnailPlan = null;
		this._pendingThumbnailPlan = null;
		this._hasThumbnailContent = false;

		if (this.imgThumbnailA != null) {
			this.imgThumbnailA.Source = null;
			this.imgThumbnailA.Visibility = Visibility.Collapsed;
			this.imgThumbnailA.Opacity = 0;
		}
		if (this.imgThumbnailB != null) {
			this.imgThumbnailB.Source = null;
			this.imgThumbnailB.Visibility = Visibility.Collapsed;
			this.imgThumbnailB.Opacity = 0;
		}
	}

	/// <summary>
	/// 再生やシーク操作開始時にサムネイルを非表示にし、進行中の Stage 2 読み込みをキャンセルします。
	/// </summary>
	private void DismissThumbnailForPlayback() {
		this._isThumbnailDismissedForPlayback = true;
		this._thumbnailStageRequestId++;
		this._pendingThumbnailPlan = null;
		this.StopThumbnailResizeDebounceTimer();

		var inactive = this.InactiveThumbnailLayer;
		if (inactive != null) {
			inactive.Source = null;
			inactive.Visibility = Visibility.Collapsed;
			inactive.Opacity = 0;
		}

		this.ThumbnailVisibility = Visibility.Collapsed;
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
		this.ScheduleThumbnailResizeUpgradeCheck();
	}

	private static BitmapImage CreateThumbnailBitmapImage(Uri uri, int decodeWidth, int decodeHeight) {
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
	/// 再生・操作が行われるまで実オープンを保留し、サムネイルとメタデータ上の再生時間だけを表示して待機します。
	/// </summary>
	/// <param name="filePath">再生対象の動画ファイルパス。</param>
	/// <param name="knownDuration">DB 等から既知の動画の長さ（不明時は null）。</param>
	public void PrepareDeferredOpen(string? filePath, TimeSpan? knownDuration = null) {
		if (string.IsNullOrEmpty(filePath)) {
			this.Stop();
			return;
		}

		this.CancelPendingLoad();
		this.ClearRepeatRange();
		this.ResetPendingPlaybackOptions();
		this._isUserInteractingWithSlider = false;
		this._isThumbnailDismissedForPlayback = false;
		this._currentFilePath = filePath;

		if (this.Player is { IsDisposed: false } existingPlayer && existingPlayer.Status != Status.Stopped) {
			existingPlayer.Stop();
		}

		this._openCoordinator.PrepareDeferred(filePath, knownDuration);
		this.ScheduleIdlePlayerRelease();
		this.NotifyPlaybackPropertiesChanged();
	}

	/// <summary>
	/// 必要に応じてメディアエンジンを遅延初期化し、指定された動画ファイルを非同期で開きます。
	/// </summary>
	/// <param name="filePath">再生対象の動画ファイルパス。</param>
	/// <param name="autoPlay">オープン完了後に自動再生するかどうか。</param>
	public Task OpenAsync(string filePath, bool autoPlay = false) {
		if (string.IsNullOrEmpty(filePath)) {
			this.Stop();
			return Task.CompletedTask;
		}

		this.CancelPendingLoad();
		this.ClearRepeatRange();
		this.ResetPendingPlaybackOptions();
		this._isUserInteractingWithSlider = false;
		this._isThumbnailDismissedForPlayback = false;
		this._currentFilePath = filePath;

		var postAction = autoPlay ? VideoPostOpenActionKind.Play : VideoPostOpenActionKind.Pause;
		var request = this._openCoordinator.BeginOpen(filePath, autoPlay, postAction);
		this.NotifyPlaybackPropertiesChanged();

		if (request is null || this._isUnloaded || this._isDisposed) {
			return Task.CompletedTask;
		}

		return this.ExecuteOpenRequestAsync(request.Value);
	}

	/// <summary>
	/// オープン要求に基づき、必要に応じてエンジン初期化・プレイヤー生成を行った上で非同期オープンを発行します。
	/// </summary>
	/// <param name="request">オープン要求。</param>
	private async Task ExecuteOpenRequestAsync(VideoOpenRequest request) {
		this.StopIdlePlayerReleaseTimer();

		if (this._isUnloaded || this._isDisposed || this._openCoordinator.CurrentVersion != request.Version) {
			return;
		}

		var player = this.Player;
		if (player == null || player.IsDisposed) {
			var engineService = FlyleafEngineService.Current;
			if (engineService == null) {
				this._openCoordinator.TryCompleteOpen(request.Version, request.FilePath, success: false, out _);
				this.NotifyPlaybackPropertiesChanged();
				return;
			}

			var cts = this.ResetLoadCancellation();
			var token = cts.Token;
			bool initialized;
			try {
				initialized = await engineService.EnsureInitializedAsync(token);
			} catch (OperationCanceledException) {
				return;
			} catch (Exception) {
				if (this._openCoordinator.CurrentVersion == request.Version) {
					this._openCoordinator.TryCompleteOpen(request.Version, request.FilePath, success: false, out _);
					this.NotifyPlaybackPropertiesChanged();
				}
				return;
			} finally {
				if (ReferenceEquals(this._loadCts, cts)) {
					this._loadCts = null;
					cts.Dispose();
				}
			}

			if (token.IsCancellationRequested || this._isUnloaded || this._isDisposed || this._openCoordinator.CurrentVersion != request.Version) {
				return;
			}

			if (!initialized) {
				this._openCoordinator.TryCompleteOpen(request.Version, request.FilePath, success: false, out _);
				this.NotifyPlaybackPropertiesChanged();
				return;
			}

			player = this.Player;
			if (player == null || player.IsDisposed) {
				this._ownedPlayer?.Dispose();
				var config = new FlyleafLib.Config();
				config.Audio.VolumeMax = VideoPlayerAudioStateModel.MaxVolume;
				config.Playback.AutoPlay = request.AutoPlay;
				this._ownedPlayer = new Player(config);
				this.Player = this._ownedPlayer;
				player = this._ownedPlayer;
			}
		}

		if (this._isUnloaded || this._isDisposed || this._openCoordinator.CurrentVersion != request.Version) {
			return;
		}

		if (player.Status != Status.Stopped) {
			player.Stop();
		}

		player.Config.Playback.AutoPlay = request.AutoPlay;
		this._inflightPlayerOpenVersion = request.Version;

		try {
			player.OpenAsync(request.FilePath);
		} catch (Exception) {
			this._openCoordinator.TryCompleteOpen(request.Version, request.FilePath, success: false, out _);
			this.NotifyPlaybackPropertiesChanged();
		}
	}

	/// <summary>
	/// 進行中の動画オープン要求をキャンセルし、現在の再生を停止します。
	/// </summary>
	public void Stop() {
		this._openCoordinator.Stop();
		this._currentFilePath = null;
		this._isUserInteractingWithSlider = false;
		this._isThumbnailDismissedForPlayback = false;
		this.ResetPendingPlaybackOptions();
		this.CancelPendingLoad();
		this.ClearRepeatRange();

		if (this.Player is { IsDisposed: false } player && player.Status != Status.Stopped) {
			player.Stop();
		}

		this.ScheduleIdlePlayerRelease();
		this.NotifyPlaybackPropertiesChanged();
	}

	/// <summary>
	/// 現在の再生を一時停止します。
	/// </summary>
	public void Pause() {
		this.Player?.Pause();
	}

	/// <summary>
	/// 再生位置を指定された時刻へシークします。現在位置との差が 100ms 以下の場合は無視します。
	/// </summary>
	/// <param name="time">シーク先の時刻。</param>
	public void Seek(TimeSpan time) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false, CanPlay: true } player) {
			if (Math.Abs(player.CurTime - time.Ticks) > TimeSpan.FromMilliseconds(100).Ticks) {
				player.CurTime = time.Ticks;
			}
			return;
		}

		if (this._openCoordinator.HasDeferredMedia) {
			var request = this._openCoordinator.RequestSeek(time.Ticks);
			this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
			if (request is { } req) {
				_ = this.ExecuteOpenRequestAsync(req);
			}
		}
	}

	/// <summary>
	/// 指定した位置から再生を始めます。まだ開いていない場合は開き終えてからシークして再生します。
	/// </summary>
	/// <param name="time">再生を始める位置。</param>
	/// <returns>操作を受け付けた場合は <c>true</c>。対象の動画がない場合は <c>false</c>。</returns>
	public bool PlayFrom(TimeSpan time) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false, CanPlay: true } player) {
			player.CurTime = VideoPlaybackHelper.ClampTime(time.Ticks, player.Duration);
			if (player.Status != Status.Playing) {
				player.Play();
			}
			this.DismissThumbnailForPlayback();
			this.NotifyPlaybackPropertiesChanged();
			return true;
		}

		if (this._openCoordinator.HasDeferredMedia) {
			var request = this._openCoordinator.RequestPlayFrom(time.Ticks);
			this.NotifyPlaybackPropertiesChanged();
			if (request is { } req) {
				_ = this.ExecuteOpenRequestAsync(req);
			}
			return true;
		}

		return false;
	}

	/// <summary>
	/// コントロールがロードされたときの初期化および保留中ファイルの再生開始を行います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this._isUnloaded = false;
		this.AttachXamlRoot();
		this._audioSyncCoordinator.Activate();
		if (this.Player != null && !this.Player.IsDisposed) {
			this.SubscribePlayerEvents(this.Player);
			this._audioSyncCoordinator.AttachPlayer();
			this.NotifyPlaybackPropertiesChanged();
		} else if (this._openCoordinator.State == VideoPlayerLoadState.Opening
			&& !string.IsNullOrEmpty(this._openCoordinator.FilePath)) {
			var request = new VideoOpenRequest(
				this._openCoordinator.CurrentVersion,
				this._openCoordinator.FilePath,
				this._openCoordinator.AutoPlayRequested);
			_ = this.ExecuteOpenRequestAsync(request);
		}

		if (!this._isLargeThumbnailDeferred
			&& this._progressiveThumbnailRequest != null
			&& this._appliedThumbnailPlan is { Stage: DetailImageLoadStage.Thumbnail }
			&& this._pendingThumbnailPlan is null) {
			this.TryStartLargeThumbnailLoad();
		}
	}

	/// <summary>
	/// <see cref="AudioState"/> プロパティ変更時に音量同期コーディネーターへ状態モデルを設定します。
	/// </summary>
	/// <param name="newAudioState">新しい音量制御状態モデル。</param>
	private void OnAudioStateChanged(VideoPlayerAudioStateModel? newAudioState) {
		this._audioSyncCoordinator.SetAudioState(newAudioState);
		this.RaisePropertyChanged(nameof(this.CanControlAudio));
	}

	/// <summary>
	/// <see cref="Player"/> プロパティ変更時にイベント購読と表示状態を更新します。
	/// </summary>
	/// <param name="oldPlayer">変更前のプレイヤー。</param>
	/// <param name="newPlayer">変更後のプレイヤー。</param>
	private void OnPlayerChanged(Player? oldPlayer, Player? newPlayer) {
		if (oldPlayer != null) {
			this.UnsubscribePlayerEvents(oldPlayer);
		}

		if (newPlayer != null && !newPlayer.IsDisposed) {
			this._audioSyncCoordinator.AttachPlayer();
			if (!this._isUnloaded && !this._isDisposed) {
				this.SubscribePlayerEvents(newPlayer);
			}
		} else {
			this._audioSyncCoordinator.DetachPlayer();
		}

		this.RaisePropertyChanged(nameof(this.Player));
		this.RaisePropertyChanged(nameof(this.IsPlayerReady));
		this.RaisePropertyChanged(nameof(this.CanControlAudio));
		this.NotifyPlaybackPropertiesChanged();
	}

	/// <summary>
	/// プレイヤーおよび音声オブジェクトのイベント購読を開始します。
	/// </summary>
	/// <param name="player">購読対象のプレイヤー。</param>
	private void SubscribePlayerEvents(Player player) {
		player.PropertyChanged -= this.Player_PropertyChanged;
		player.PropertyChanged += this.Player_PropertyChanged;
		player.OpenCompleted -= this.Player_OpenCompleted;
		player.OpenCompleted += this.Player_OpenCompleted;
		if (player.Audio != null) {
			player.Audio.PropertyChanged -= this.PlayerAudio_PropertyChanged;
			player.Audio.PropertyChanged += this.PlayerAudio_PropertyChanged;
		}
	}

	/// <summary>
	/// プレイヤーおよび音声オブジェクトのイベント購読を解除します。
	/// </summary>
	/// <param name="player">購読解除対象のプレイヤー。</param>
	private void UnsubscribePlayerEvents(Player player) {
		player.PropertyChanged -= this.Player_PropertyChanged;
		player.OpenCompleted -= this.Player_OpenCompleted;
		player.Audio?.PropertyChanged -= this.PlayerAudio_PropertyChanged;
	}

	/// <summary>
	/// プレイヤーの非同期オープン完了通知を受け取り、UI スレッドへディスパッチします。
	/// </summary>
	/// <param name="sender">イベント発生元（<see cref="Player"/>）。</param>
	/// <param name="e">オープン完了イベント引数。</param>
	private void Player_OpenCompleted(object? sender, OpenCompletedArgs e) {
		if (sender is not Player player || e.IsSubtitles) {
			return;
		}

		var completedVersion = this._inflightPlayerOpenVersion;
		this.InvokeOnUiThread(() => this.HandleOpenCompleted(player, completedVersion, e));
	}

	/// <summary>
	/// UI スレッド上で非同期オープン完了後の状態遷移と後処理（再生・シーク・コマ送り）を実行します。
	/// </summary>
	/// <param name="player">完了したプレイヤー。</param>
	/// <param name="completedVersion">発行時の世代番号。</param>
	/// <param name="e">オープン完了イベント引数。</param>
	private void HandleOpenCompleted(Player player, long completedVersion, OpenCompletedArgs e) {
		if (this._isDisposed || this._isUnloaded || !ReferenceEquals(this.Player, player)) {
			if (e.Success && !player.IsDisposed && player.Status != Status.Stopped) {
				player.Stop();
			}
			return;
		}

		if (!this._openCoordinator.TryCompleteOpen(completedVersion, e.Url, e.Success, out var postCommand)) {
			if (completedVersion != this._openCoordinator.CurrentVersion && e.Success && !player.IsDisposed && player.Status != Status.Stopped) {
				player.Stop();
			}
			this.NotifyPlaybackPropertiesChanged();
			return;
		}

		if (this._hasPendingSpeed) {
			player.Speed = this._pendingSpeed;
			this._hasPendingSpeed = false;
		}
		if (this._hasPendingLoopPlayback) {
			player.LoopPlayback = this._pendingLoopPlayback;
			this._hasPendingLoopPlayback = false;
		}

		switch (postCommand.Kind) {
			case VideoPostOpenActionKind.Play:
				if (player.Status != Status.Playing) {
					player.Play();
				}
				this.DismissThumbnailForPlayback();
				break;
			case VideoPostOpenActionKind.Pause:
				if (player.Status == Status.Playing) {
					player.Pause();
				}
				break;
			case VideoPostOpenActionKind.Seek:
				if (player.Status == Status.Playing) {
					player.Pause();
				}
				if (postCommand.TargetTicks is { } target) {
					player.CurTime = VideoPlaybackHelper.ClampTime(target, player.Duration);
				}
				this.DismissThumbnailForPlayback();
				break;
			case VideoPostOpenActionKind.SeekAndPlay:
				if (postCommand.TargetTicks is { } playFrom) {
					player.CurTime = VideoPlaybackHelper.ClampTime(playFrom, player.Duration);
				}
				if (player.Status != Status.Playing) {
					player.Play();
				}
				this.DismissThumbnailForPlayback();
				break;
			case VideoPostOpenActionKind.StepFrameForward:
				if (player.Status == Status.Playing) {
					player.Pause();
				}
				player.ShowFrameNext();
				this.DismissThumbnailForPlayback();
				break;
			case VideoPostOpenActionKind.StepFrameBackward:
				if (player.Status == Status.Playing) {
					player.Pause();
				}
				player.ShowFramePrev();
				this.DismissThumbnailForPlayback();
				break;
		}

		this.NotifyPlaybackPropertiesChanged();
	}

	/// <summary>
	/// プレイヤー音声の音量・ミュート変更通知を処理します。
	/// </summary>
	/// <param name="sender">イベント発生元（<see cref="Audio"/>）。</param>
	/// <param name="e">プロパティ変更イベント引数。</param>
	private void PlayerAudio_PropertyChanged(object? sender, PropertyChangedEventArgs e) {
		if (sender is not Audio audio) {
			return;
		}

		if (e.PropertyName is not (nameof(Audio.Volume) or nameof(Audio.Mute))) {
			return;
		}

		this.InvokeOnUiThread(() => {
			if (this._isDisposed || this._isUnloaded || !ReferenceEquals(this.Player?.Audio, audio)) {
				return;
			}

			this._audioSyncCoordinator.HandlePlayerAudioChanged(audio.Volume, audio.Mute);
		});
	}

	/// <summary>
	/// 現在のプレイヤーへ音量およびミュート状態を適用します。
	/// </summary>
	/// <param name="volume">適用する音量。</param>
	/// <param name="isMuted">適用するミュート状態。</param>
	private void ApplyAudioToPlayer(int volume, bool isMuted) {
		var player = this.Player;
		if (player == null || player.IsDisposed || player.Audio == null) {
			return;
		}

		// Flyleaf の set_Volume は 0 で Mute=true、>0 で Mute=false に変更するため、必ず Volume -> Mute の順で適用する
		player.Audio.Volume = volume;
		player.Audio.Mute = isMuted;
	}

	/// <summary>
	/// 音量・ミュート表示値の変更をバインディング先へ通知します。
	/// </summary>
	/// <param name="volume">変更後の音量。</param>
	/// <param name="isMuted">変更後のミュート状態。</param>
	private void OnAudioDisplayValuesChanged(int volume, bool isMuted) {
		this.RaisePropertyChanged(nameof(this.Volume));
		this.RaisePropertyChanged(nameof(this.IsMuted));
		this.UpdateMuteIcon();
	}

	/// <summary>
	/// 指定されたアクションを UI スレッド上で実行します。
	/// </summary>
	/// <param name="action">実行するアクション。</param>
	private void InvokeOnUiThread(Action action) {
		var queue = this.DispatcherQueue;
		if (queue == null || queue.HasThreadAccess) {
			action();
		} else {
			queue.TryEnqueue(() => {
				action();
			});
		}
	}

	/// <summary>
	/// プレイヤーのステータスおよび再生時刻の変更通知を処理します。
	/// </summary>
	/// <param name="sender">イベント発生元（<see cref="Player"/>）。</param>
	/// <param name="e">プロパティ変更イベント引数。</param>
	private void Player_PropertyChanged(object? sender, PropertyChangedEventArgs e) {
		if (sender is not Player player) {
			return;
		}

		switch (e.PropertyName) {
			case nameof(FlyleafLib.MediaPlayer.Player.Status):
				this.InvokeOnUiThread(() => {
					if (this._isDisposed || this._isUnloaded || !ReferenceEquals(this.Player, player)) {
						return;
					}
					if (player.Status == Status.Playing) {
						this.DismissThumbnailForPlayback();
					}
					this.NotifyPlaybackPropertiesChanged();
				});
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.CurTime):
				this.CurTimeChanged?.Invoke(this, TimeSpan.FromTicks(player.CurTime));
				this.RepeatIfPastEnd(player);
				if (Interlocked.Exchange(ref this._curTimeNotifyPending, 1) == 0) {
					this.InvokeOnUiThread(() => {
						Interlocked.Exchange(ref this._curTimeNotifyPending, 0);
						if (!this._isDisposed && !this._isUnloaded && ReferenceEquals(this.Player, player)) {
							this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
						}
					});
				}
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.Duration):
				this.InvokeOnUiThread(() => {
					if (!this._isDisposed && !this._isUnloaded && ReferenceEquals(this.Player, player)) {
						this.RaisePropertyChanged(nameof(this.DisplayDurationTicks));
					}
				});
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.CanPlay):
				this.InvokeOnUiThread(() => {
					if (!this._isDisposed && !this._isUnloaded && ReferenceEquals(this.Player, player)) {
						this.RaisePropertyChanged(nameof(this.CanInteractWithPlayback));
					}
				});
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.Speed):
				this.InvokeOnUiThread(this.UpdateSpeedLabel);
				break;
		}
	}

	/// <summary>
	/// 再生状態や表示時刻に関わる UI バインディングおよびボタン状態を一括更新します。
	/// </summary>
	private void NotifyPlaybackPropertiesChanged() {
		this.RaisePropertyChanged(nameof(this.CanInteractWithPlayback));
		this.RaisePropertyChanged(nameof(this.DisplayDurationTicks));
		this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
		this.UpdateButtonState();
		this.UpdateThumbnailVisibility();
		this.UpdateSpeedLabel();
	}

	/// <summary>
	/// 再生状態に応じて再生/一時停止ボタンのアイコンを更新します。
	/// </summary>
	private void UpdateButtonState() {
		if (this.btnPlayback == null) {
			return;
		}

		var isPlayingOrStarting = this.Player?.Status == Status.Playing || this._openCoordinator.IsOpeningForPlayback;
		this.btnPlayback.Content = isPlayingOrStarting ? this._iconPause : this._iconPlay;
	}

	/// <summary>
	/// サムネイル画像と再生状態に応じてサムネイルの表示状態を更新します。
	/// </summary>
	private void UpdateThumbnailVisibility() {
		if (this._hasThumbnailContent
			&& !this._isThumbnailDismissedForPlayback
			&& this.Player?.Status != Status.Playing) {
			this.ThumbnailVisibility = Visibility.Visible;
		} else {
			this.ThumbnailVisibility = Visibility.Collapsed;
		}
	}

	/// <summary>
	/// 再生/一時停止ボタンがクリックされたときの処理。待機中なら遅延オープンして再生を開始します。
	/// </summary>
	private void PlaybackButton_Click(object sender, RoutedEventArgs e) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened
			&& this.Player is { IsDisposed: false, CanPlay: true } player) {
			player.TogglePlayPause();
			return;
		}

		if (this._openCoordinator.HasDeferredMedia) {
			var request = this._openCoordinator.RequestPlayToggle();
			this.NotifyPlaybackPropertiesChanged();
			if (request is { } req) {
				_ = this.ExecuteOpenRequestAsync(req);
			}
		}
	}

	/// <summary>
	/// シークバーのポインター操作（クリック・ドラッグ・ホイール操作）時の処理。サムネイルを非表示にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">ポインターイベント引数。</param>
	private void OnSliderPointerAction(object sender, PointerRoutedEventArgs e) {
		this._isUserInteractingWithSlider = true;
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened) {
			this.DismissThumbnailForPlayback();
		}
	}

	/// <summary>
	/// シークバーのキー操作時の処理。サムネイルを非表示にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">キーイベント引数。</param>
	private void OnSliderKeyAction(object sender, KeyRoutedEventArgs e) {
		this._isUserInteractingWithSlider = true;
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened) {
			this.DismissThumbnailForPlayback();
		}
	}

	/// <summary>
	/// 再生位置を指定した時間だけ進めます（負の値なら戻します）。先頭と末尾を超えないようにします。
	/// </summary>
	/// <param name="delta">進める時間。</param>
	/// <returns>再生できる動画があり、操作を受け付けた場合は <c>true</c>。</returns>
	public bool SkipBy(TimeSpan delta) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened
			&& this.Player is { IsDisposed: false, CanPlay: true } player) {
			player.CurTime = VideoPlaybackHelper.ClampTime(player.CurTime + delta.Ticks, player.Duration);
			this.DismissThumbnailForPlayback();
			return true;
		}

		if (this._openCoordinator.HasDeferredMedia) {
			var request = this._openCoordinator.RequestSkipBy(delta);
			this.NotifyPlaybackPropertiesChanged();
			if (request is { } req) {
				_ = this.ExecuteOpenRequestAsync(req);
			}
			return true;
		}

		return false;
	}

	/// <summary>
	/// 拡張操作の表示状態を更新します。
	/// </summary>
	private void UpdateExtendedControlsVisibility() {
		if (this.skipPanel == null) {
			return;
		}
		var visibility = this.ShowExtendedControls ? Visibility.Visible : Visibility.Collapsed;
		this.skipPanel.Visibility = this.ShowExtendedControls || this.ShowFrameControls ? Visibility.Visible : Visibility.Collapsed;
		this.framePanel.Visibility = this.ShowFrameControls ? Visibility.Visible : Visibility.Collapsed;
		this.btnSpeed.Visibility = visibility;
		this.btnMore.Visibility = visibility;
	}

	/// <summary>
	/// ミュート状態に応じてミュートボタンのアイコンを更新します。
	/// </summary>
	private void UpdateMuteIcon() {
		if (this.iconMute == null) {
			return;
		}
		this.iconMute.Glyph = this.IsMuted ? MuteGlyph : VolumeGlyph;
	}

	/// <summary>
	/// 再生速度ボタンの表示を現在の再生速度に合わせます。
	/// </summary>
	private void UpdateSpeedLabel() {
		if (this.btnSpeed == null) {
			return;
		}
		var player = this.Player;
		var speed = player != null && !player.IsDisposed && this._openCoordinator.State == VideoPlayerLoadState.Opened
			? player.Speed
			: this._pendingSpeed;
		this.btnSpeed.Content = VideoPlaybackHelper.FormatSpeed(speed);
	}

	/// <summary>
	/// 待機中に設定された再生速度とループ設定を既定値へ戻します。
	/// </summary>
	private void ResetPendingPlaybackOptions() {
		this._pendingSpeed = 1.0;
		this._hasPendingSpeed = false;
		this._pendingLoopPlayback = false;
		this._hasPendingLoopPlayback = false;
	}

	/// <summary>
	/// A-B リピートの範囲を解除します。
	/// </summary>
	private void ClearRepeatRange() {
		this._repeatStartTicks = null;
		this._repeatEndTicks = null;
	}

	/// <summary>
	/// A-B リピートの範囲が決まっていて再生位置が B 地点を過ぎたら、A 地点へ戻します。
	/// </summary>
	/// <param name="player">再生中のプレイヤー。</param>
	private void RepeatIfPastEnd(Player player) {
		if (this._isRepeatSeeking || !VideoPlaybackHelper.ShouldRepeat(this._repeatStartTicks, this._repeatEndTicks, player.CurTime)) {
			return;
		}
		var start = this._repeatStartTicks!.Value;
		this._isRepeatSeeking = true;
		this.InvokeOnUiThread(() => {
			try {
				if (!player.IsDisposed && ReferenceEquals(this.Player, player)) {
					player.CurTime = start;
				}
			} finally {
				this._isRepeatSeeking = false;
			}
		});
	}

	/// <summary>
	/// 文字列リソースを取得します。
	/// </summary>
	/// <param name="key">リソースキー。</param>
	/// <param name="args">書式の引数。</param>
	/// <returns>文字列。取得できない場合はキー。</returns>
	private static string GetString(string key, params object?[] args) {
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider?.GetString(key, args) ?? key;
	}

	private void SkipBackButton_Click(object sender, RoutedEventArgs e) {
		this.SkipBy(-SkipButtonStep);
	}

	private void SkipForwardButton_Click(object sender, RoutedEventArgs e) {
		this.SkipBy(SkipButtonStep);
	}

	private void FramePrevButton_Click(object sender, RoutedEventArgs e) {
		this.StepFrame(false);
	}

	private void FrameNextButton_Click(object sender, RoutedEventArgs e) {
		this.StepFrame(true);
	}

	/// <summary>
	/// 1 コマ進めます、または戻します。
	/// </summary>
	/// <param name="forward">進める場合は <c>true</c>、戻す場合は <c>false</c>。</param>
	/// <returns>再生できる動画があり、操作を受け付けた場合は <c>true</c>。</returns>
	public bool StepFrame(bool forward) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened
			&& this.Player is { IsDisposed: false, CanPlay: true } player) {
			if (forward) {
				player.ShowFrameNext();
			} else {
				player.ShowFramePrev();
			}
			this.DismissThumbnailForPlayback();
			return true;
		}

		if (this._openCoordinator.HasDeferredMedia) {
			var request = this._openCoordinator.RequestStepFrame(forward);
			this.NotifyPlaybackPropertiesChanged();
			if (request is { } req) {
				_ = this.ExecuteOpenRequestAsync(req);
			}
			return true;
		}

		return false;
	}

	private void MuteButton_Click(object sender, RoutedEventArgs e) {
		this.IsMuted = !this.IsMuted;
	}

	/// <summary>
	/// 再生速度メニューを開くときに、選べる速度を現在の速度に印を付けて並べます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void SpeedFlyout_Opening(object sender, object e) {
		this.speedFlyout.Items.Clear();
		var player = this.Player;
		var isOpened = player != null && !player.IsDisposed && this._openCoordinator.State == VideoPlayerLoadState.Opened;
		var current = isOpened ? player!.Speed : this._pendingSpeed;
		foreach (var speed in VideoPlaybackHelper.SpeedOptions) {
			var item = new RadioMenuFlyoutItem {
				Text = VideoPlaybackHelper.FormatSpeed(speed),
				GroupName = "VideoPlayerSpeed",
				IsChecked = Math.Abs(current - speed) < 0.001,
			};
			var captured = speed;
			item.Click += (_, _) => {
				if (this.Player is { IsDisposed: false } target && this._openCoordinator.State == VideoPlayerLoadState.Opened) {
					target.Speed = captured;
				} else {
					this._pendingSpeed = captured;
					this._hasPendingSpeed = true;
				}
				this.UpdateSpeedLabel();
			};
			this.speedFlyout.Items.Add(item);
		}
	}

	/// <summary>
	/// 「…」メニューを開くときに、ループ・A-B リピート・トラックの状態を反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void MoreFlyout_Opening(object sender, object e) {
		var player = this.Player;
		var isOpened = player != null && !player.IsDisposed && this._openCoordinator.State == VideoPlayerLoadState.Opened;
		this.menuLoop.IsChecked = isOpened ? player!.LoopPlayback : this._pendingLoopPlayback;
		this.menuSetA.Text = this._repeatStartTicks is { } start
			? GetString("VideoPlayer_SetPointAWithTime", VideoPlaybackHelper.FormatTime(start))
			: GetString("VideoPlayer_SetPointA");
		this.menuSetB.Text = this._repeatEndTicks is { } end
			? GetString("VideoPlayer_SetPointBWithTime", VideoPlaybackHelper.FormatTime(end))
			: GetString("VideoPlayer_SetPointB");
		this.menuClearAB.IsEnabled = this._repeatStartTicks.HasValue || this._repeatEndTicks.HasValue;
		this.menuSetThumbnail.IsEnabled = isOpened && player!.CanPlay;

		this.menuAudioTracks.Items.Clear();
		this.menuSubtitleTracks.Items.Clear();
		if (!isOpened) {
			this.menuAudioTracks.Items.Add(CreateNoTrackItem());
			this.menuSubtitleTracks.Items.Add(CreateNoTrackItem());
			return;
		}
		this.AddAudioTrackItems(player!);
		this.AddSubtitleTrackItems(player!);
	}

	/// <summary>
	/// 音声トラックの選択項目を追加します。
	/// </summary>
	/// <param name="player">再生中のプレイヤー。</param>
	private void AddAudioTrackItems(Player player) {
		var streams = player.Audio?.Streams;
		if (streams == null || streams.Count == 0) {
			this.menuAudioTracks.Items.Add(CreateNoTrackItem());
			return;
		}
		var number = 0;
		foreach (var stream in streams) {
			number++;
			var item = new RadioMenuFlyoutItem {
				Text = DescribeStream(stream, number),
				GroupName = "VideoPlayerAudioTrack",
				IsChecked = player.Audio!.IsOpened && player.Audio.StreamIndex == stream.StreamIndex,
			};
			StreamBase captured = stream;
			item.Click += (_, _) => {
				if (!player.IsDisposed) {
					player.OpenAsync(captured);
				}
			};
			this.menuAudioTracks.Items.Add(item);
		}
	}

	/// <summary>
	/// 字幕トラックの選択項目（オフを含む）を追加します。
	/// </summary>
	/// <param name="player">再生中のプレイヤー。</param>
	private void AddSubtitleTrackItems(Player player) {
		var subtitles = player.Subtitles;
		var streams = subtitles?.Streams;
		if (subtitles == null || streams == null || streams.Count == 0) {
			this.menuSubtitleTracks.Items.Add(CreateNoTrackItem());
			return;
		}
		var isShowing = subtitles.Enabled && subtitles.IsOpened;
		var offItem = new RadioMenuFlyoutItem {
			Text = GetString("VideoPlayer_SubtitleOff"),
			GroupName = "VideoPlayerSubtitleTrack",
			IsChecked = !isShowing,
		};
		offItem.Click += (_, _) => {
			if (!player.IsDisposed) {
				subtitles.Enabled = false;
			}
		};
		this.menuSubtitleTracks.Items.Add(offItem);

		var number = 0;
		foreach (var stream in streams) {
			number++;
			var item = new RadioMenuFlyoutItem {
				Text = DescribeStream(stream, number),
				GroupName = "VideoPlayerSubtitleTrack",
				IsChecked = isShowing && subtitles.StreamIndex == stream.StreamIndex,
			};
			StreamBase captured = stream;
			item.Click += (_, _) => {
				if (player.IsDisposed) {
					return;
				}
				subtitles.Enabled = true;
				player.OpenAsync(captured);
			};
			this.menuSubtitleTracks.Items.Add(item);
		}
	}

	/// <summary>
	/// 選べるトラックが無いことを示す項目を作ります。
	/// </summary>
	/// <returns>押せない項目。</returns>
	private static MenuFlyoutItem CreateNoTrackItem() {
		return new MenuFlyoutItem {
			Text = GetString("VideoPlayer_NoTracks"),
			IsEnabled = false,
		};
	}

	/// <summary>
	/// トラックの表示名を作ります。タイトルと言語があれば添えます。
	/// </summary>
	/// <param name="stream">トラック。</param>
	/// <param name="number">1 から始まるトラック番号。</param>
	/// <returns>表示名。</returns>
	private static string DescribeStream(StreamBase stream, int number) {
		var details = new[] { stream.Title, stream.Language?.ToString() }
			.Where(x => !string.IsNullOrWhiteSpace(x))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();
		var name = GetString("VideoPlayer_TrackFormat", number);
		return details.Length == 0 ? name : $"{name} ({string.Join(", ", details)})";
	}

	private void LoopMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.Player is { IsDisposed: false } player && this._openCoordinator.State == VideoPlayerLoadState.Opened) {
			player.LoopPlayback = this.menuLoop.IsChecked;
		} else {
			this._pendingLoopPlayback = this.menuLoop.IsChecked;
			this._hasPendingLoopPlayback = true;
		}
	}

	private void SetAMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.Player is { IsDisposed: false, CanPlay: true } player) {
			this._repeatStartTicks = player.CurTime;
			if (this._repeatEndTicks is { } end && end <= player.CurTime) {
				this._repeatEndTicks = null;
			}
		}
	}

	private void SetBMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		// A 地点が無ければ先頭から B 地点までを繰り返す
		this._repeatStartTicks ??= 0;
		if (player.CurTime > this._repeatStartTicks) {
			this._repeatEndTicks = player.CurTime;
		}
	}

	private void ClearABMenuItem_Click(object sender, RoutedEventArgs e) {
		this.ClearRepeatRange();
	}

	private void SetThumbnailMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.Player is { IsDisposed: false, CanPlay: true } player) {
			this.SetThumbnailRequested?.Invoke(this, TimeSpan.FromTicks(player.CurTime));
		}
	}

	/// <summary>
	/// 今のフレームを PNG で「ピクチャ\MediaDeck」へ保存し、保存先を通知します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void SaveSnapshotMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		var notificationService = Ioc.Default.GetService<IAppNotificationService>();
		var path = VideoPlaybackHelper.CreateSnapshotPath(
			Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
			this._currentFilePath,
			TimeSpan.FromTicks(player.CurTime),
			DateTime.Now);
		var cancellationToken = this._loadCts?.Token ?? CancellationToken.None;
		try {
			await Task.Run(() => {
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				player.TakeSnapshotToFile(path);
			}, cancellationToken);
			notificationService?.Notify(AppNotification.Success(GetString("VideoPlayer_SnapshotSaved", path)));
		} catch (Exception) {
			notificationService?.Notify(AppNotification.Error(GetString("VideoPlayer_SnapshotFailed")));
		}
	}

	/// <summary>
	/// コントロールがアンロードされた際のクリーンアップを行います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		this._isLoaded = false;
		this._isUnloaded = true;
		this._openCoordinator.Stop();
		this.StopIdlePlayerReleaseTimer();
		this.StopThumbnailResizeDebounceTimer();
		this.DetachXamlRoot();
		this.ClearThumbnailLayers();
		this.CancelPendingLoad();
		this._audioSyncCoordinator.Deactivate();
		this.ReleaseOwnedPlayer();
	}

	/// <summary>
	/// プレイヤーが非アクティブのまま一定時間経過したらリソースを解放するタイマーを開始します。
	/// </summary>
	private void ScheduleIdlePlayerRelease() {
		if (this._ownedPlayer == null || this._isUnloaded || this._isDisposed || this.DispatcherQueue == null) {
			return;
		}

		if (this._idleReleaseTimer is null) {
			this._idleReleaseTimer = this.DispatcherQueue.CreateTimer();
			this._idleReleaseTimer.Interval = IdlePlayerReleaseDelay;
			this._idleReleaseTimer.IsRepeating = false;
			this._idleReleaseTimer.Tick += this.OnIdleReleaseTimerTick;
		}
		this._idleReleaseTimer.Stop();
		this._idleReleaseTimer.Start();
	}

	/// <summary>
	/// アイドル解放タイマーを停止します。
	/// </summary>
	private void StopIdlePlayerReleaseTimer() {
		this._idleReleaseTimer?.Stop();
	}

	/// <summary>
	/// アイドルタイムアウト時に停止中の所有プレイヤーを解放します。
	/// </summary>
	private void OnIdleReleaseTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) {
		if (this._isDisposed || this._isUnloaded) {
			return;
		}

		if (this._openCoordinator.State is VideoPlayerLoadState.Idle or VideoPlayerLoadState.Standby
			&& (this._ownedPlayer is null || this._ownedPlayer.IsDisposed || this._ownedPlayer.Status == Status.Stopped)) {
			this.ReleaseOwnedPlayer();
		}
	}

	/// <summary>
	/// 待機中のエンジン初期化キャンセルトークンを更新して返します。
	/// </summary>
	/// <returns>新しいキャンセルトークンソース。</returns>
	private CancellationTokenSource ResetLoadCancellation() {
		this.CancelPendingLoad();
		var cts = new CancellationTokenSource();
		this._loadCts = cts;
		return cts;
	}

	/// <summary>
	/// 進行中のエンジン初期化待機をキャンセルして破棄します。
	/// </summary>
	private void CancelPendingLoad() {
		var cts = this._loadCts;
		this._loadCts = null;
		if (cts != null) {
			cts.Cancel();
			cts.Dispose();
		}
	}

	/// <summary>
	/// このコントロールが所有するプレイヤーを停止および破棄します。
	/// </summary>
	private void ReleaseOwnedPlayer() {
		this._audioSyncCoordinator.DetachPlayer();
		var player = this._ownedPlayer;
		this._ownedPlayer = null;
		if (player != null) {
			this.UnsubscribePlayerEvents(player);
			player.Stop();
			player.Dispose();
			if (ReferenceEquals(this.Player, player)) {
				this.Player = null;
			}
		} else if (this.Player != null) {
			this.UnsubscribePlayerEvents(this.Player);
			this.Player.Pause();
		}
	}

	/// <summary>
	/// <see cref="PropertyChanged"/> イベントを発火します。
	/// </summary>
	/// <param name="propertyName">変更されたプロパティ名。</param>
	private void RaisePropertyChanged(string propertyName) {
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}

	/// <summary>
	/// リソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._isDisposed = true;
		this._isLoaded = false;
		this._isUnloaded = true;
		this._openCoordinator.Stop();
		this.StopIdlePlayerReleaseTimer();
		this.StopThumbnailResizeDebounceTimer();
		this.DetachXamlRoot();
		this.ClearThumbnailLayers();

		this._loadCts?.Cancel();
		this._loadCts?.Dispose();
		this._loadCts = null;

		if (this.Player != null) {
			this.UnsubscribePlayerEvents(this.Player);
		}
		this._audioSyncCoordinator.Dispose();

		this._ownedPlayer?.Stop();
		this._ownedPlayer?.Dispose();
		this._ownedPlayer = null;
		this.Player = null;
	}
}