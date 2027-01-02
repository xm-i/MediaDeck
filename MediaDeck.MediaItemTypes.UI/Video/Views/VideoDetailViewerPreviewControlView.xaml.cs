using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using FlyleafLib.MediaFramework.MediaStream;
using FlyleafLib.MediaPlayer;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Controls;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.Services;
using MediaDeck.MediaItemTypes.Video.Utils;
using MediaDeck.MediaItemTypes.Video.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.MediaItemTypes.UI.Video.Views;

/// <summary>
/// ビデオプレビュー詳細ビューのコントロール。
/// </summary>
public sealed partial class VideoDetailViewerPreviewControlView : VideoDetailViewerPreviewControlViewUserControl, ISeekablePreview, IDeferredDetailPreview, IPlayablePreview {
	/// <summary>
	/// 操作バーを 1 行から 2 行のコンパクト配置へ切り替える幅のしきい値。
	/// </summary>
	private const double CompactTransportBarThreshold = 520;

	/// <summary>
	/// コンパクト配置で 10 秒戻す・進めるボタンを表示し続ける最小幅。
	/// </summary>
	private const double CompactSkipButtonsMinWidth = 190;

	private readonly ILogger<VideoDetailViewerPreviewControlView>? _logger = Ioc.Default.GetService<ILogger<VideoDetailViewerPreviewControlView>>();
	private readonly IVideoResumePositionService? _resumePositionService = Ioc.Default.GetService<IVideoResumePositionService>();
	private readonly UiConfigModel? _uiConfig = Ioc.Default.GetService<UiConfigModel>();
	private readonly SerialDisposable _loopDefaultSubscription = new();
	private IMediaItemModel? _playbackFile;
	private bool _isSettingThumbnail;
	private bool _deferLargeThumbnailOnNextViewModelChange;
	private long? _repeatStartTicks;
	private long? _repeatEndTicks;
	private int _isRepeatSeeking;
	private bool? _isCompactTransportBar;
	private bool? _areSkipButtonsVisible;
	private bool _isSeekBarOnly;

	/// <summary>
	/// 操作ボタンを表示せず、シークバーだけを表示するかどうかを取得または設定します。
	/// 有効時は Flyleaf 側のマウス操作も止め、映像のクリックでフォーカスがプレイヤーへ移らないようにします。
	/// </summary>
	public bool IsSeekBarOnly {
		get {
			return this._isSeekBarOnly;
		}

		set {
			if (this._isSeekBarOnly == value) {
				return;
			}
			this._isSeekBarOnly = value;
			this.PlayerControl.IsMouseBindingsEnabled = !value;
			this.UpdateTransportBarLayout(this.ActualWidth);
		}
	}

	/// <inheritdoc />
	public event EventHandler? PlaybackEnded;

	/// <inheritdoc />
	public event EventHandler? PlaybackFailed;

	/// <summary>
	/// プレイヤーインスタンスを取得します。未初期化の場合は null を返します。
	/// </summary>
	public Player? Player {
		get {
			return this.PlayerControl.Player;
		}
	}

