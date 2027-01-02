using System.ComponentModel;
using System.Runtime.CompilerServices;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Video.Controls;
using MediaDeck.MediaItemTypes.Video.Utils;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// <see cref="WrapViewer"/> で、動画のサムネイルにマウスカーソルを載せたときに、音なしのプレビューを重ねて再生するコントローラー。
/// ツールチップを出す、サムネイルの下の項目に載せている間は再生しません。
/// 再生中にカーソルを左右に動かすと、その位置に合わせて再生位置を移します。
/// プレイヤーは最初のプレビューまで作らず、グリッドごとに 1 つだけを使い回します。
/// </summary>
internal sealed class VideoHoverPreviewController {
	private const double PositionTolerance = 0.5;

	private readonly ListViewBase _listControl;
	private readonly Grid _overlay;
	private readonly Grid _frame;
	private readonly FrameworkElement _positionBar;
	private readonly ScaleTransform _positionScale;
	private readonly string _thumbnailAreaName;
	private readonly Func<bool> _isEnabled;
	private readonly Func<ThumbnailFitMode> _getFitMode;
	private readonly Func<bool> _isEnlargementDisabled;
	private readonly PointerEventHandler _pointerMovedHandler;
	private readonly PointerEventHandler _pointerPressedHandler;
	private readonly KeyEventHandler _keyDownHandler;

	private DispatcherQueueTimer? _startTimer;
	private DispatcherQueueTimer? _scrubTimer;
	private VideoPlayerControl? _player;
	private SelectorItem? _container;
	private SelectorItem? _suppressedContainer;
	private IMediaItemViewModel? _item;
	private Rect _bounds;
	private Rect _videoBounds;
	private double _pointerX;
	private double _scrubOriginX;
	private TimeSpan? _pendingScrubPosition;
	private bool _isShown;
	private bool _isAttached;

	/// <summary>
	/// <see cref="VideoHoverPreviewController"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="listControl">対象のリスト。</param>
	/// <param name="overlay">リストに重ねて置く、プレビューの表示先。</param>
	/// <param name="frame"><paramref name="overlay"/> の中に置く、サムネイルの形に切り取るための枠。プレイヤーを入れる。</param>
	/// <param name="positionBar"><paramref name="frame"/> の中に置く、再生位置のバー。</param>
	/// <param name="positionScale">バーの塗りつぶしの長さを決める変形。</param>
	/// <param name="thumbnailAreaName">アイテムテンプレート内の、サムネイルを表示する要素の名前。</param>
	/// <param name="isEnabled">プレビューが有効かどうかを取得するデリゲート。</param>
	/// <param name="getFitMode">サムネイルの枠への合わせ方を取得するデリゲート。</param>
	/// <param name="isEnlargementDisabled">枠より小さい動画を拡大しないかどうかを取得するデリゲート。</param>
	public VideoHoverPreviewController(
		ListViewBase listControl,
		Grid overlay,
		Grid frame,
		FrameworkElement positionBar,
		ScaleTransform positionScale,
		string thumbnailAreaName,
		Func<bool> isEnabled,
		Func<ThumbnailFitMode> getFitMode,
		Func<bool> isEnlargementDisabled) {
		this._listControl = listControl;
		this._overlay = overlay;
		this._frame = frame;
		this._positionBar = positionBar;
		this._positionScale = positionScale;
		this._thumbnailAreaName = thumbnailAreaName;
		this._isEnabled = isEnabled;
		this._getFitMode = getFitMode;
		this._isEnlargementDisabled = isEnlargementDisabled;
		this._pointerMovedHandler = new PointerEventHandler(this.List_PointerMoved);
		this._pointerPressedHandler = new PointerEventHandler(this.List_PointerPressed);
		this._keyDownHandler = new KeyEventHandler(this.List_KeyDown);
	}

	/// <summary>
	/// マウスとキーボードの監視を始めます。カードが処理済みにした入力も受け取ります。
	/// </summary>
	public void Attach() {
		if (this._isAttached) {
			return;
		}
		this._isAttached = true;
		this._listControl.AddHandler(UIElement.PointerMovedEvent, this._pointerMovedHandler, true);
		this._listControl.AddHandler(UIElement.PointerPressedEvent, this._pointerPressedHandler, true);
		this._listControl.AddHandler(UIElement.KeyDownEvent, this._keyDownHandler, true);
		this._listControl.PointerExited += this.List_PointerExited;
	}

	/// <summary>
	/// 監視をやめ、プレイヤーを解放します。
	/// </summary>
	public void Detach() {
		if (!this._isAttached) {
			return;
		}
		this._isAttached = false;
		this._listControl.RemoveHandler(UIElement.PointerMovedEvent, this._pointerMovedHandler);
		this._listControl.RemoveHandler(UIElement.PointerPressedEvent, this._pointerPressedHandler);
		this._listControl.RemoveHandler(UIElement.KeyDownEvent, this._keyDownHandler);
		this._listControl.PointerExited -= this.List_PointerExited;
		this.Stop();
		this._suppressedContainer = null;
		this.ReleasePlayer();
	}

