using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using FlyleafLib.MediaFramework.MediaRenderer;
using FlyleafLib.MediaPlayer;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.Services;
using MediaDeck.MediaItemTypes.Video.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Video.Controls;

/// <summary>
/// 動画再生を行う共通プレイヤーコントロール。
/// </summary>
public sealed partial class VideoPlayerControl : UserControl, INotifyPropertyChanged, IDisposable {
	/// <summary>
	/// スキップボタンで進める・戻す時間。
	/// </summary>
	public static readonly TimeSpan SkipButtonStep = TimeSpan.FromSeconds(10);

	/// <summary>
	/// 映像にフォーカスがあるときに、プレイヤーのキー割り当てのうち使えるようにする操作。
	/// </summary>
	private static readonly HashSet<KeyBindingAction> AllowedKeyBindingActions = [
		KeyBindingAction.TogglePlayPause,
		KeyBindingAction.ToggleMute,
		KeyBindingAction.VolumeUp,
		KeyBindingAction.VolumeDown,
		KeyBindingAction.SeekToStart,
		KeyBindingAction.SeekToEnd,
		KeyBindingAction.SpeedAdd,
		KeyBindingAction.SpeedAdd2,
		KeyBindingAction.SpeedRemove,
		KeyBindingAction.SpeedRemove2,
	];

	private const string VolumeIconGlyph = "\uE767";
	private const string MuteIconGlyph = "\uE74F";
	private static readonly TimeSpan IdlePlayerReleaseDelay = TimeSpan.FromSeconds(60);
	private static readonly TimeSpan ThumbnailResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	private sealed record ProgressiveThumbnailRequest(
		string SmallUri,
		string? LargeUri,
		int SmallThumbnailSize,
		int? LargeThumbnailSize,
		int? SourceWidth,
		int? SourceHeight);

	private readonly VideoPlayerAudioSyncCoordinator _audioSyncCoordinator;
	private readonly VideoPlayerOpenCoordinator _openCoordinator = new();
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _idleReleaseTimer;
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _thumbnailResizeDebounceTimer;
	private XamlRoot? _attachedXamlRoot;
	private CancellationTokenSource? _loadCts;
	private Player? _ownedPlayer;
	private readonly SerialDisposable _fileReleaseRegistration = new();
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
	private bool _isUnloaded;
	private bool _isDisposed;
	private bool _hasPlayedCurrentMedia;
	private string? _currentFilePath;
	private Rect _videoBounds;

	/// <summary>
	/// プロパティ変更通知イベント。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// プレイヤーの現在再生位置が変更されたときに発生します。
	/// </summary>
	public event EventHandler<TimeSpan>? CurTimeChanged;

	/// <summary>
	/// 再生中の動画の再生位置を、UI スレッドで知らせます。再生を始めた動画だけが対象で、再生が進んだとき、一時停止・再生終了のとき、
	/// 別のファイルへの切り替えなどで動画を閉じる直前に発生します。
	/// </summary>
	public event EventHandler<VideoPlaybackPositionReport>? PlaybackPositionReported;

	/// <summary>
	/// 動画を開けなかったことを、UI スレッドで知らせます。別の動画への切り替えなどで取り消した場合は発生しません。
	/// </summary>
	public event EventHandler<VideoOpenFailure>? OpenFailed;