	/// <summary>
	/// <see cref="VideoDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.PlayerControl.AudioState = VideoPlayerAudioStateResolver.TryResolve(VideoPlayerContextIds.DetailViewer);
		this.PlayerControl.CurTimeChanged += this.OnPlayerCurTimeChanged;
		this.PlayerControl.PlaybackPositionReported += this.OnPlaybackPositionReported;
		this.PlayerControl.OpenFailed += this.OnPlayerOpenFailed;
		this.PlayerControl.PlaybackEnded += this.OnPlayerPlaybackEnded;
		this.SeekBar.Released += this.OnSeekBarReleased;
		this.VideoArea.AddHandler(UIElement.TappedEvent, new TappedEventHandler(this.VideoArea_Tapped), handledEventsToo: true);
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// コントロールが表示されたときに、現在の幅に合わせて操作バーの配置を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.UpdateTransportBarLayout(this.ActualWidth);
	}

	/// <summary>
	/// 表示幅が変わったときに、操作バーの配置を切り替えます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">サイズ変更イベント引数。</param>
	private void Root_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateTransportBarLayout(e.NewSize.Width);
	}

	/// <summary>
	/// 動画のファイルを開いているかどうか（サムネイルを表示しているだけの間は <c>false</c>）を取得します。
	/// </summary>
	public bool IsOpened {
		get {
			return this.PlayerControl.IsOpened;
		}
	}

	/// <inheritdoc />
	public void TogglePlayPause() {
		this.PlayerControl.TogglePlayPause();
	}

	/// <inheritdoc />
	public void ToggleMute() {
		this.PlayerControl.ToggleMute();
	}

	/// <inheritdoc />
	public bool StepFrame(bool forward) {
		return this.PlayerControl.StepFrame(forward);
	}

	/// <summary>
	/// 映像領域のクリック（タップ）で再生と一時停止を切り替えます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">タップイベント引数。</param>
	private void VideoArea_Tapped(object sender, TappedRoutedEventArgs e) {
		this.PlayerControl.TogglePlayPause();
		e.Handled = true;
	}

	/// <summary>
	/// 幅に応じて、操作バーをシークバー専用・1 行の通常配置・2 行のコンパクト配置に切り替えます。
	/// </summary>
	/// <param name="width">コントロールの幅。</param>
	private void UpdateTransportBarLayout(double width) {
		if (this.IsSeekBarOnly) {
			this._isCompactTransportBar = null;
			this._areSkipButtonsVisible = null;
			this.TransportBar.Padding = new Thickness(8, 2, 8, 2);
			this.TransportBar.ColumnSpacing = 0;
			this.TransportBar.RowSpacing = 0;
			Grid.SetRow(this.SeekBar, 0);
			Grid.SetColumn(this.SeekBar, 0);
			Grid.SetColumnSpan(this.SeekBar, 3);
			this.SeekBar.Margin = new Thickness(0);
			this.SeekBar.IsCompact = true;
			this.PlaybackControls.Visibility = Visibility.Collapsed;
			this.RightControls.Visibility = Visibility.Collapsed;
			return;
		}

		this.PlaybackControls.Visibility = Visibility.Visible;
		this.RightControls.Visibility = Visibility.Visible;

		if (!double.IsFinite(width) || width <= 0) {
			return;
		}
		var isCompact = width < CompactTransportBarThreshold;
		var showSkipButtons = !isCompact || width >= CompactSkipButtonsMinWidth;
		if (this._isCompactTransportBar == isCompact && this._areSkipButtonsVisible == showSkipButtons) {
			return;
		}
		this._isCompactTransportBar = isCompact;
		this._areSkipButtonsVisible = showSkipButtons;

		var compactVisibility = isCompact ? Visibility.Visible : Visibility.Collapsed;
		var wideVisibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
		var skipVisibility = showSkipButtons ? Visibility.Visible : Visibility.Collapsed;

		this.TransportBar.Padding = isCompact ? new Thickness(4) : new Thickness(8);
		this.TransportBar.ColumnSpacing = isCompact ? 4 : 12;
		this.TransportBar.RowSpacing = isCompact ? 4 : 0;

		if (isCompact) {
			Grid.SetRow(this.SeekBar, 0);
			Grid.SetColumn(this.SeekBar, 0);
			Grid.SetColumnSpan(this.SeekBar, 3);
			Grid.SetRow(this.PlaybackControls, 1);
			Grid.SetRow(this.RightControls, 1);
			this.SeekBar.Margin = new Thickness(4, 0, 4, 0);
			this.SeekBar.IsCompact = true;
			var compactPadding = new Thickness(8, 4, 8, 4);
			this.btnPlayPause.Padding = compactPadding;
			this.btnSkipBack.Padding = compactPadding;
			this.btnSkipForward.Padding = compactPadding;
			this.btnAudioFlyout.Padding = compactPadding;
			this.btnMore.Padding = compactPadding;
		} else {
			Grid.SetRow(this.SeekBar, 0);
			Grid.SetColumn(this.SeekBar, 1);
			Grid.SetColumnSpan(this.SeekBar, 1);
			Grid.SetRow(this.PlaybackControls, 0);
			Grid.SetRow(this.RightControls, 0);
			this.SeekBar.Margin = new Thickness(8, 0, 8, 0);
			this.SeekBar.IsCompact = false;
			this.btnPlayPause.ClearValue(Control.PaddingProperty);
			this.btnSkipBack.ClearValue(Control.PaddingProperty);
			this.btnSkipForward.ClearValue(Control.PaddingProperty);
			this.btnAudioFlyout.ClearValue(Control.PaddingProperty);
			this.btnMore.ClearValue(Control.PaddingProperty);
		}

		this.btnPlayFromStart.Visibility = wideVisibility;
		this.btnSkipBack.Visibility = skipVisibility;
		this.btnSkipForward.Visibility = skipVisibility;
		this.btnSpeed.Visibility = wideVisibility;
		this.btnMute.Visibility = wideVisibility;
		this.sliderVolume.Visibility = wideVisibility;
		this.btnAudioFlyout.Visibility = compactVisibility;

		this.menuPlayFromStart.Visibility = compactVisibility;
		this.menuSpeed.Visibility = compactVisibility;
		this.menuCompactSeparator.Visibility = compactVisibility;
	}

	/// <inheritdoc />
	public bool SkipBy(TimeSpan delta) {
		return this.PlayerControl.SkipBy(delta);
	}

	/// <inheritdoc />
	public bool PlayFrom(TimeSpan position) {
		return this.PlayerControl.PlayFrom(position);
	}

	/// <inheritdoc />
	public void Play() {
		this.PlayerControl.StartPlayback();
	}

	/// <summary>
	/// 動画を開けなかったことを通知します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">開けなかった動画と理由。</param>
	private void OnPlayerOpenFailed(object? sender, VideoOpenFailure e) {
		this._logger?.LogWarning("Failed to open video {FilePath}: {Reason}", e.FilePath, e.Reason);
		Ioc.Default.GetService<IAppNotificationService>()?.Notify(AppNotification.Error(GetString("VideoPlayer_OpenFailed", Path.GetFileName(e.FilePath))));
		this.PostPlaybackEvent(() => this.PlaybackFailed?.Invoke(this, EventArgs.Empty));
	}

	/// <summary>
	/// 動画の再生が終わったことを知らせます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnPlayerPlaybackEnded(object? sender, EventArgs e) {
		this.PostPlaybackEnded();
	}

	/// <summary>
	/// シークバーを最後までドラッグしている間に再生が終わっていたら、離したときに知らせます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnSeekBarReleased(object? sender, EventArgs e) {
		if (this.PlayerControl.IsEnded) {
			this.PostPlaybackEnded();
		}
	}

	/// <summary>
	/// 再生が終わったままであれば、<see cref="PlaybackEnded"/> を発生させます。A-B リピート中は、A 地点へ戻って再生を続けるため知らせません。
	/// シークバーを押している間は、次の動画へ移ると押したままの操作がその動画に効いてしまうため、離すまで待ちます。
	/// </summary>
	private void PostPlaybackEnded() {
		this.PostPlaybackEvent(() => {
			if (this.PlayerControl.IsEnded
				&& !this.SeekBar.IsPressed
				&& !VideoPlaybackHelper.ShouldRepeat(this._repeatStartTicks, this._repeatEndTicks, long.MaxValue)) {
				this.PlaybackEnded?.Invoke(this, EventArgs.Empty);
			}
		});
	}

	/// <summary>
	/// 再生が終わったことや開けなかったことを、プレイヤーの通知が終わってから知らせます。
	/// 受け取った側が動画を閉じたり切り替えたりするためです。待つ間に別の動画へ移った場合と、シークバーだけを出すプレビューでは知らせません。
	/// </summary>
	/// <param name="raise">イベントを発生させる処理。</param>
	private void PostPlaybackEvent(Action raise) {
		if (this.IsSeekBarOnly || this._playbackFile is not { } file) {
			return;
		}
		this.DispatcherQueue.TryEnqueue(() => {
			if (this.IsLoaded && ReferenceEquals(this._playbackFile, file)) {
				raise();
			}
		});
	}

	/// <summary>
	/// 再生/一時停止ボタンがクリックされたときに再生状態を切り替えます。
	/// </summary>
	private void PlaybackButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.TogglePlayPause();
	}

	/// <summary>
	/// 最初から再生ボタンがクリックされたときに、続きの位置があっても先頭から再生します。
	/// </summary>
	private void PlayFromStartButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.PlayFrom(TimeSpan.Zero);
	}

	/// <summary>
	/// 10 秒戻すボタンがクリックされたときに再生位置を戻します。
	/// </summary>
	private void SkipBackButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.SkipBy(-VideoPlayerControl.SkipButtonStep);
	}

	/// <summary>
	/// 10 秒進めるボタンがクリックされたときに再生位置を進めます。
	/// </summary>
	private void SkipForwardButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.SkipBy(VideoPlayerControl.SkipButtonStep);
	}

	/// <summary>
	/// ミュートボタンがクリックされたときにミュート状態を切り替えます。
	/// </summary>
	private void MuteButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.ToggleMute();
	}

	/// <summary>
	/// 再生速度メニューを開くときに、選べる速度を現在の速度に印を付けて並べます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void SpeedFlyout_Opening(object sender, object e) {
		this.PopulateSpeedItems(this.speedFlyout.Items);
	}

	/// <summary>
	/// 指定したメニューへ再生速度の選択肢を並べます。
	/// </summary>
	/// <param name="items">追加先のメニュー項目コレクション。</param>
	private void PopulateSpeedItems(System.Collections.Generic.IList<MenuFlyoutItemBase> items) {
		items.Clear();
		var current = this.PlayerControl.Speed;
		foreach (var speed in VideoPlaybackHelper.SpeedOptions) {
			var item = new RadioMenuFlyoutItem {
				Text = VideoPlaybackHelper.FormatSpeed(speed),
				GroupName = "VideoPlayerSpeed",
				IsChecked = Math.Abs(current - speed) < 0.001,
			};
			var captured = speed;
			item.Click += (_, _) => {
				this.PlayerControl.Speed = captured;
			};
			items.Add(item);
		}
	}

	/// <summary>
	/// 「…」メニューを開くときに、ループ・A-B リピート・トラックの状態を反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void MoreFlyout_Opening(object sender, object e) {
		var isOpened = this.PlayerControl.IsOpened;
		var player = this.PlayerControl.Player;
		if (this.menuSpeed.Visibility == Visibility.Visible) {
			this.PopulateSpeedItems(this.menuSpeed.Items);
		}
		this.menuLoop.IsChecked = this.PlayerControl.LoopPlayback;
		this.menuSetA.Text = this._repeatStartTicks is { } start
			? GetString("VideoPlayer_SetPointAWithTime", VideoPlaybackHelper.FormatTime(start))
			: GetString("VideoPlayer_SetPointA");
		this.menuSetB.Text = this._repeatEndTicks is { } end
			? GetString("VideoPlayer_SetPointBWithTime", VideoPlaybackHelper.FormatTime(end))
			: GetString("VideoPlayer_SetPointB");
		this.menuClearAB.IsEnabled = this._repeatStartTicks.HasValue || this._repeatEndTicks.HasValue;
		this.menuSetThumbnail.IsEnabled = isOpened && player is { CanPlay: true };

		this.menuAudioTracks.Items.Clear();
		this.menuSubtitleTracks.Items.Clear();
		if (!isOpened || player == null) {
			this.menuAudioTracks.Items.Add(CreateNoTrackItem());
			this.menuSubtitleTracks.Items.Add(CreateNoTrackItem());
			return;
		}
		this.AddAudioTrackItems(player);
		this.AddSubtitleTrackItems(player);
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
	/// トラックの言語を、表示言語での言語名（日本語表示なら「英語」など）にします。
	/// </summary>
	/// <remarks>
	/// <c>Language.ToString()</c> は英語名（<c>English</c>）や ISO のコードを返すため使わない。
	/// .NET の <see cref="System.Globalization.CultureInfo.DisplayName"/> は、起動時に表示言語へ合わせた UI カルチャの言語で返る。
	/// 言語が判別できないトラックは、元のコードがあればそれを、なければ何も添えない。
	/// </remarks>
	/// <param name="language">トラックの言語。</param>
	/// <returns>言語名。添えるものがない場合は <see langword="null"/>。</returns>
	private static string? DescribeLanguage(FlyleafLib.Language? language) {
		if (language is null) {
			return null;
		}
		return language.TopCulture is { } culture ? culture.DisplayName : language.OriginalInput;
	}

	/// <summary>
	/// トラックの表示名を作ります。タイトルと言語があれば添えます。
	/// </summary>
	/// <param name="stream">トラック。</param>
	/// <param name="number">1 から始まるトラック番号。</param>
	/// <returns>表示名。</returns>
	private static string DescribeStream(StreamBase stream, int number) {
		var details = new[] { stream.Title, DescribeLanguage(stream.Language) }
			.OfType<string>()
			.Where(x => !string.IsNullOrWhiteSpace(x))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();
		var name = GetString("VideoPlayer_TrackFormat", number);
		if (details.Length == 0) {
			return name;
		}
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider is null
			? $"{name} ({string.Join(", ", details)})"
			: provider.FormatParenthesized(name, provider.JoinList(details));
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

	/// <summary>
	/// ループ再生メニュー項目が切り替えられたときに再生設定へ反映します。
	/// </summary>
	private void LoopMenuItem_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.LoopPlayback = this.menuLoop.IsChecked;
	}

	/// <summary>
	/// 現在の再生位置を A-B リピートの A 地点に設定します。
	/// </summary>
	private void SetAMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.PlayerControl.Player is { IsDisposed: false, CanPlay: true } player) {
			this._repeatStartTicks = player.CurTime;
			if (this._repeatEndTicks is { } end && end <= player.CurTime) {
				this._repeatEndTicks = null;
			}
		}
	}

	/// <summary>
	/// 現在の再生位置を A-B リピートの B 地点に設定します。
	/// </summary>
	private void SetBMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.PlayerControl.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		// A 地点が無ければ先頭から B 地点までを繰り返す
		this._repeatStartTicks ??= 0;
		if (player.CurTime > this._repeatStartTicks) {
			this._repeatEndTicks = player.CurTime;
		}
	}

	/// <summary>
	/// A-B リピートの範囲を解除します。
	/// </summary>
	private void ClearABMenuItem_Click(object sender, RoutedEventArgs e) {
		this.ClearRepeatRange();
	}

	/// <summary>
	/// A-B リピートの範囲をクリアします。
	/// </summary>
	private void ClearRepeatRange() {
		this._repeatStartTicks = null;
		this._repeatEndTicks = null;
	}

	/// <summary>
	/// プレイヤーの現在時刻変化通知を受け、A-B リピートの折り返しを判定します。
	/// ワーカースレッドから発火するため UI 要素へは直接アクセスしません。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="curTime">現在の再生位置。</param>
	private void OnPlayerCurTimeChanged(object? sender, TimeSpan curTime) {
		if (!VideoPlaybackHelper.ShouldRepeat(this._repeatStartTicks, this._repeatEndTicks, curTime.Ticks)) {
			return;
		}
		if (Interlocked.CompareExchange(ref this._isRepeatSeeking, 1, 0) != 0) {
			return;
		}

		var queue = this.DispatcherQueue;
		if (queue == null || !queue.TryEnqueue(() => {
			try {
				if (this.IsLoaded && this.PlayerControl.Player is { IsDisposed: false } player && this._repeatStartTicks is { } start) {
					player.CurTime = start;
				}
			} finally {
				Interlocked.Exchange(ref this._isRepeatSeeking, 0);
			}
		})) {
			Interlocked.Exchange(ref this._isRepeatSeeking, 0);
		}
	}

	/// <summary>
	/// プレイヤーから知らされた再生位置を、次に続きから再生するための位置として記録します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="report">再生位置。</param>
	private void OnPlaybackPositionReported(object? sender, VideoPlaybackPositionReport report) {
		if (this._playbackFile is { } file) {
			this._resumePositionService?.Report(file, report.Position, report.Duration, report.IsSuspended);
		}
	}

	/// <summary>
	/// 「現在のフレームをサムネイルに設定」が選ばれたとき、その再生位置のフレームでサムネイルを作り直して保存します。
	/// </summary>
	private async void SetThumbnailMenuItem_Click(object sender, RoutedEventArgs e) {
		if (this.PlayerControl.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		var time = TimeSpan.FromTicks(player.CurTime);
		if (this.ViewModel is not { } fileViewModel || this._isSettingThumbnail) {
			return;
		}
		this._isSettingThumbnail = true;
		var notificationService = Ioc.Default.GetService<IAppNotificationService>();
		var stringProvider = Ioc.Default.GetService<IStringProvider>();
		try {
			var succeeded = await SetThumbnailAsync(fileViewModel, time);
			var key = succeeded ? "VideoPlayer_ThumbnailSet" : "VideoPlayer_ThumbnailFailed";
			var message = stringProvider?.GetString(key) ?? key;
			notificationService?.Notify(succeeded ? AppNotification.Success(message) : AppNotification.Error(message));
		} catch (Exception ex) {
			this._logger?.LogError(ex, "動画のサムネイル設定に失敗しました。Path={Path}", fileViewModel.FilePath);
			var message = stringProvider?.GetString("VideoPlayer_ThumbnailFailed") ?? "VideoPlayer_ThumbnailFailed";
			notificationService?.Notify(AppNotification.Error(message));
		} finally {
			this._isSettingThumbnail = false;
		}
	}

	/// <summary>
	/// 今のフレームを PNG で「ピクチャ\MediaDeck」へ保存し、保存先を通知します。
	/// </summary>
	private async void SaveSnapshotMenuItem_Click(object sender, RoutedEventArgs e) {
		if (!this.IsLoaded || this.PlayerControl.Player is not { IsDisposed: false, CanPlay: true } player) {
			return;
		}
		var notificationService = Ioc.Default.GetService<IAppNotificationService>();
		var path = VideoPlaybackHelper.CreateSnapshotPath(
			Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
			this.PlayerControl.CurrentFilePath,
			TimeSpan.FromTicks(player.CurTime),
			DateTime.Now);
		try {
			await Task.Run(() => {
				ObjectDisposedException.ThrowIf(player.IsDisposed, player);
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				player.TakeSnapshotToFile(path);
				if (!File.Exists(path)) {
					// 保存できる映像がないときは、例外を投げずに終わる
					throw new IOException($"The snapshot was not saved: {path}");
				}
			});
			notificationService?.Notify(AppNotification.Success(GetString("VideoPlayer_SnapshotSaved", path)));
		} catch (Exception ex) {
			this._logger?.LogWarning(ex, "Failed to save a snapshot of {FilePath}", this.PlayerControl.CurrentFilePath);
			notificationService?.Notify(AppNotification.Error(GetString("VideoPlayer_SnapshotFailed")));
		}
	}

	/// <summary>
	/// サムネイル選択画面と同じ処理で、指定した再生位置のフレームからサムネイルを作って保存します。
	/// </summary>
	/// <param name="fileViewModel">対象の動画。</param>
	/// <param name="time">再生位置。</param>
	/// <returns>保存できた場合は <c>true</c>。</returns>
	private static async Task<bool> SetThumbnailAsync(IMediaItemViewModel fileViewModel, TimeSpan time) {
		using var picker = Ioc.Default.GetRequiredService<VideoThumbnailPickerViewModel>();
		await picker.LoadAsync(fileViewModel);
		picker.Time.Value = time;
		await picker.RecreateThumbnailAsync();
		if (picker.HasError.Value || picker.CandidateThumbnail.Value is null) {
			return false;
		}
		await picker.SaveAsync();
		return picker.IsSaved.Value;
	}

	/// <inheritdoc />
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferLargeThumbnailOnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ApplyViewModel(item, startStage2Immediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferLargeThumbnailOnNextViewModelChange = false;
		}
	}

	/// <inheritdoc />
	public void PromotePreview() {
		this.PlayerControl.PromoteLargeThumbnail();
	}

	/// <summary>
	/// ViewModelが変更された際の処理。300px サムネイルの即表示と大きいサムネイルへの段階的差し替え、
	/// およびメタデータ上の再生時間を用いた遅延オープン待機を設定します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		if (newViewModel is null) {
			this.ClearRepeatRange();
			this._loopDefaultSubscription.Disposable = null;
			this.PlayerControl.Stop();
			this._playbackFile = null;
			this.PlayerControl.ClearThumbnail();
			base.OnViewModelChanged(oldViewModel, newViewModel);
			return;
		}

		this.ApplyViewModel(newViewModel, startStage2Immediately: !this._deferLargeThumbnailOnNextViewModelChange);
		base.OnViewModelChanged(oldViewModel, newViewModel);
	}

	/// <summary>
	/// 対象アイテムのサムネイルおよび遅延オープン待機状態をプレイヤーへ適用します。
	/// </summary>
	/// <param name="newViewModel">表示対象のファイル ViewModel。</param>
	/// <param name="startStage2Immediately">大きいサムネイルの読み込みを即座に開始するかどうか。</param>
	private void ApplyViewModel(IMediaItemViewModel newViewModel, bool startStage2Immediately) {
		this.ClearRepeatRange();
		TimeSpan? knownDuration = newViewModel.FileModel.Duration is { } seconds and > 0
			? TimeSpan.FromSeconds(seconds)
			: null;
		// 同じ動画を表示し直す場合も最新の位置から始められるよう、今の再生位置を記録してから続きの位置を取得する
		this.PlayerControl.CompletePlaybackPositionReport();
		this._playbackFile = newViewModel.FileModel;
		this.PlayerControl.PrepareDeferredOpen(
			newViewModel.FilePath,
			knownDuration,
			this._resumePositionService?.GetResumePosition(newViewModel.FileModel));
		this.SubscribeLoopDefault();
		this.PlayerControl.SetProgressiveThumbnail(
			newViewModel.ThumbnailFilePath.Value,
			newViewModel.LargeThumbnailFilePath.Value,
			newViewModel.FileModel.ThumbnailSize,
			newViewModel.FileModel.LargeThumbnailSize,
			(int?)newViewModel.FileModel.Resolution?.Width,
			(int?)newViewModel.FileModel.Resolution?.Height,
			startStage2Immediately: startStage2Immediately);
	}

	/// <summary>
	/// 表示中の動画のループ再生を、「再生が終わったとき」の設定に合わせます。表示している間に設定が変わったときも合わせます。
	/// ほかの選択肢どうしの変更では、利用者がメニューで切り替えたループを変えません。
	/// </summary>
	private void SubscribeLoopDefault() {
		this._loopDefaultSubscription.Disposable = this.IsSeekBarOnly
			? null
			: this._uiConfig?.VideoEndAction
				.Select(action => action == VideoEndAction.LoopFile)
				.DistinctUntilChanged()
				.Subscribe(isLoop => this.PlayerControl.LoopPlayback = isLoop);
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。再生を停止します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this.ClearRepeatRange();
		this._loopDefaultSubscription.Disposable = null;
		this.PlayerControl.Stop();
		this.PlayerControl.ClearThumbnail();
	}
}

/// <summary>
/// <see cref="VideoDetailViewerPreviewControlView"/> のジェネリック基底クラス。
/// </summary>
public class VideoDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel>;