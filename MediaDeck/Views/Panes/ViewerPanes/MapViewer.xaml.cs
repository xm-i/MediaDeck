using System.Collections.Generic;
using System.Collections.Specialized;
using MapControl;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Objects.Maps;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをマップ上に表示するビュー。
/// </summary>
public sealed partial class MapViewer {
	/// <summary>
	/// クラスタリングおよび画面端マージン計算に使うピンの幅（DIP）。
	/// </summary>
	private const int PinWidth = 64;

	/// <summary>
	/// クラスタリングおよび画面端マージン計算に使うピンの高さ（DIP）。
	/// </summary>
	private const int PinHeight = 72;

	/// <summary>
	/// クラスター内ファイル一覧フライアウトに一度に表示する最大件数。
	/// </summary>
	private const int MaxClusterFlyoutItems = 200;

	/// <summary>
	/// ピンのホバー時に適用する拡大率。
	/// </summary>
	private const double PinHoverScale = 1.06;

	/// <summary>
	/// 実効スタイルごとのタイルソース（非 DependencyObject のためタブ間で共有可能）。
	/// OpenStreetMap の 3 種は同じ SourceName を使いディスクキャッシュを共有する。
	/// </summary>
	private static readonly Dictionary<MapStyle, TileSource> TileSources = new() {
		[MapStyle.OsmStandard] = new ThemedOsmTileSource(MapTileColorTransformMode.None),
		[MapStyle.OsmDark] = new ThemedOsmTileSource(MapTileColorTransformMode.Dark),
		[MapStyle.OsmMuted] = new ThemedOsmTileSource(MapTileColorTransformMode.Muted),
		[MapStyle.OpenTopoMap] = new UriTileSource { UriTemplate = MapTileStyleCatalog.OpenTopoMapUriTemplate },
		[MapStyle.GsiStandard] = new UriTileSource { UriTemplate = MapTileStyleCatalog.GsiStandardUriTemplate },
		[MapStyle.GsiPale] = new UriTileSource { UriTemplate = MapTileStyleCatalog.GsiPaleUriTemplate },
		[MapStyle.GsiPhoto] = new UriTileSource { UriTemplate = MapTileStyleCatalog.GsiPhotoUriTemplate },
	};

	private readonly SolidColorBrush _lightCanvasBrush;
	private readonly SolidColorBrush _darkCanvasBrush;
	private readonly SolidColorBrush _mutedCanvasBrush;
	private readonly Subject<Unit> _pinUpdateRequest = new();
	private readonly Subject<Unit> _immediatePinUpdateRequest = new();
	private readonly CompositeDisposable _disposables = new();
	private readonly SerialDisposable _filesSubscription = new();
	private readonly SerialDisposable _viewModelSubscriptions = new();
	private readonly AccessibilitySettings _accessibilitySettings = new();

	private DispatcherQueueTimer? _loadingProgressTimer;
	private long? _loadingProgressCallbackToken;
	private bool _isSyncingFromMap;
	private bool _isUpdatingMapFromViewModel;
	private MapPinViewModel? _hoveredPin;
	private MapStyle? _appliedEffectiveStyle;
	private int _appliedAttributionZoomTier = -1;