	/// <summary>
	/// 動画を最後まで再生して止まったことを、UI スレッドで知らせます。ループ再生がオンの場合は発生しません。
	/// プレイヤーの通知の途中で発生するため、動画を閉じたり切り替えたりする処理は、通知が終わってから行ってください。
	/// </summary>
	public event EventHandler? PlaybackEnded;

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
				// 動画を開いてシークバーの最大値が決まると、バーから今の位置がそのまま書き戻される。シークし直すと手前のキーフレームに戻るため、同じ位置なら何もしない
				if (Math.Abs(value - player.CurTime) >= TimeSpan.TicksPerMillisecond) {
					player.CurTime = value;
				}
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
	/// 現在の動画がオープン済みかどうかを取得します。
	/// </summary>
	public bool IsOpened {
		get {
			return this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false };
		}
	}

	/// <summary>
	/// 映像を表示している範囲を、このコントロールの幅と高さを 1 とした割合で取得します。拡大や移動にも追従し、拡大中は 0 から 1 の範囲をはみ出します。
	/// 動画を開いていない場合は、幅も高さも 0 です。
	/// </summary>
	public Rect VideoBounds {
		get {
			return this.IsOpened ? this._videoBounds : default;
		}
	}

	/// <summary>
	/// 動画を再生中かどうかを取得します。
	/// </summary>
	public bool IsPlaying {
		get {
			return this.IsOpened && this.Player!.Status == Status.Playing;
		}
	}

	/// <summary>
	/// 動画を最後まで再生して止まっているかどうかを取得します。
	/// </summary>
	public bool IsEnded {
		get {
			return this.IsOpened && this.Player!.Status == Status.Ended;
		}
	}

	/// <summary>
	/// 映像だけを再生するプレビュー用として使うかどうかを取得します。
	/// <c>true</c> の場合は音声と字幕を処理せず、プレイヤー自身のキー・マウス操作も受け付けません。
	/// </summary>
	public bool IsPreviewOnly {
		get;
	}

	/// <summary>
	/// 映像の縦横比を変えて、表示領域いっぱいに引き伸ばすかどうかを取得します。
	/// <c>false</c> の場合は縦横比を保ち、余った部分を空けます。
	/// </summary>
	/// <remarks>
	/// Flyleaf は、回転情報のある動画を開いたあとに引き伸ばしへ切り替えると比率を取り違えるため、作るときにだけ指定できます。
	/// </remarks>
	public bool IsVideoStretched {
		get;
	}

	/// <summary>
	/// <see cref="Seek"/> で指定した位置に、正確に合わせるかどうかを取得または設定します。
	/// <c>false</c> の場合はすぐに表示できるように、指定した位置の手前のキーフレームに合わせます（動画によっては何秒もずれます）。
	/// シークバーの操作は、動かしている間の反応を優先するため対象にしません。
	/// </summary>
	public bool IsSeekAccurate {
		get;
		set;
	}

	/// <summary>
	/// 現在開いている（または遅延待機中の）動画ファイルパスを取得します。
	/// </summary>
	public string? CurrentFilePath {
		get {
			return this._currentFilePath;
		}
	}

	/// <summary>
	/// 再生/一時停止ボタンに表示するシンボルを取得します。
	/// </summary>
	public Symbol PlayPauseSymbol {
		get {
			return (this.Player?.Status == Status.Playing || this._openCoordinator.IsOpeningForPlayback) ? Symbol.Pause : Symbol.Play;
		}
	}

	/// <summary>
	/// ミュート状態に応じた音量アイコンのグリフを取得します。
	/// </summary>
	public string MuteGlyph {
		get {
			return this.IsMuted ? MuteIconGlyph : VolumeIconGlyph;
		}
	}

	/// <summary>
	/// 再生速度を取得または設定します。未オープン時に設定された値はオープン完了後に適用されます。
	/// </summary>
	public double Speed {
		get {
			return this.IsOpened ? this.Player!.Speed : this._pendingSpeed;
		}

		set {
			if (this.IsOpened) {
				this.Player!.Speed = value;
			} else {
				this._pendingSpeed = value;
			}
			this.RaisePropertyChanged(nameof(this.Speed));
			this.RaisePropertyChanged(nameof(this.SpeedLabel));
		}
	}

	/// <summary>
	/// 表示用の再生速度ラベルを取得します。
	/// </summary>
	public string SpeedLabel {
		get {
			return VideoPlaybackHelper.FormatSpeed(this.Speed);
		}
	}

	/// <summary>
	/// ループ再生を行うかどうかを取得または設定します。未オープン時に設定された値はオープン完了後に適用されます。
	/// </summary>
	public bool LoopPlayback {
		get {
			return this.IsOpened ? this.Player!.LoopPlayback : this._pendingLoopPlayback;
		}

		set {
			if (this.IsOpened) {
				this.Player!.LoopPlayback = value;
			} else {
				this._pendingLoopPlayback = value;
			}
			this.RaisePropertyChanged(nameof(this.LoopPlayback));
		}
	}

	/// <summary>
	/// 映像領域でのマウス操作（Flyleaf 側の既定のマウスバインディング）を有効にするかどうかを取得または設定します。
	/// 映像のクリックで再生と一時停止を切り替える場合など、Flyleaf 側の操作と競合させたくないときに <c>false</c> を指定します。
	/// </summary>
	public bool IsMouseBindingsEnabled {
		get {
			return this.flyleafHost.MouseBindings;
		}

		set {
			this.flyleafHost.MouseBindings = value;
		}
	}

	/// <summary>
	/// <see cref="VideoPlayerControl"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoPlayerControl() : this(false) {
	}

	/// <summary>
	/// 用途を指定して、<see cref="VideoPlayerControl"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="isPreviewOnly">映像だけを再生するプレビュー用にする場合は <c>true</c>。</param>
	/// <param name="isVideoStretched">映像の縦横比を変えて、表示領域いっぱいに引き伸ばす場合は <c>true</c>。</param>
	public VideoPlayerControl(bool isPreviewOnly, bool isVideoStretched = false) {
		this.IsPreviewOnly = isPreviewOnly;
		this.IsVideoStretched = isVideoStretched;
		this._audioSyncCoordinator = new VideoPlayerAudioSyncCoordinator(
			this.ApplyAudioToPlayer,
			this.OnAudioDisplayValuesChanged,
			this.InvokeOnUiThread);
		this.InitializeComponent();
		if (isPreviewOnly) {
			this.IsTabStop = false;
			this.IsHitTestVisible = false;
			this.flyleafHost.IsTabStop = false;
			this.flyleafHost.KeyBindings = false;
			this.flyleafHost.MouseBindings = false;
		}
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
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
		TransparencyBackground.SetThumbnailPath(this.thumbnailBackdropA, smallThumbnailUri);
		TransparencyBackground.SetThumbnailPath(this.thumbnailBackdropB, smallThumbnailUri);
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
	/// <param name="startPosition">最初の再生を始める位置（先頭から始める場合は null）。</param>
	public void PrepareDeferredOpen(string? filePath, TimeSpan? knownDuration = null, TimeSpan? startPosition = null) {
		if (string.IsNullOrEmpty(filePath)) {
			this.Stop();
			return;
		}

		this.CompletePlaybackPositionReport();
		this.CancelPendingLoad();
		this.ResetPendingPlaybackOptions();
		this._isUserInteractingWithSlider = false;
		this._isThumbnailDismissedForPlayback = false;
		this._currentFilePath = filePath;

		if (this.Player is { IsDisposed: false } existingPlayer && existingPlayer.Status != Status.Stopped) {
			existingPlayer.Stop();
		}
		this._fileReleaseRegistration.Disposable = null;

		this._openCoordinator.PrepareDeferred(filePath, knownDuration, startPosition);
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

		this.CompletePlaybackPositionReport();
		this.CancelPendingLoad();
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
				this.FailOpen(request.Version, request.FilePath, "Media engine is not available.");
				return;
			}

			var cts = this.ResetLoadCancellation();
			var token = cts.Token;
			bool initialized;
			try {
				initialized = await engineService.EnsureInitializedAsync(token);
			} catch (OperationCanceledException) {
				return;
			} catch (Exception ex) {
				this.FailOpen(request.Version, request.FilePath, ex.Message);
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
				this.FailOpen(request.Version, request.FilePath, "Media engine is not available.");
				return;
			}

			player = this.Player;
			if (player == null || player.IsDisposed) {
				this._ownedPlayer?.Dispose();
				var config = new FlyleafLib.Config();
				config.Audio.VolumeMax = VideoPlayerAudioStateModel.MaxVolume;
				config.Playback.AutoPlay = request.AutoPlay;
				this._ownedPlayer = new Player(config);
				RemoveUnsupportedKeyBindings(this._ownedPlayer);
				if (this.IsPreviewOnly) {
					this._ownedPlayer.Audio.Enabled = false;
					this._ownedPlayer.Subtitles.Enabled = false;
				}
				if (this.IsVideoStretched) {
					this._ownedPlayer.Renderer.AspectRatio = FlyleafLib.AspectRatio.Fill;
				}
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
		if (!this.IsPreviewOnly) {
			// プレイヤーは使い回すため、前の動画で変えた拡大率と表示位置を戻す
			player.Renderer?.ResetViewport();
		}

		player.Config.Playback.AutoPlay = request.AutoPlay;
		this._inflightPlayerOpenVersion = request.Version;
		this._fileReleaseRegistration.Disposable = Ioc.Default.GetService<IOpenFileReleaseService>()?.Register(this.CloseFile);

		try {
			player.OpenAsync(request.FilePath);
		} catch (Exception ex) {
			this.FailOpen(request.Version, request.FilePath, ex.Message);
		}
	}

	/// <summary>
	/// プレイヤーの既定のキー割り当てから、アプリの操作とぶつかるもの（録画・ファイルを開く・停止など）を外します。
	/// 映像をクリックするとプレイヤーの部品がフォーカスを受け取り、割り当てのあるキーをアプリより先に処理するためです。
	/// </summary>
	/// <param name="player">対象のプレイヤー。</param>
	private static void RemoveUnsupportedKeyBindings(Player player) {
		player.Config.Playback.KeyBindings.Keys.RemoveAll(x => !AllowedKeyBindingActions.Contains(x.Action));
	}

	/// <summary>
	/// 動画を開けなかったときに、再生前の状態へ戻して知らせます。別の動画に切り替わっている場合は何もしません。
	/// </summary>
	/// <param name="version">失敗したオープン要求の世代番号。</param>
	/// <param name="filePath">開けなかった動画のパス。</param>
	/// <param name="reason">開けなかった理由。</param>
	private void FailOpen(long version, string filePath, string? reason) {
		if (this._openCoordinator.CurrentVersion != version) {
			return;
		}
		this._openCoordinator.TryCompleteOpen(version, filePath, success: false, out _);
		this.NotifyPlaybackPropertiesChanged();
		this.OpenFailed?.Invoke(this, new VideoOpenFailure(filePath, reason));
	}

	/// <summary>
	/// 進行中の動画オープン要求をキャンセルし、現在の再生を停止します。
	/// </summary>
	public void Stop() {
		this.CompletePlaybackPositionReport();
		this._openCoordinator.Stop();
		this._currentFilePath = null;
		this._isUserInteractingWithSlider = false;
		this._isThumbnailDismissedForPlayback = false;
		this.ResetPendingPlaybackOptions();
		this.CancelPendingLoad();
		this.ResetPendingPlaybackOptions();

		if (this.Player is { IsDisposed: false } player && player.Status != Status.Stopped) {
			player.Stop();
		}
		this._fileReleaseRegistration.Disposable = null;

		this.ScheduleIdlePlayerRelease();
		this.NotifyPlaybackPropertiesChanged();
	}

	/// <summary>
	/// 指定したファイルを開いていれば閉じ、同じ位置から再生できる待機状態に戻します。
	/// プレイヤーは一時停止や再生終了のあとも動画を開いたままにし、その間はファイルの名前の変更や移動ができないため、
	/// 動画を開いている間だけ <see cref="IOpenFileReleaseService"/> に登録しておき、その前に呼び出してもらいます。
	/// </summary>
	/// <param name="filePaths">閉じるファイルのパス。</param>
	private void CloseFile(IReadOnlySet<string> filePaths) {
		if (this._currentFilePath is not { } filePath
			|| !filePaths.Contains(filePath)
			|| this._openCoordinator.State is not (VideoPlayerLoadState.Opening or VideoPlayerLoadState.Opened)) {
			return;
		}
		var duration = TimeSpan.FromTicks(this.DisplayDurationTicks);
		var position = TimeSpan.FromTicks(this.Player?.Status == Status.Ended ? 0 : this.DisplayCurTimeTicks);
		var speed = this.Speed;
		var isLoop = this.LoopPlayback;
		this.PrepareDeferredOpen(filePath, duration, position);
		this.Speed = speed;
		this.LoopPlayback = isLoop;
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
				this.SeekPlayer(player, time.Ticks);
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
	/// 開いているプレイヤーの再生位置を変えます。<see cref="IsSeekAccurate"/> が <c>true</c> の場合は、指定した位置に正確に合わせます。
	/// </summary>
	/// <param name="player">対象のプレイヤー。</param>
	/// <param name="ticks">シーク先の再生位置（Ticks）。</param>
	private void SeekPlayer(Player player, long ticks) {
		if (this.IsSeekAccurate) {
			player.SeekAccurate((int)Math.Min(int.MaxValue, ticks / TimeSpan.TicksPerMillisecond));
		} else {
			player.CurTime = ticks;
		}
	}

	/// <summary>
	/// 指定した位置から再生を始めます。まだ開いていない場合は開き終えてからシークして再生します。
	/// </summary>
	/// <param name="time">再生を始める位置。</param>
	/// <returns>操作を受け付けた場合は <c>true</c>。対象の動画がない場合は <c>false</c>。</returns>
	public bool PlayFrom(TimeSpan time) {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened && this.Player is { IsDisposed: false, CanPlay: true } player) {
			// 最後まで再生した直後は Play() が無視されるが、シークが終わったところでプレイヤーが再生を始める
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
		if (player.Renderer is { } renderer) {
			renderer.ViewportChanged -= this.Renderer_ViewportChanged;
			renderer.ViewportChanged += this.Renderer_ViewportChanged;
		}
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
		player.Renderer?.ViewportChanged -= this.Renderer_ViewportChanged;
		player.Audio?.PropertyChanged -= this.PlayerAudio_PropertyChanged;
	}

	/// <summary>
	/// 映像を表示する範囲の変更通知を受け取り、<see cref="VideoBounds"/> に反映します。
	/// 描画用のスレッドから呼ばれるため、範囲はここで読み取り、反映だけを UI スレッドで行います。
	/// </summary>
	/// <param name="sender">イベント発生元（<see cref="Renderer"/>）。</param>
	/// <param name="e">イベント引数。</param>
	private void Renderer_ViewportChanged(object? sender, EventArgs e) {
		if (sender is not Renderer { ControlWidth: > 0 and var width, ControlHeight: > 0 and var height } renderer) {
			return;
		}
		var viewport = renderer.Viewport;
		var bounds = new Rect(
			(double)viewport.X / width,
			(double)viewport.Y / height,
			(double)viewport.Width / width,
			(double)viewport.Height / height);
		this.InvokeOnUiThread(() => {
			this._videoBounds = bounds;
			this.RaisePropertyChanged(nameof(this.VideoBounds));
		});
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

		if (!e.Success && this._openCoordinator is { State: VideoPlayerLoadState.Opening, FilePath: { } filePath } && !player.WasOpenCancelled(e)) {
			this.FailOpen(completedVersion, filePath, e.Error);
			return;
		}
		if (!this._openCoordinator.TryCompleteOpen(completedVersion, e.Url, e.Success, out var postCommand)) {
			if (completedVersion != this._openCoordinator.CurrentVersion && e.Success && !player.IsDisposed && player.Status != Status.Stopped) {
				player.Stop();
			}
			this.NotifyPlaybackPropertiesChanged();
			return;
		}

		// プレイヤーは使い回すため、設定を変えていない場合も渡して、前の動画の設定が残らないようにする
		player.Speed = this._pendingSpeed;
		player.LoopPlayback = this._pendingLoopPlayback;
		// 最後まで再生したあとのシークで再生を続ける（ループを含む）ための設定。先頭から再生が始まらないように自動再生なしで開いた場合も、開いたあとはそろえる
		player.Config.Playback.AutoPlay = true;
		if (postCommand.Kind is VideoPostOpenActionKind.Play or VideoPostOpenActionKind.SeekAndPlay) {
			this._hasPlayedCurrentMedia = true;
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
					this.SeekPlayer(player, VideoPlaybackHelper.ClampTime(target, player.Duration));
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
		this.RaisePropertyChanged(nameof(this.MuteGlyph));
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
						this._hasPlayedCurrentMedia = true;
						this.DismissThumbnailForPlayback();
					} else if (player.Status is Status.Paused or Status.Ended) {
						this.ReportPlaybackPosition(isSuspended: true);
					}
					this.NotifyPlaybackPropertiesChanged();
					// ループ再生でも、先頭へ戻る前に一度「終わった」状態になる
					if (this.IsEnded && !this.LoopPlayback) {
						this.PlaybackEnded?.Invoke(this, EventArgs.Empty);
					}
				});
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.CurTime):
				this.CurTimeChanged?.Invoke(this, TimeSpan.FromTicks(player.CurTime));
				if (Interlocked.Exchange(ref this._curTimeNotifyPending, 1) == 0) {
					this.InvokeOnUiThread(() => {
						Interlocked.Exchange(ref this._curTimeNotifyPending, 0);
						if (!this._isDisposed && !this._isUnloaded && ReferenceEquals(this.Player, player)) {
							this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
							this.ReportPlaybackPosition(isSuspended: false);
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
				this.InvokeOnUiThread(() => {
					if (!this._isDisposed && !this._isUnloaded && ReferenceEquals(this.Player, player)) {
						this.RaisePropertyChanged(nameof(this.Speed));
						this.RaisePropertyChanged(nameof(this.SpeedLabel));
					}
				});
				break;
		}
	}

	/// <summary>
	/// 開いている動画を再生したことがあれば、今の再生位置を <see cref="PlaybackPositionReported"/> で知らせます。
	/// 再生せずに位置だけを動かした動画は、再生をやめた位置がないため知らせません。
	/// </summary>
	/// <param name="isSuspended">再生の区切りかどうか。</param>
	private void ReportPlaybackPosition(bool isSuspended) {
		if (!this._hasPlayedCurrentMedia
			|| this._openCoordinator.State != VideoPlayerLoadState.Opened
			|| this.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		var positionTicks = player.Status == Status.Ended ? player.Duration : player.CurTime;
		this.PlaybackPositionReported?.Invoke(
			this,
			new VideoPlaybackPositionReport(TimeSpan.FromTicks(positionTicks), TimeSpan.FromTicks(player.Duration), isSuspended));
	}

	/// <summary>
	/// 開いている動画の最後の再生位置を知らせ、次に再生を始めるまで知らせないようにします。
	/// プレイヤーを止めると再生位置が失われるため、動画を閉じる前に呼び出します。
	/// </summary>
	public void CompletePlaybackPositionReport() {
		this.ReportPlaybackPosition(isSuspended: true);
		this._hasPlayedCurrentMedia = false;
	}

	/// <summary>
	/// 再生状態や表示時刻に関わる UI バインディングを一括更新します。
	/// </summary>
	private void NotifyPlaybackPropertiesChanged() {
		this.RaisePropertyChanged(nameof(this.CanInteractWithPlayback));
		this.RaisePropertyChanged(nameof(this.IsOpened));
		this.RaisePropertyChanged(nameof(this.VideoBounds));
		this.RaisePropertyChanged(nameof(this.IsPlaying));
		this.RaisePropertyChanged(nameof(this.DisplayDurationTicks));
		this.RaisePropertyChanged(nameof(this.DisplayCurTimeTicks));
		this.RaisePropertyChanged(nameof(this.PlayPauseSymbol));
		this.RaisePropertyChanged(nameof(this.Speed));
		this.RaisePropertyChanged(nameof(this.SpeedLabel));
		this.RaisePropertyChanged(nameof(this.LoopPlayback));
		this.UpdateThumbnailVisibility();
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
	/// 再生と一時停止を切り替えます。待機中の場合は遅延オープンして再生を開始し、最後まで再生したあとの場合は最初から再生します。
	/// </summary>
	public void TogglePlayPause() {
		if (this._openCoordinator.State == VideoPlayerLoadState.Opened
			&& this.Player is { IsDisposed: false, CanPlay: true } player) {
			if (player.Status == Status.Ended) {
				this.PlayFrom(TimeSpan.Zero);
				return;
			}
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
	/// 再生を始めます。待機中の場合は遅延オープンして再生を開始し、最後まで再生したあとの場合は最初から再生します。
	/// すでに再生しているか、再生するために開いている途中の場合は何もしません。
	/// </summary>
	public void StartPlayback() {
		if (!this.IsPlaying && !this._openCoordinator.IsOpeningForPlayback) {
			this.TogglePlayPause();
		}
	}

	/// <summary>
	/// ミュート状態を切り替えます。
	/// </summary>
	public void ToggleMute() {
		this.IsMuted = !this.IsMuted;
	}

	/// <summary>
	/// シークバーの操作開始を通知します。オープン済みの場合はサムネイルを非表示にします。
	/// </summary>
	public void NotifySeekInteraction() {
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
	/// 待機中に設定された再生速度とループ設定を既定値へ戻します。
	/// </summary>
	private void ResetPendingPlaybackOptions() {
		this._pendingSpeed = 1.0;
		this._pendingLoopPlayback = false;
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

	/// <summary>
	/// コントロールがアンロードされた際のクリーンアップを行います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this.CompletePlaybackPositionReport();
		this._isLoaded = false;
		this._isUnloaded = true;
		this._fileReleaseRegistration.Disposable = null;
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
		this._fileReleaseRegistration.Dispose();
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