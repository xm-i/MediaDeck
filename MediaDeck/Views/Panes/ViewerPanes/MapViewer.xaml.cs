using System.Collections.Specialized;
using CommunityToolkit.Mvvm.DependencyInjection;
using MapControl;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Objects.Maps;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをマップ上に表示するビュー。
/// </summary>
public sealed partial class MapViewer {
	private readonly Subject<Unit> PinUpdateRequest = new();
	private readonly CompositeDisposable _disposables = new();
	private readonly SerialDisposable _filesSubscription = new();
	private readonly SerialDisposable _routeSubscription = new();
	private readonly IStringProvider _stringProvider;

	public MapViewer() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		this._routeSubscription.AddTo(this._disposables);
		this.PinUpdateRequest
			.Debounce(TimeSpan.FromMilliseconds(300))
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(x => {
				if (this.Map is not { } map) {
					return;
				}
				if (this.ViewModel is not { } mapVm) {
					return;
				}
				var leftTop = map.ViewToLocation(new(0, 0));
				var rightBottom = map.ViewToLocation(new(map.ActualWidth, map.ActualHeight));

				mapVm.BoundsNorthWest.Value = new MediaDeckLocation(leftTop.Latitude, leftTop.Longitude);
				mapVm.BoundsSouthEast.Value = new MediaDeckLocation(rightBottom.Latitude, rightBottom.Longitude);

				mapVm.UpdateItemsForMapView(loc => {
					var viewPoint = map.LocationToView(new Location(loc.Latitude, loc.Longitude));
					return new System.Drawing.Point((int)viewPoint.X, (int)viewPoint.Y);
				}, 100);
			}).AddTo(this._disposables);
	}

	/// <summary>
	/// マップコントロールがロードされた際の処理。イベントを接続し初期状態にフィットさせます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_Loaded(object sender, RoutedEventArgs e) {
		this.Map.ViewportChanged -= this.Map_ViewportChanged;
		this.Map.ViewportChanged += this.Map_ViewportChanged;

		if (this.ViewModel is not { } vm) {
			return;
		}

		// 初期状態で全アイテムが入るように調整
		// Files が空でない場合は即座に、空の場合は最初の更新を待つ
		if (vm.MediaContentLibraryViewModel.Files.Count > 0) {
			vm.FitToItems(this.Map.ActualWidth, this.Map.ActualHeight);
		}

		this.SubscribeFiles(vm);
		this.SubscribeRoute(vm);
	}

	/// <summary>
	/// マップコントロールがアンロードされた際の処理。イベントハンドラおよびコレクション購読を解除します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_Unloaded(object sender, RoutedEventArgs e) {
		this.Map.ViewportChanged -= this.Map_ViewportChanged;
		this._filesSubscription.Disposable = null;
		this._routeSubscription.Disposable = null;
	}

	/// <summary>
	/// ViewModelが変更された際の処理。新しいViewModelのファイルコレクションを購読します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(MapViewerViewModel? oldViewModel, MapViewerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.Map.IsLoaded) {
			this.SubscribeFiles(newViewModel);
			this.SubscribeRoute(newViewModel);
			if (newViewModel?.MediaContentLibraryViewModel.Files.Count > 0) {
				newViewModel.FitToItems(this.Map.ActualWidth, this.Map.ActualHeight);
			}
		}
	}

	/// <summary>
	/// ファイルコレクションの変更を購読します。古い購読は自動的に破棄されます。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void SubscribeFiles(MapViewerViewModel? vm) {
		if (vm?.MediaContentLibraryViewModel?.Files is { } files) {
			this._filesSubscription.Disposable = Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (s, e) => h(e),
				h => files.CollectionChanged += h,
				h => files.CollectionChanged -= h
			).Subscribe(_ => {
				this.DispatcherQueue.TryEnqueue(() => {
					vm.UpdateRoute();
					this.PinUpdateRequest.OnNext(Unit.Default);
				});
			});
		} else {
			this._filesSubscription.Disposable = null;
		}
	}

	/// <summary>
	/// ピンがタップされた際の処理。タップされたピンを選択状態にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Pin_Tapped(object sender, TappedRoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		var pinVm = (MapPinViewModel)((FrameworkElement)sender).DataContext;
		vm.SelectPin(pinVm);
	}

	/// <summary>
	/// マップのビューポート変更時のイベントハンドラ。ピン更新リクエストを発行します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Map_ViewportChanged(object? sender, EventArgs e) {
		this.PinUpdateRequest.OnNext(Unit.Default);
	}

	/// <summary>
	/// ルートの座標の変化を購読し、線を引き直します。古い購読は自動的に破棄されます。
	/// </summary>
	/// <param name="vm">ViewModel。</param>
	private void SubscribeRoute(MapViewerViewModel? vm) {
		if (vm is null) {
			this._routeSubscription.Disposable = null;
			this.RoutePolyline.Locations = null;
			return;
		}
		this._routeSubscription.Disposable = vm.RouteLocations
			.Subscribe(locations => {
				this.RoutePolyline.Locations = locations.Count < 2
					? null
					: locations.Select(x => new Location(x.Latitude, x.Longitude)).ToArray();
			});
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
		var latitude = location.Latitude;
		var longitude = location.Longitude;
		var selectedCount = vm.SelectedCount;

		var setLocationItem = new MenuFlyoutItem {
			Text = this._stringProvider.GetString("MapViewer_SetLocationHereFormat", selectedCount),
			Icon = new FontIcon { Glyph = "\uE707" },
			IsEnabled = selectedCount > 0
		};
		setLocationItem.Click += async (_, _) => {
			await UiActionHelper.RunSafelyAsync(async () => {
				await vm.SetLocationOfSelectedAsync(latitude, longitude);
				this.PinUpdateRequest.OnNext(Unit.Default);
			}, "位置情報の設定");
		};
		var showItemsItem = new MenuFlyoutItem {
			Text = this._stringProvider.GetString("MapViewer_ShowItemsInViewMenu"),
			Icon = new FontIcon { Glyph = "\uE80A" }
		};
		showItemsItem.Click += (_, _) => this.ShowItemsInView();

		var flyout = new MenuFlyout();
		flyout.Items.Add(setLocationItem);
		flyout.Items.Add(new MenuFlyoutSeparator());
		flyout.Items.Add(showItemsItem);
		flyout.ShowAt(this.Map, point);
		e.Handled = true;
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
		var ids = MediaItemDragData.GetMediaItemIds(e.DataView);
		if (ids.Count == 0 || this.Map.ViewToLocation(e.GetPosition(this.Map)) is not { } location) {
			return;
		}
		var latitude = location.Latitude;
		var longitude = location.Longitude;
		await UiActionHelper.RunSafelyAsync(async () => {
			await vm.SetLocationAsync(ids, latitude, longitude);
			this.PinUpdateRequest.OnNext(Unit.Default);
		}, "位置情報の設定");
	}
}