	/// <summary>
	/// <see cref="MapViewer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MapViewer() {
		this.InitializeComponent();
		// WinUI のブラシは UI スレッド上で生成する（static 初期化で生成すると別スレッドアクセス例外になるため）
		this._lightCanvasBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0xDC, 0xEB, 0xF0));
		this._darkCanvasBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0x1B, 0x1E, 0x23));
		this._mutedCanvasBrush = new SolidColorBrush(Color.FromArgb(0xFF, 0xE6, 0xE8, 0xEA));
		this.BaseTileLayer.TileImageLoader = new TileImageLoader {
			MaxLoadTasks = 6,
		};

		this._pinUpdateRequest
			.Debounce(TimeSpan.FromMilliseconds(100))
			.Merge(this._immediatePinUpdateRequest)
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.RefreshPins())
			.AddTo(this._disposables);
	}

	/// <summary>
	/// 1 件だけのピンの、そのファイルを返します。複数のファイルをまとめたピンは 1 つのファイルに決まらないため、ツールチップを出しません。
	/// </summary>
	/// <param name="core">ピンの代表のファイル。</param>
	/// <param name="count">ピンにまとめた件数。</param>
	/// <returns>1 件だけのピンのファイル。複数の場合は <c>null</c>。</returns>
	public static IMediaItemViewModel? ToSingleItem(IMediaItemViewModel core, int count) {
		return count == 1 ? core : null;
	}

	/// <summary>
	/// マップコントロールがロードされた際の処理。イベントを接続し、テーマ・表示位置・ピンを同期します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_Loaded(object sender, RoutedEventArgs e) {
		this.Map.ViewportChanged -= this.Map_ViewportChanged;
		this.Map.ViewportChanged += this.Map_ViewportChanged;
		this.ActualThemeChanged -= this.MapViewer_ActualThemeChanged;
		this.ActualThemeChanged += this.MapViewer_ActualThemeChanged;

		if (this._loadingProgressCallbackToken is null) {
			this._loadingProgressCallbackToken = this.BaseTileLayer.RegisterPropertyChangedCallback(
				TilePyramidLayer.LoadingProgressProperty,
				this.OnTileLoadingProgressChanged);
		}

		// ViewModel がまだない場合は、設定されたときに OnViewModelChanged が同じ処理を行う
		if (this.ViewModel is not { } vm) {
			return;
		}

		this.SubscribeViewModel(vm);
		this.ApplyViewportAndTileStyle(vm);
		this.SubscribeFiles(vm);
		// 表示していない間にファイルが変わっていても、地図の位置が同じだと ViewportChanged は届かない
		this._immediatePinUpdateRequest.OnNext(Unit.Default);
	}

	/// <summary>
	/// マップコントロールがアンロードされた際の処理。現在の位置を退避し、イベント購読を解除します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_Unloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.Map.IsLoaded) {
			return;
		}
		if (this.ViewModel is { } vm) {
			this.SyncViewportToViewModel(vm);
		}
		this.Map.ViewportChanged -= this.Map_ViewportChanged;
		this.ActualThemeChanged -= this.MapViewer_ActualThemeChanged;
		if (this._loadingProgressCallbackToken is { } token) {
			this.BaseTileLayer.UnregisterPropertyChangedCallback(TilePyramidLayer.LoadingProgressProperty, token);
			this._loadingProgressCallbackToken = null;
		}
		this.StopLoadingProgressTimer();
		this.TileLoadingProgressBar.Visibility = Visibility.Collapsed;
		this._hoveredPin = null;
		this._filesSubscription.Disposable = null;
		this._viewModelSubscriptions.Disposable = null;
	}

	/// <summary>
	/// ViewModelが変更された際の処理。新しいViewModelのファイルコレクションおよびプロパティを購読します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(MapViewerViewModel? oldViewModel, MapViewerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.Map.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
			this.SubscribeFiles(newViewModel);
			if (newViewModel is not null) {
				this.ApplyViewportAndTileStyle(newViewModel);
			}
			this._immediatePinUpdateRequest.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// ViewModel の表示位置とズームレベルを地図へ反映してから、タイルのスタイルを設定します。
	/// </summary>
	/// <remarks>
	/// タイルの読み込みは、タイルソースを設定した時点の表示範囲で始まります。
	/// 先に設定すると、初期のズームレベルで世界全体のタイルを読み込んでしまうため、この順番を変えないでください。
	/// </remarks>
	/// <param name="vm">ViewModel。</param>
	private void ApplyViewportAndTileStyle(MapViewerViewModel vm) {
		vm.FitToItemsIfPending(this.Map.ActualWidth, this.Map.ActualHeight);
		this.ApplyCenterFromViewModel(vm);
		this.ApplyZoomFromViewModel(vm);
		this.UpdateMapTileStyle();
	}

	/// <summary>
	/// テーマ変更時に地図タイルのスタイルと背景色を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void MapViewer_ActualThemeChanged(FrameworkElement sender, object args) {
		this.UpdateMapTileStyle();
	}

	/// <summary>
	/// 現在の地図設定・アプリテーマ・ハイコントラスト設定に応じて、タイルソース・キャッシュ区分・背景色・出典を更新します。
	/// </summary>
	private void UpdateMapTileStyle() {
		var configuredStyle = this.ViewModel?.MapStyle.CurrentValue ?? MapStyle.OsmStandard;
		var isDarkTheme = this.ActualTheme == ElementTheme.Dark && !this._accessibilitySettings.HighContrast;
		var spec = MapTileStyleCatalog.GetTileSpec(configuredStyle, isDarkTheme);

		if (this._appliedEffectiveStyle != spec.EffectiveStyle) {
			this._appliedEffectiveStyle = spec.EffectiveStyle;
			var targetSource = TileSources.TryGetValue(spec.EffectiveStyle, out var source)
				? source
				: TileSources[MapStyle.OsmStandard];

			if (!string.Equals(this.BaseTileLayer.SourceName, spec.SourceName, StringComparison.Ordinal)) {
				// SourceName を変える前に TileSource を外し、古いタイルが別のキャッシュ区分へ書き込まれるのを防ぐ
				this.BaseTileLayer.TileSource = null;
				this.BaseTileLayer.MaxZoomLevel = spec.MaxZoomLevel;
				this.BaseTileLayer.SourceName = spec.SourceName;
				this.BaseTileLayer.TileSource = targetSource;
			} else {
				this.BaseTileLayer.MaxZoomLevel = spec.MaxZoomLevel;
				if (!ReferenceEquals(this.BaseTileLayer.TileSource, targetSource)) {
					this.BaseTileLayer.TileSource = targetSource;
				}
			}

			if (this._accessibilitySettings.HighContrast) {
				this.Map.ClearValue(Control.BackgroundProperty);
			} else {
				this.Map.Background = spec.CanvasTone switch {
					MapCanvasTone.Dark => this._darkCanvasBrush,
					MapCanvasTone.Muted => this._mutedCanvasBrush,
					_ => this._lightCanvasBrush,
				};
			}

			this._appliedAttributionZoomTier = -1;
		}

		this.UpdateAttribution(spec.EffectiveStyle, this.Map.ZoomLevel);
	}

	/// <summary>
	/// 実効スタイルと現在のズームレベルに応じて、左下の出典・著作権表記リンクを更新します。
	/// </summary>
	/// <param name="effectiveStyle">実効地図スタイル。</param>
	/// <param name="zoomLevel">現在のズームレベル。</param>
	private void UpdateAttribution(MapStyle effectiveStyle, double zoomLevel) {
		var tier = MapTileStyleCatalog.GetZoomAttributionTier(zoomLevel);
		if (tier == this._appliedAttributionZoomTier) {
			return;
		}
		this._appliedAttributionZoomTier = tier;

		var (primary, secondary) = MapTileStyleCatalog.GetAttributionLinks(effectiveStyle, zoomLevel, this._stringProvider);
		this.PrimaryAttributionLink.Content = primary.Text;
		this.PrimaryAttributionLink.NavigateUri = new Uri(primary.NavigateUri);

		if (secondary is { } sec) {
			this.SecondaryAttributionLink.Content = sec.Text;
			this.SecondaryAttributionLink.NavigateUri = new Uri(sec.NavigateUri);
			this.AttributionSeparator.Visibility = Visibility.Visible;
			this.SecondaryAttributionLink.Visibility = Visibility.Visible;
		} else {
			this.AttributionSeparator.Visibility = Visibility.Collapsed;
			this.SecondaryAttributionLink.Visibility = Visibility.Collapsed;
		}
	}

	/// <summary>
	/// タイル読み込み進捗に応じて上端のプログレスバーを遅延表示します（瞬時完了でのちらつき防止）。
	/// </summary>
	/// <param name="sender">依存関係オブジェクト。</param>
	/// <param name="dp">変更されたプロパティ。</param>
	private void OnTileLoadingProgressChanged(DependencyObject sender, DependencyProperty dp) {
		var progress = this.BaseTileLayer.LoadingProgress;
		if (progress >= 1.0) {
			this.StopLoadingProgressTimer();
			this.TileLoadingProgressBar.Visibility = Visibility.Collapsed;
			this.TileLoadingProgressBar.Value = 1.0;
			return;
		}

		this.TileLoadingProgressBar.Value = progress;
		if (this.TileLoadingProgressBar.Visibility == Visibility.Visible) {
			return;
		}

		if (this._loadingProgressTimer is null) {
			this._loadingProgressTimer = this.DispatcherQueue.CreateTimer();
			this._loadingProgressTimer.Interval = TimeSpan.FromMilliseconds(250);
			this._loadingProgressTimer.IsRepeating = false;
			this._loadingProgressTimer.Tick += (_, _) => {
				if (this.Map.IsLoaded && this.BaseTileLayer.LoadingProgress < 1.0) {
					this.TileLoadingProgressBar.Value = this.BaseTileLayer.LoadingProgress;
					this.TileLoadingProgressBar.Visibility = Visibility.Visible;
				}
			};
		}

		if (!this._loadingProgressTimer.IsRunning) {
			this._loadingProgressTimer.Start();
		}
	}

	/// <summary>
	/// タイル読み込みプログレスバーの遅延タイマーを停止します。
	/// </summary>
	private void StopLoadingProgressTimer() {
		this._loadingProgressTimer?.Stop();
	}

	/// <summary>
	/// ViewModel の中心座標・ズームレベル・選択ファイル変更を購読して UI へ同期します。
	/// </summary>
	/// <param name="vm">対象の ViewModel。</param>
	private void SubscribeViewModel(MapViewerViewModel? vm) {
		if (vm is null) {
			this._viewModelSubscriptions.Disposable = null;
			return;
		}

		var cd = new CompositeDisposable();
		vm.Center
			.Skip(1)
			.Subscribe(_ => this.ApplyCenterFromViewModel(vm))
			.AddTo(cd);
		vm.ZoomLevel
			.Skip(1)
			.Subscribe(_ => this.ApplyZoomFromViewModel(vm))
			.AddTo(cd);
		vm.MapStyle
			.Skip(1)
			.Subscribe(_ => this.DispatcherQueue.TryEnqueue(this.UpdateMapTileStyle))
			.AddTo(cd);
		vm.MediaContentLibraryViewModel.SelectedFiles
			.Skip(1)
			.Subscribe(_ => this.DispatcherQueue.TryEnqueue(this.UpdatePinContainerZIndices))
			.AddTo(cd);
		this._viewModelSubscriptions.Disposable = cd;
	}

	/// <summary>
	/// ViewModel の中心座標を地図コントロールへ反映します。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void ApplyCenterFromViewModel(MapViewerViewModel vm) {
		if (this._isSyncingFromMap) {
			return;
		}
		this._isUpdatingMapFromViewModel = true;
		try {
			var center = vm.Center.Value;
			this.Map.Center = new Location(center.Latitude, center.Longitude);
		} finally {
			this._isUpdatingMapFromViewModel = false;
		}
	}

	/// <summary>
	/// ViewModel のズームレベルを地図コントロールへ反映します。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void ApplyZoomFromViewModel(MapViewerViewModel vm) {
		if (this._isSyncingFromMap) {
			return;
		}
		this._isUpdatingMapFromViewModel = true;
		try {
			this.Map.ZoomLevel = vm.ZoomLevel.Value;
		} finally {
			this._isUpdatingMapFromViewModel = false;
		}
	}

	/// <summary>
	/// 地図コントロールの現在の中心座標・ズームレベルを ViewModel へ同期します。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void SyncViewportToViewModel(MapViewerViewModel vm) {
		if (this._isUpdatingMapFromViewModel) {
			return;
		}
		this._isSyncingFromMap = true;
		try {
			if (this.Map.Center is { } center) {
				vm.Center.Value = new MediaDeckLocation(center.Latitude, center.Longitude);
			}
			vm.ZoomLevel.Value = this.Map.ZoomLevel;
		} finally {
			this._isSyncingFromMap = false;
		}
	}

	/// <summary>
	/// ファイルの増減・検索完了・位置情報更新・サムネイル再生成を購読します。古い購読は自動的に破棄されます。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void SubscribeFiles(MapViewerViewModel? vm) {
		if (vm?.MediaContentLibraryViewModel is { Files: { } files } library) {
			var cd = new CompositeDisposable();
			Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (s, e) => h(e),
				h => files.CollectionChanged += h,
				h => files.CollectionChanged -= h
			)
			.Select(_ => Unit.Default)
			.Merge(library.IsSearching.Where(isSearching => !isSearching).Select(_ => Unit.Default))
			.Subscribe(_ => {
				this.DispatcherQueue.TryEnqueue(() => {
					this._pinUpdateRequest.OnNext(Unit.Default);
				});
			})
			.AddTo(cd);

			FileNotifications.PositionsUpdated
				.ObserveOnCurrentSynchronizationContext()
				.Subscribe(_ => this._immediatePinUpdateRequest.OnNext(Unit.Default))
				.AddTo(cd);

			FileNotifications.ThumbnailRegenerated
				.ObserveOnCurrentSynchronizationContext()
				.Subscribe(_ => MapPinThumbnail.ClearCache())
				.AddTo(cd);

			this._filesSubscription.Disposable = cd;
		} else {
			this._filesSubscription.Disposable = null;
		}
	}

	/// <summary>
	/// 現在の表示範囲と拡張マージンを計算し、ViewModel 上のピンを差分更新します。
	/// </summary>
	private void RefreshPins() {
		if (this.Map is not { } map || this.ViewModel is not { } mapVm) {
			return;
		}

		mapVm.FitToItemsIfPending(map.ActualWidth, map.ActualHeight);
		this.UpdateBounds(mapVm);
		this.SyncViewportToViewModel(mapVm);

		var extNw = map.ViewToLocation(new(-PinWidth, -PinHeight)) is { } rawNw
			? new MediaDeckLocation(rawNw.Latitude, rawNw.Longitude)
			: null;
		var extSe = map.ViewToLocation(new(map.ActualWidth + PinWidth, map.ActualHeight + (PinHeight * 2))) is { } rawSe
			? new MediaDeckLocation(rawSe.Latitude, rawSe.Longitude)
			: null;

		mapVm.UpdateItemsForMapView(loc => {
			var viewPoint = map.LocationToView(new Location(loc.Latitude, loc.Longitude));
			return new System.Drawing.Point((int)viewPoint.X, (int)viewPoint.Y);
		}, PinWidth, PinHeight, extNw, extSe);

		// 再構築で破棄されたホバー対象を参照し続けないよう確認する
		if (this._hoveredPin is not null && !mapVm.MapPins.Contains(this._hoveredPin)) {
			this._hoveredPin = null;
		}

		this.DispatcherQueue.TryEnqueue(this.UpdatePinContainerZIndices);
	}

	/// <summary>
	/// 各ピンのコンテナーに選択状態・ホバー状態に応じた ZIndex を適用します。
	/// </summary>
	private void UpdatePinContainerZIndices() {
		if (this.ViewModel is not { } vm) {
			return;
		}
		foreach (var pin in vm.MapPins) {
			if (this.PinItemsControl.ContainerFromItem(pin) is UIElement container) {
				var zIndex = ReferenceEquals(this._hoveredPin, pin) ? 20 : pin.GetZIndex();
				Canvas.SetZIndex(container, zIndex);
			}
		}
	}

	/// <summary>
	/// ピンがタップされた際の処理。タップされたピンを選択状態にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Pin_Tapped(object sender, TappedRoutedEventArgs e) {
		if (this.ViewModel is not { } vm || ((FrameworkElement)sender).DataContext is not MapPinViewModel pinVm) {
			return;
		}
		e.Handled = true;
		vm.SelectPin(pinVm);
		this.UpdatePinContainerZIndices();
	}

	/// <summary>
	/// ピンがダブルタップされた際の処理。単一アイテムなら開き、クラスターなら拡大または一覧表示します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void Pin_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not FrameworkElement element || element.DataContext is not MapPinViewModel pinVm) {
			return;
		}
		e.Handled = true;

		if (pinVm.Count.Value <= 1) {
			await FileExecutionHelper.ExecuteSafelyAsync(pinVm.Core.ExecuteFileAsync);
			return;
		}

		this.ExpandOrShowCluster(pinVm, element);
	}

	/// <summary>
	/// ピンを右クリックしたときに、ピン操作と地図操作のコンテキストメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Pin_RightTapped(object sender, RightTappedRoutedEventArgs e) {
		if (this.ViewModel is not { } vm || sender is not FrameworkElement element || element.DataContext is not MapPinViewModel pinVm) {
			return;
		}
		e.Handled = true;

		if (pinVm.PinState.Value == MediaDeck.Core.Models.Maps.PinState.Unselected) {
			vm.SelectPin(pinVm);
			this.UpdatePinContainerZIndices();
		}

		var flyout = new MenuFlyout();
		if (pinVm.Count.Value <= 1) {
			var openItem = new MenuFlyoutItem {
				Text = this._stringProvider.GetString("MapViewer_PinMenuOpen"),
				Icon = new FontIcon { Glyph = "\uE8A7" },
			};
			openItem.Click += async (_, _) => {
				await FileExecutionHelper.ExecuteSafelyAsync(pinVm.Core.ExecuteFileAsync);
			};
			flyout.Items.Add(openItem);
		} else {
			var bounds = pinVm.GetLocationBounds();
			var canZoomIn = bounds.HasSpread && this.Map.ZoomLevel < (this.Map.MaxZoomLevel - 0.1);
			var zoomInItem = new MenuFlyoutItem {
				Text = this._stringProvider.GetString("MapViewer_PinMenuZoomIn"),
				Icon = new FontIcon { Glyph = "\uE8A3" },
				IsEnabled = canZoomIn,
			};
			zoomInItem.Click += (_, _) => this.ZoomToBoundsWithPadding(bounds.MinLat, bounds.MaxLat, bounds.MinLon, bounds.MaxLon);
			flyout.Items.Add(zoomInItem);

			var showItemsItem = new MenuFlyoutItem {
				Text = this._stringProvider.GetString("MapViewer_PinMenuShowItems"),
				Icon = new FontIcon { Glyph = "\uE8FD" },
			};
			showItemsItem.Click += (_, _) => this.ShowClusterFlyout(pinVm, element);
			flyout.Items.Add(showItemsItem);
		}

		if (this.Map.ViewToLocation(e.GetPosition(this.Map)) is { } location) {
			flyout.Items.Add(new MenuFlyoutSeparator());
			this.AppendMapMenuItems(flyout, vm, location.Latitude, location.Longitude);
		}

		flyout.ShowAt(element, e.GetPosition(element));
	}

	/// <summary>
	/// ピンにポインターが乗ったときに少し拡大し、最前面へ持ち上げます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Pin_PointerEntered(object sender, PointerRoutedEventArgs e) {
		if (sender is not FrameworkElement element || element.DataContext is not MapPinViewModel pinVm) {
			return;
		}
		this._hoveredPin = pinVm;
		if (element.RenderTransform is CompositeTransform transform) {
			transform.ScaleX = PinHoverScale;
			transform.ScaleY = PinHoverScale;
		}
		this.UpdatePinContainerZIndices();
	}

	/// <summary>
	/// ピンからポインターが離れたときに元の大きさと重なり順に戻します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Pin_PointerExited(object sender, PointerRoutedEventArgs e) {
		if (sender is FrameworkElement element && element.RenderTransform is CompositeTransform transform) {
			transform.ScaleX = 1.0;
			transform.ScaleY = 1.0;
		}
		if (sender is FrameworkElement fe && ReferenceEquals(this._hoveredPin, fe.DataContext)) {
			this._hoveredPin = null;
			this.UpdatePinContainerZIndices();
		}
	}

	/// <summary>
	/// クラスターに広がりがあり拡大可能ならその範囲へズームし、そうでなければ含まれるファイル一覧を表示します。
	/// </summary>
	/// <param name="pinVm">対象のクラスターピン。</param>
	/// <param name="anchor">フライアウトの表示基準要素。</param>
	private void ExpandOrShowCluster(MapPinViewModel pinVm, FrameworkElement anchor) {
		var bounds = pinVm.GetLocationBounds();
		if (bounds.HasSpread && this.Map.ZoomLevel < (this.Map.MaxZoomLevel - 0.1)) {
			this.ZoomToBoundsWithPadding(bounds.MinLat, bounds.MaxLat, bounds.MinLon, bounds.MaxLon);
			return;
		}
		this.ShowClusterFlyout(pinVm, anchor);
	}

	/// <summary>
	/// 指定された緯度・経度の範囲に余白を持たせてスムーズにズームします。
	/// </summary>
	/// <param name="minLat">最小緯度。</param>
	/// <param name="maxLat">最大緯度。</param>
	/// <param name="minLon">最小経度。</param>
	/// <param name="maxLon">最大経度。</param>
	private void ZoomToBoundsWithPadding(double minLat, double maxLat, double minLon, double maxLon) {
		var latPad = Math.Max((maxLat - minLat) * 0.15, 0.0002);
		var lonPad = Math.Max((maxLon - minLon) * 0.15, 0.0002);
		var south = Math.Clamp(minLat - latPad, -85.0, 85.0);
		var north = Math.Clamp(maxLat + latPad, -85.0, 85.0);
		var west = minLon - lonPad;
		var east = maxLon + lonPad;
		this.Map.ZoomToBounds(new BoundingBox(south, west, north, east));
	}

	/// <summary>
	/// クラスターに含まれるファイルをサムネイル一覧フライアウトで表示します。
	/// </summary>
	/// <param name="pinVm">対象のクラスターピン。</param>
	/// <param name="anchor">フライアウトの表示基準要素。</param>
	private void ShowClusterFlyout(MapPinViewModel pinVm, FrameworkElement anchor) {
		if (this.ViewModel is not { } vm) {
			return;
		}

		var flyout = new Flyout();
		var allItems = pinVm.Items;
		var totalCount = allItems.Count;
		var displayCount = Math.Min(totalCount, MaxClusterFlyoutItems);

		var root = new StackPanel {
			Spacing = 8,
			MaxWidth = 320,
		};
		root.Children.Add(new TextBlock {
			Text = this._stringProvider.GetPluralString("MapViewer_ClusterFlyoutHeaderFormat", totalCount, $"{totalCount:#,0}"),
			FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
		});

		var gridView = new GridView {
			SelectionMode = ListViewSelectionMode.None,
			IsItemClickEnabled = true,
			MaxHeight = 320,
			ItemsPanel = this.Resources["ClusterFlyoutItemsPanelTemplate"] as ItemsPanelTemplate,
		};

		for (var i = 0; i < displayCount; i++) {
			var item = allItems[i];
			var tile = new Grid {
				Width = 64,
				Height = 64,
				Margin = new Thickness(2),
				CornerRadius = new CornerRadius(4),
				Tag = item,
			};
			var image = new Image {
				Stretch = Stretch.UniformToFill,
			};
			MapPinThumbnail.SetUri(image, item.ThumbnailFilePath.Value);
			tile.Children.Add(image);
			MediaItemToolTip.SetMediaItem(tile, item);
			tile.DoubleTapped += async (_, args) => {
				args.Handled = true;
				flyout.Hide();
				await FileExecutionHelper.ExecuteSafelyAsync(item.ExecuteFileAsync);
			};
			gridView.Items.Add(tile);
		}

		gridView.ItemClick += (_, args) => {
			if (args.ClickedItem is FrameworkElement { Tag: IMediaItemViewModel clickedItem }) {
				vm.MediaContentLibraryViewModel.SelectSingleFile(clickedItem);
			}
		};

		root.Children.Add(gridView);
		flyout.Content = root;
		flyout.ShowAt(anchor);
	}

	/// <summary>
	/// マップのビューポート変更時のイベントハンドラ。ピン更新リクエストを発行します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_ViewportChanged(object? sender, EventArgs e) {
		if (this._appliedEffectiveStyle is { } style) {
			this.UpdateAttribution(style, this.Map.ZoomLevel);
		}
		this._pinUpdateRequest.OnNext(Unit.Default);
	}

	/// <summary>
	/// 「この範囲を一覧で見る」ボタンの処理。今の表示範囲を検索条件に加えてグリッド表示に切り替えます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ShowItemsInViewButton_Click(object sender, RoutedEventArgs e) {
		this.ShowItemsInView();
	}

	/// <summary>
	/// 地図を 1 段階拡大します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ZoomInButton_Click(object sender, RoutedEventArgs e) {
		this.Map.TargetZoomLevel = Math.Min(this.Map.MaxZoomLevel, Math.Floor(this.Map.TargetZoomLevel) + 1);
	}

	/// <summary>
	/// 地図を 1 段階縮小します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ZoomOutButton_Click(object sender, RoutedEventArgs e) {
		this.Map.TargetZoomLevel = Math.Max(this.Map.MinZoomLevel, Math.Ceiling(this.Map.TargetZoomLevel) - 1);
	}

	/// <summary>
	/// 位置情報のあるすべてのファイルが入るように地図を合わせます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void FitToItemsButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		if (vm.FitToItems(this.Map.ActualWidth, this.Map.ActualHeight)) {
			this.ApplyCenterFromViewModel(vm);
			this.ApplyZoomFromViewModel(vm);
			this._immediatePinUpdateRequest.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// 今の表示範囲を検索条件に加えてグリッド表示に切り替えます。
	/// </summary>
	private void ShowItemsInView() {
		if (this.ViewModel is not { } vm) {
			return;
		}
		// 表示範囲はスクロール後に少し遅れて反映されるため、ボタンを押した時点の範囲を取り直す
		this.UpdateBounds(vm);
		vm.ShowItemsInView();
	}

	/// <summary>
	/// 地図の表示範囲を ViewModel に反映します。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void UpdateBounds(MapViewerViewModel vm) {
		if (this.Map.ActualWidth <= 0 || this.Map.ActualHeight <= 0) {
			return;
		}
		if (this.Map.ViewToLocation(new(0, 0)) is not { } leftTop
			|| this.Map.ViewToLocation(new(this.Map.ActualWidth, this.Map.ActualHeight)) is not { } rightBottom) {
			return;
		}
		vm.BoundsNorthWest.Value = new MediaDeckLocation(leftTop.Latitude, leftTop.Longitude);
		vm.BoundsSouthEast.Value = new MediaDeckLocation(rightBottom.Latitude, rightBottom.Longitude);
	}

	/// <summary>
	/// 地図を右クリックしたときに、その地点に位置情報を設定するメニューを出します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_RightTapped(object sender, RightTappedRoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		var point = e.GetPosition(this.Map);
		if (this.Map.ViewToLocation(point) is not { } location) {
			return;
		}

		var flyout = new MenuFlyout();
		this.AppendMapMenuItems(flyout, vm, location.Latitude, location.Longitude);
		flyout.ShowAt(this.Map, point);
		e.Handled = true;
	}

	/// <summary>
	/// 地図の共通コンテキストメニュー項目を追加します。
	/// </summary>
	/// <param name="flyout">追加先のフライアウト。</param>
	/// <param name="vm">ViewModel。</param>
	/// <param name="latitude">対象地点の緯度。</param>
	/// <param name="longitude">対象地点の経度。</param>
	private void AppendMapMenuItems(MenuFlyout flyout, MapViewerViewModel vm, double latitude, double longitude) {
		var selectedCount = vm.SelectedCount;
		var setLocationItem = new MenuFlyoutItem {
			Text = this._stringProvider.GetPluralString("MapViewer_SetLocationHereFormat", selectedCount),
			Icon = new FontIcon { Glyph = "\uE707" },
			IsEnabled = selectedCount > 0,
		};
		setLocationItem.Click += async (_, _) => {
			await UiActionHelper.RunSafelyAsync(async () => {
				await vm.SetLocationOfSelectedAsync(latitude, longitude);
				this._immediatePinUpdateRequest.OnNext(Unit.Default);
			}, "位置情報の設定");
		};
		var showItemsItem = new MenuFlyoutItem {
			Text = this._stringProvider.GetString("MapViewer_ShowItemsInViewMenu"),
			Icon = new FontIcon { Glyph = "\uE80A" },
		};
		showItemsItem.Click += (_, _) => this.ShowItemsInView();

		flyout.Items.Add(setLocationItem);
		flyout.Items.Add(new MenuFlyoutSeparator());
		flyout.Items.Add(showItemsItem);
	}

	/// <summary>
	/// 別のタブ・ウィンドウからドラッグされたアイテムが地図の上に来たとき、その地点を位置情報にできることを示します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_DragOver(object sender, DragEventArgs e) {
		if (!MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.AcceptedOperation = DataPackageOperation.Link;
		e.DragUIOverride.Caption = this._stringProvider.GetString("MapViewer_DropToSetLocationCaption");
		e.Handled = true;
	}

	/// <summary>
	/// ドラッグされたアイテムの位置情報を、落とした地点に設定します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void Map_Drop(object sender, DragEventArgs e) {
		if (this.ViewModel is not { } vm || !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.Handled = true;
		var location = this.Map.ViewToLocation(e.GetPosition(this.Map));
		if (location is null) {
			return;
		}
		var dataView = e.DataView;
		var deferral = e.GetDeferral();
		var latitude = location.Latitude;
		var longitude = location.Longitude;
		await UiActionHelper.RunSafelyAsync(async () => {
			IReadOnlyList<long> ids;
			try {
				ids = await MediaItemDragData.GetMediaItemIdsAsync(dataView);
			} finally {
				deferral.Complete();
			}
			if (ids.Count == 0) {
				return;
			}
			await vm.SetLocationAsync(ids, latitude, longitude);
			this._immediatePinUpdateRequest.OnNext(Unit.Default);
		}, "位置情報の設定");
	}
}