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
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.Services;
using MediaDeck.MediaItemTypes.Video.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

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

	private readonly SymbolIcon _iconPlay = new(Symbol.Play);
	private readonly SymbolIcon _iconPause = new(Symbol.Pause);
	private readonly VideoPlayerAudioSyncCoordinator _audioSyncCoordinator;
	private CancellationTokenSource? _loadCts;
	private Player? _ownedPlayer;
	private string? _pendingFilePath;
	private long _openRequestVersion;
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
			new PropertyMetadata(null, (d, e) => ((VideoPlayerControl)d).UpdateThumbnailVisibility()));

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
	/// 必要に応じてメディアエンジンを遅延初期化し、指定された動画ファイルを開いて一時停止状態で待機します。
	/// </summary>
	/// <param name="filePath">再生対象の動画ファイルパス。</param>
	public async Task OpenAsync(string filePath) {
		if (string.IsNullOrEmpty(filePath)) {
			this.Stop();
			return;
		}

		this._pendingFilePath = filePath;
		this._currentFilePath = filePath;
		this.ClearRepeatRange();
		var requestVersion = ++this._openRequestVersion;

		if (this._isUnloaded || this._isDisposed) {
			return;
		}

		if (this.Player is { IsDisposed: false } existingPlayer) {
			existingPlayer.Open(filePath);
			existingPlayer.Pause();
			return;
		}

		var engineService = FlyleafEngineService.Current;
		if (engineService == null) {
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
			return;
		} finally {
			if (ReferenceEquals(this._loadCts, cts)) {
				this._loadCts = null;
				cts.Dispose();
			}
		}

		if (!initialized || token.IsCancellationRequested || this._isUnloaded || this._isDisposed || this._openRequestVersion != requestVersion) {
			return;
		}

		var player = this.Player;
		if (player == null || player.IsDisposed) {
			this._ownedPlayer?.Dispose();
			var config = new FlyleafLib.Config();
			config.Audio.VolumeMax = VideoPlayerAudioStateModel.MaxVolume;
			this._ownedPlayer = new Player(config);
			this.Player = this._ownedPlayer;
			player = this._ownedPlayer;
		}

		player.Open(filePath);
		player.Pause();
	}

	/// <summary>
	/// 進行中の動画オープン要求をキャンセルし、現在の再生を停止します。
	/// </summary>
	public void Stop() {
		++this._openRequestVersion;
		this._pendingFilePath = null;
		this.CancelPendingLoad();
		this.Player?.Stop();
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
		var player = this.Player;
		if (player == null || player.IsDisposed) {
			return;
		}

		if (Math.Abs(player.CurTime - time.Ticks) > TimeSpan.FromMilliseconds(100).Ticks) {
			player.CurTime = time.Ticks;
		}
	}

	/// <summary>
	/// コントロールがロードされたときの初期化および保留中ファイルの再生開始を行います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isUnloaded = false;
		this._audioSyncCoordinator.Activate();
		if (this.Player != null && !this.Player.IsDisposed) {
			this.SubscribePlayerEvents(this.Player);
			this._audioSyncCoordinator.AttachPlayer();
			this.UpdateButtonState();
		} else if (!string.IsNullOrEmpty(this._pendingFilePath)) {
			_ = this.OpenAsync(this._pendingFilePath);
		}
	}

	/// <summary>
	/// <see cref="AudioState"/> プロパティ変更時に音量同期コーディネーターへ状態モデルを設定します。
	/// </summary>
	/// <param name="newAudioState">新しい音量制御状態モデル。</param>
	private void OnAudioStateChanged(VideoPlayerAudioStateModel? newAudioState) {
		this._audioSyncCoordinator.SetAudioState(newAudioState);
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
		this.UpdateButtonState();
		this.UpdateThumbnailVisibility();
		this.UpdateSpeedLabel();
	}

	/// <summary>
	/// プレイヤーおよび音声オブジェクトのイベント購読を開始します。
	/// </summary>
	/// <param name="player">購読対象のプレイヤー。</param>
	private void SubscribePlayerEvents(Player player) {
		player.PropertyChanged -= this.Player_PropertyChanged;
		player.PropertyChanged += this.Player_PropertyChanged;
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
		player.Audio?.PropertyChanged -= this.PlayerAudio_PropertyChanged;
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
				this.DispatcherQueue?.TryEnqueue(() => {
					this.UpdateButtonState();

					if (this.Player?.Status == Status.Playing) {
						this.ThumbnailVisibility = Visibility.Collapsed;
					}
				});
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.CurTime):
				this.CurTimeChanged?.Invoke(this, TimeSpan.FromTicks(player.CurTime));
				this.RepeatIfPastEnd(player);
				break;

			case nameof(FlyleafLib.MediaPlayer.Player.Speed):
				this.DispatcherQueue?.TryEnqueue(this.UpdateSpeedLabel);
				break;
		}
	}

	/// <summary>
	/// 再生状態に応じて再生/一時停止ボタンのアイコンを更新します。
	/// </summary>
	private void UpdateButtonState() {
		if (this.btnPlayback == null) {
			return;
		}

		this.btnPlayback.Content = this.Player?.Status == Status.Playing ? this._iconPause : this._iconPlay;
	}

	/// <summary>
	/// サムネイル画像と再生状態に応じてサムネイルの表示状態を更新します。
	/// </summary>
	private void UpdateThumbnailVisibility() {
		if (this.ThumbnailSource != null && this.Player?.Status != Status.Playing) {
			this.ThumbnailVisibility = Visibility.Visible;
		} else {
			this.ThumbnailVisibility = Visibility.Collapsed;
		}
	}

	/// <summary>
	/// シークバーのポインター操作（クリック・ドラッグ・ホイール操作）時の処理。サムネイルを非表示にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">ポインターイベント引数。</param>
	private void OnSliderPointerAction(object sender, PointerRoutedEventArgs e) {
		this.ThumbnailVisibility = Visibility.Collapsed;
	}

	/// <summary>
	/// シークバーのキー操作時の処理。サムネイルを非表示にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">キーイベント引数。</param>
	private void OnSliderKeyAction(object sender, KeyRoutedEventArgs e) {
		this.ThumbnailVisibility = Visibility.Collapsed;
	}

	/// <summary>
	/// 再生位置を指定した時間だけ進めます（負の値なら戻します）。先頭と末尾を超えないようにします。
	/// </summary>
	/// <param name="delta">進める時間。</param>
	/// <returns>再生できる動画があり、操作を受け付けた場合は <c>true</c>。</returns>
	public bool SkipBy(TimeSpan delta) {
		var player = this.Player;
		if (player == null || player.IsDisposed || !player.CanPlay) {
			return false;
		}

		player.CurTime = VideoPlaybackHelper.ClampTime(player.CurTime + delta.Ticks, player.Duration);
		this.ThumbnailVisibility = Visibility.Collapsed;
		return true;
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
		this.btnSpeed.Content = VideoPlaybackHelper.FormatSpeed(player == null || player.IsDisposed ? 1 : player.Speed);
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
		if (this.Player is not { IsDisposed: false, CanPlay: true } player) {
			return false;
		}
		if (forward) {
			player.ShowFrameNext();
		} else {
			player.ShowFramePrev();
		}
		this.ThumbnailVisibility = Visibility.Collapsed;
		return true;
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
		var current = player == null || player.IsDisposed ? 1 : player.Speed;
		foreach (var speed in VideoPlaybackHelper.SpeedOptions) {
			var item = new RadioMenuFlyoutItem {
				Text = VideoPlaybackHelper.FormatSpeed(speed),
				GroupName = "VideoPlayerSpeed",
				IsChecked = Math.Abs(current - speed) < 0.001,
			};
			var captured = speed;
			item.Click += (_, _) => {
				if (this.Player is { IsDisposed: false } target) {
					target.Speed = captured;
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
		var isReady = player != null && !player.IsDisposed;
		this.menuLoop.IsChecked = isReady && player!.LoopPlayback;
		this.menuSetA.Text = this._repeatStartTicks is { } start
			? GetString("VideoPlayer_SetPointAWithTime", VideoPlaybackHelper.FormatTime(start))
			: GetString("VideoPlayer_SetPointA");
		this.menuSetB.Text = this._repeatEndTicks is { } end
			? GetString("VideoPlayer_SetPointBWithTime", VideoPlaybackHelper.FormatTime(end))
			: GetString("VideoPlayer_SetPointB");
		this.menuClearAB.IsEnabled = this._repeatStartTicks.HasValue || this._repeatEndTicks.HasValue;
		this.menuSetThumbnail.IsEnabled = isReady && player!.CanPlay;

		this.menuAudioTracks.Items.Clear();
		this.menuSubtitleTracks.Items.Clear();
		if (!isReady) {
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
		if (this.Player is { IsDisposed: false } player) {
			player.LoopPlayback = this.menuLoop.IsChecked;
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
		this._isUnloaded = true;
		++this._openRequestVersion;
		this.CancelPendingLoad();
		this._audioSyncCoordinator.Deactivate();
		this.ReleaseOwnedPlayer();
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
		this._isUnloaded = true;
		++this._openRequestVersion;
		this._pendingFilePath = null;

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