	/// <summary>
	/// 開始待ちのプレビューを取り消し、再生中のプレビューを止めて隠します。
	/// </summary>
	public void Stop() {
		this._startTimer?.Stop();
		this._scrubTimer?.Stop();
		this._pendingScrubPosition = null;
		this._isShown = false;
		if (this._container is null) {
			return;
		}
		this._container = null;
		this._item = null;
		this._listControl.LayoutUpdated -= this.List_LayoutUpdated;
		this._overlay.Opacity = 0;
		this._player?.Stop();
	}

	/// <summary>
	/// カーソルの下のサムネイルが変わったらプレビューの対象を切り替え、同じサムネイルの中で左右に動いたら再生位置を移します。
	/// </summary>
	private void List_PointerMoved(object sender, PointerRoutedEventArgs e) {
		if (!this._isEnabled()) {
			this.Stop();
			return;
		}
		// タッチにはカーソルを載せる操作がなく、ボタンを押したままの移動は範囲選択やドラッグのため対象にしない
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch || e.Pointer.IsInContact) {
			this.Stop();
			return;
		}

		var position = e.GetCurrentPoint(this._overlay).Position;
		var container = this.FindContainer(e.OriginalSource as DependencyObject, position);
		if (!ReferenceEquals(container, this._suppressedContainer)) {
			this._suppressedContainer = null;
		}
		if (container is null || ReferenceEquals(container, this._suppressedContainer)) {
			this.Stop();
			return;
		}
		this._pointerX = position.X;
		if (!ReferenceEquals(container, this._container)) {
			this.Stop();
			this.Schedule(container);
			return;
		}
		this.Scrub();
	}

	/// <summary>
	/// カーソルの左右の位置に合わせて再生位置を移します。続けて動かしている間は間隔をあけ、最後の位置には必ず合わせます。
	/// </summary>
	private void Scrub() {
		if (!this._isShown
			|| this._player is not { } player
			|| Math.Abs(this._pointerX - this._scrubOriginX) < VideoHoverPreviewPolicy.ScrubThreshold
			|| VideoHoverPreviewPolicy.GetScrubPosition(
				this._pointerX - this._videoBounds.X,
				this._videoBounds.Width,
				TimeSpan.FromTicks(player.DisplayDurationTicks)) is not { } position) {
			return;
		}
		this._scrubOriginX = this._pointerX;

		if (this._scrubTimer is null) {
			this._scrubTimer = this._listControl.DispatcherQueue.CreateTimer();
			this._scrubTimer.Interval = VideoHoverPreviewPolicy.ScrubInterval;
			this._scrubTimer.IsRepeating = false;
			this._scrubTimer.Tick += (_, _) => this.ApplyPendingScrub();
		}
		this._pendingScrubPosition = position;
		if (!this._scrubTimer.IsRunning) {
			this.ApplyPendingScrub();
		}
	}

	/// <summary>
	/// 待っている再生位置があれば移し、次に移せるようになるまでの待ち時間を始めます。
	/// </summary>
	private void ApplyPendingScrub() {
		if (!this._isShown || this._pendingScrubPosition is not { } position) {
			return;
		}
		this._pendingScrubPosition = null;
		this._player?.PlayFrom(position);
		this._scrubTimer?.Start();
	}

	/// <summary>
	/// カードを操作し始めたらプレビューを止めます。サムネイルを押した場合は、カーソルがそのサムネイルから出るまで再開しません。
	/// </summary>
	private void List_PointerPressed(object sender, PointerRoutedEventArgs e) {
		this._suppressedContainer = this.FindContainer(e.OriginalSource as DependencyObject, e.GetCurrentPoint(this._overlay).Position);
		this.Stop();
	}

	/// <summary>
	/// Enter キーでファイルを開くときにプレビューを止めます。
	/// </summary>
	private void List_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.IsPlainEnter(e)) {
			this._suppressedContainer = this._container;
			this.Stop();
		}
	}

	/// <summary>
	/// カーソルがリストの外へ出たらプレビューを止めます。
	/// </summary>
	private void List_PointerExited(object sender, PointerRoutedEventArgs e) {
		this._suppressedContainer = null;
		this.Stop();
	}

	/// <summary>
	/// 並べ替え・読み込み・表示サイズの変更などでカードの位置や中身が変わったら、別のカードに重ならないようプレビューを止めます。
	/// </summary>
	private void List_LayoutUpdated(object? sender, object e) {
		if (this._container is { } container
			&& (!ReferenceEquals(this._listControl.ItemFromContainer(container), this._item)
				|| !this.TryGetBounds(container, out var bounds)
				|| !IsSameBounds(bounds, this._bounds))) {
			this.Stop();
		}
	}

	/// <summary>
	/// カーソルがサムネイルの上にあるカードを探します。縦長・横長の画像の周りにできる余白も、サムネイルに含めます。
	/// </summary>
	/// <param name="element">カーソルの下の要素。</param>
	/// <param name="position">プレビューの表示先を基準にしたカーソルの位置。</param>
	/// <returns>カード。カードの上でない場合と、サムネイルの下の項目など、サムネイルの外の場合は null。</returns>
	private SelectorItem? FindContainer(DependencyObject? element, Point position) {
		while (element is not null && !ReferenceEquals(element, this._listControl)) {
			if (element is SelectorItem container) {
				return this.TryGetBounds(container, out var bounds) && bounds.Contains(position) ? container : null;
			}
			element = VisualTreeHelper.GetParent(element);
		}
		return null;
	}

	/// <summary>
	/// 少し待ってからプレビューを始めるよう予約します。動画以外のカードでは何もしません。
	/// </summary>
	/// <param name="container">カーソルの下のカード。</param>
	private void Schedule(SelectorItem container) {
		if (this._listControl.ItemFromContainer(container) is not IMediaItemViewModel item
			|| !VideoHoverPreviewPolicy.CanPreview(item.FileModel)
			|| !this.TryGetBounds(container, out var bounds)) {
			return;
		}
		this._container = container;
		this._item = item;
		this._bounds = bounds;
		this._listControl.LayoutUpdated += this.List_LayoutUpdated;

		if (this._startTimer is null) {
			this._startTimer = this._listControl.DispatcherQueue.CreateTimer();
			this._startTimer.Interval = VideoHoverPreviewPolicy.StartDelay;
			this._startTimer.IsRepeating = false;
			this._startTimer.Tick += (_, _) => this.Start();
		}
		this._startTimer.Start();
	}

	/// <summary>
	/// 予約したカードの動画を開き、プレビューの再生を始めます。
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private void Start() {
		if (!this._isAttached || this._container is not { } container || this._item is not { } item) {
			return;
		}
		if (!this._isEnabled() || !VideoHoverPreviewPolicy.CanPreview(item.FileModel)) {
			this.Stop();
			return;
		}

		var file = item.FileModel;
		var fitMode = this._getFitMode();
		var player = this.GetOrCreatePlayer(fitMode == ThumbnailFitMode.Fill);
		this.PlacePlayer(player, container, file.Resolution?.Width, file.Resolution?.Height, fitMode);

		var duration = file.Duration is { } seconds && double.IsFinite(seconds) && seconds > 0 && seconds < TimeSpan.MaxValue.TotalSeconds
			? TimeSpan.FromSeconds(seconds)
			: (TimeSpan?)null;
		player.PrepareDeferredOpen(file.FilePath, duration);
		player.LoopPlayback = true;
		player.PlayFrom(VideoHoverPreviewPolicy.GetStartPosition(file.ThumbnailTime, file.Duration));
	}

	/// <summary>
	/// プレイヤーを取得します。まだない場合と、映像を引き伸ばすかどうかが変わった場合は作ります。
	/// </summary>
	/// <param name="isStretched">映像を表示領域いっぱいに引き伸ばすかどうか。</param>
	/// <returns>プレビュー用のプレイヤー。</returns>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private VideoPlayerControl GetOrCreatePlayer(bool isStretched) {
		if (this._player is { } existing) {
			if (existing.IsVideoStretched == isStretched) {
				return existing;
			}
			this.ReleasePlayer();
		}
		var player = new VideoPlayerControl(isPreviewOnly: true, isVideoStretched: isStretched) {
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Top
		};
		player.PropertyChanged += this.Player_PropertyChanged;
		this._frame.Children.Add(player);
		this._player = player;
		return player;
	}

	/// <summary>
	/// プレイヤーを表示から外して破棄します。
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private void ReleasePlayer() {
		if (this._player is not { } player) {
			return;
		}
		this._player = null;
		player.PropertyChanged -= this.Player_PropertyChanged;
		this._frame.Children.Remove(player);
		player.Dispose();
	}

	/// <summary>
	/// 再生が始まったらプレビューを表示し、再生位置のバーを進めます。始まるまではサムネイルを見せたままにします。
	/// </summary>
	private void Player_PropertyChanged(object? sender, PropertyChangedEventArgs e) {
		if (this._container is null || this._player is not { } player) {
			return;
		}
		switch (e.PropertyName) {
			case nameof(VideoPlayerControl.IsPlaying) when !this._isShown && player.IsPlaying:
				this._isShown = true;
				// 表示した時点のカーソルの位置を基準にし、そこから左右に動かすまではサムネイルの位置からの再生を続ける
				this._scrubOriginX = this._pointerX;
				this._overlay.Opacity = 1;
				break;
			case nameof(VideoPlayerControl.DisplayCurTimeTicks) when this._isShown && player.DisplayDurationTicks > 0:
				this._positionScale.ScaleX = Math.Clamp((double)player.DisplayCurTimeTicks / player.DisplayDurationTicks, 0, 1);
				break;
		}
	}

	/// <summary>
	/// プレイヤーと再生位置のバーをカードのサムネイルに重ね、サムネイルの外・リストの外と、上端に固定されるグループ見出しの下にはみ出す部分を切り取ります。
	/// </summary>
	/// <param name="player">配置するプレイヤー。</param>
	/// <param name="container">対象のカード。</param>
	/// <param name="videoWidth">動画の幅。</param>
	/// <param name="videoHeight">動画の高さ。</param>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	private void PlacePlayer(VideoPlayerControl player, SelectorItem container, double? videoWidth, double? videoHeight, ThumbnailFitMode fitMode) {
		var maxScale = this._isEnlargementDisabled()
			? ThumbnailDisplaySelector.GetOriginalScale(this._listControl.XamlRoot?.RasterizationScale ?? 1.0)
			: double.PositiveInfinity;
		var (x, y, width, height) = VideoHoverPreviewPolicy.GetDisplayBounds(this._bounds.Width, this._bounds.Height, videoWidth, videoHeight, fitMode, maxScale);
		this._frame.Margin = new Thickness(this._bounds.X, this._bounds.Y, 0, 0);
		this._frame.Width = this._bounds.Width;
		this._frame.Height = this._bounds.Height;
		player.Margin = new Thickness(x, y, 0, 0);
		player.Width = width;
		player.Height = height;

		// 枠いっぱいに表示するときは動画が枠からはみ出すため、見えている範囲をバーとカーソルの位置の基準にする
		this._videoBounds = new Rect(
			this._bounds.X + Math.Max(x, 0),
			this._bounds.Y + Math.Max(y, 0),
			Math.Min(width, this._bounds.Width),
			Math.Min(height, this._bounds.Height));
		this._positionBar.Margin = new Thickness(Math.Max(x, 0), this._videoBounds.Bottom - this._bounds.Y - this._positionBar.Height, 0, 0);
		this._positionBar.Width = this._videoBounds.Width;
		this._positionScale.ScaleX = 0;

		var top = 0.0;
		if (this._listControl.GroupHeaderContainerFromItemContainer(container) is FrameworkElement header) {
			var headerTop = header.TransformToVisual(this._overlay).TransformPoint(default).Y;
			top = Math.Clamp(headerTop + header.ActualHeight, 0, this._overlay.ActualHeight);
		}
		var clipLeft = Math.Max(this._bounds.Left, 0);
		var clipTop = Math.Max(this._bounds.Top, top);
		var clipRight = Math.Min(this._bounds.Right, this._overlay.ActualWidth);
		var clipBottom = Math.Min(this._bounds.Bottom, this._overlay.ActualHeight);
		this._overlay.Clip = new RectangleGeometry {
			Rect = new Rect(clipLeft, clipTop, Math.Max(clipRight - clipLeft, 0), Math.Max(clipBottom - clipTop, 0))
		};
	}

	/// <summary>
	/// カードのサムネイルの範囲を、プレビューの表示先を基準に取得します。
	/// </summary>
	/// <param name="container">対象のカード。</param>
	/// <param name="bounds">サムネイルの範囲。</param>
	/// <returns>表示されていて範囲を取得できた場合は <c>true</c>。</returns>
	private bool TryGetBounds(SelectorItem container, out Rect bounds) {
		bounds = default;
		if (!container.IsLoaded
			|| container.ContentTemplateRoot is not FrameworkElement root
			|| root.FindName(this._thumbnailAreaName) is not FrameworkElement area
			|| area.ActualWidth <= 0
			|| area.ActualHeight <= 0) {
			return false;
		}
		bounds = area.TransformToVisual(this._overlay).TransformBounds(new Rect(0, 0, area.ActualWidth, area.ActualHeight));
		return true;
	}

	/// <summary>
	/// 2 つの範囲が、丸め誤差を除いて同じかどうかを判定します。
	/// </summary>
	/// <param name="a">比べる範囲。</param>
	/// <param name="b">比べる範囲。</param>
	/// <returns>同じ範囲の場合は <c>true</c>。</returns>
	private static bool IsSameBounds(Rect a, Rect b) {
		return Math.Abs(a.X - b.X) < PositionTolerance
			&& Math.Abs(a.Y - b.Y) < PositionTolerance
			&& Math.Abs(a.Width - b.Width) < PositionTolerance
			&& Math.Abs(a.Height - b.Height) < PositionTolerance;
	}
}