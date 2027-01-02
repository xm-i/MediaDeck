using System.Collections.Specialized;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 地図上にメディアアイテムを配置・表示するマップビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MapViewerViewModel : ViewerPaneViewModelBase {
	/// <summary>
	/// 地図タイルの最大ズームレベル。
	/// </summary>
	private const double MaxMapZoomLevel = 19;

	private readonly ILocationFactory _locationFactory;
	private readonly MediaItemLocationEditor _locationEditor;
	private readonly ObservableList<MapPinViewModel> _mapPins = [];

	/// <summary>位置情報を持つ読み込み済みアイテムのキャッシュ。</summary>
	private IMediaItemViewModel[] _locatedItems = [];

	/// <summary>位置情報キャッシュを作り直す必要があるかどうか。</summary>
	private bool _isLocatedItemsDirty = true;

	/// <summary>すべてのファイルが入るように、地図の中心と縮尺を合わせる必要があるか</summary>
	private bool _isFitPending = true;

	/// <summary>
	/// <see cref="MapViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイル管理モデル。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="locationFactory">位置情報ファクトリ。</param>
	/// <param name="executionConfig">外部実行設定モデル。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス。</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口。</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス。</param>
	/// <param name="locationEditor">位置情報を手動で設定するクラス。</param>
	public MapViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ILocationFactory locationFactory,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer fileReanalyzer,
		MediaItemLocationEditor locationEditor)
		: base(ViewerType.Map, "Map", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, uiConfig, clipboardService, fileRecycler, internalViewerLauncher, fileReanalyzer) {
		this._locationFactory = locationFactory;
		this._locationEditor = locationEditor;
		this.MapStyle = uiConfig.MapStyle;

		this.Center = new BindableReactiveProperty<ILocation>(this._locationFactory.Create(35, 135)).AddTo(this.CompositeDisposable);
		this.MapPins = this._mapPins
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.BoundsNorthWest = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.BoundsSouthEast = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.ZoomLevel = new BindableReactiveProperty<double>(11).AddTo(this.CompositeDisposable);
		this.LocatedItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.HasLocatedItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ShowNoLocatedItemsNotice = mediaContentLibraryViewModel.IsSearching
			.CombineLatest(mediaContentLibraryViewModel.LoadedCount, this.LocatedItemCount, (searching, loaded, located) => !searching && loaded > 0 && located == 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		// 選択ファイルの変化を監視してピンの PinState を更新
		mediaContentLibraryViewModel.SelectedFiles
			.Subscribe(selectedFiles => this.UpdatePinStates(selectedFiles))
			.AddTo(this.CompositeDisposable);

		// ファイル一覧の変更時はキャッシュを無効化し、検索終了時にまとめて再構築する
		var files = mediaContentLibraryViewModel.Files;
		Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (_, e) => h(e),
				h => files.CollectionChanged += h,
				h => files.CollectionChanged -= h)
			.Subscribe(_ => this._isLocatedItemsDirty = true)
			.AddTo(this.CompositeDisposable);

		// ほかのビューアを表示している間に検索し直したら、次に地図を表示したときに合わせ直す
		mediaContentLibraryViewModel.IsSearching
			.Subscribe(isSearching => {
				if (isSearching && !this.IsSelected.Value) {
					this._isFitPending = true;
				} else if (!isSearching) {
					this.RefreshLocatedItems();
				}
			})
			.AddTo(this.CompositeDisposable);

		// 位置情報が更新されたらキャッシュを作り直す
		FileNotifications.PositionsUpdated
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.RefreshLocatedItems())
			.AddTo(this.CompositeDisposable);

		this.RefreshLocatedItems();
	}

	/// <summary>
	/// 地図タイルの表示スタイル設定
	/// </summary>
	public ReadOnlyReactiveProperty<MapStyle> MapStyle {
		get;
	}

	/// <summary>
	/// 地図上のピンリスト（差分更新対応）
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<MapPinViewModel> MapPins {
		get;
	}

	/// <summary>
	/// 地図の中心座標
	/// </summary>
	public BindableReactiveProperty<ILocation> Center {
		get;
	}

	/// <summary>
	/// 地図の表示範囲（北西の緯度経度）
	/// </summary>
	public BindableReactiveProperty<ILocation?> BoundsNorthWest {
		get;
	}

	/// <summary>
	/// 地図の表示範囲（南東の緯度経度）
	/// </summary>
	public BindableReactiveProperty<ILocation?> BoundsSouthEast {
		get;
	}

	/// <summary>
	/// 地図のズームレベル
	/// </summary>
	public BindableReactiveProperty<double> ZoomLevel {
		get;
	}

	/// <summary>
	/// 位置情報を持つ読み込み済みアイテムの件数
	/// </summary>
	public BindableReactiveProperty<int> LocatedItemCount {
		get;
	}

	/// <summary>
	/// 位置情報を持つ読み込み済みアイテムが 1 件以上あるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasLocatedItems {
		get;
	}

	/// <summary>
	/// 検索結果があるのに位置情報のあるファイルが 0 件である案内を表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowNoLocatedItemsNotice {
		get;
	}

	/// <summary>
	/// 位置情報を設定できる選択中のアイテムの数
	/// </summary>
	public int SelectedCount {
		get {
			return this.MediaContentLibraryViewModel.SelectedFiles.Value?.Length ?? 0;
		}
	}

	/// <summary>
	/// 読み込み済みファイルから位置情報を持つアイテムのキャッシュを作り直します。
	/// </summary>
	public void RefreshLocatedItems() {
		this._locatedItems = this.MediaContentLibraryViewModel.Files
			.Where(x => x.Location is not null)
			.ToArray();
		this._isLocatedItemsDirty = false;
		var count = this._locatedItems.Length;
		this.LocatedItemCount.Value = count;
		this.HasLocatedItems.Value = count > 0;
	}

	/// <summary>
	/// 今の地図の表示範囲に入るアイテムを、検索条件に加えて一覧表示します。
	/// </summary>
	/// <remarks>
	/// 範囲の条件は OR のすべての行に加えます（行ごとに範囲外のアイテムが混ざらないようにするため）。
	/// 既に地図の範囲の条件がある場合は置き換えます。
	/// </remarks>
	/// <returns>表示範囲が決まっていて条件を加えた場合は true。</returns>
	public bool ShowItemsInView() {
		if (this.BoundsNorthWest.Value is not { } nw || this.BoundsSouthEast.Value is not { } se) {
			return false;
		}
		var bounds = new GeoBoundsSearchCondition {
			North = nw.Latitude,
			South = se.Latitude,
			West = nw.Longitude,
			East = se.Longitude
		};
		this.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => AddToAllRows(list, bounds));
		this.SwitchToFileListViewer();
		return true;
	}

	/// <summary>
	/// 地図の範囲の条件をすべての行に加えます。既にある地図の範囲の条件は取り除きます。
	/// </summary>
	/// <param name="list">検索条件の一覧。</param>
	/// <param name="bounds">加える条件。</param>
	public static void AddToAllRows(IList<ISearchCondition> list, GeoBoundsSearchCondition bounds) {
		for (var i = list.Count - 1; i >= 0; i--) {
			if (list[i] is GeoBoundsSearchCondition) {
				list.RemoveAt(i);
			}
		}
		var rowCount = list.Count(x => x is OrSeparatorSearchCondition) + 1;
		for (var row = rowCount - 1; row >= 0; row--) {
			SearchConditionRows.AddToRow(list, row, bounds);
		}
	}

	/// <summary>
	/// 選択中のアイテムの位置情報を、指定した地点に設定します（DB にだけ保存し、ファイルは書き換えません）。
	/// </summary>
	/// <param name="latitude">緯度。</param>
	/// <param name="longitude">経度。</param>
	/// <returns>更新した件数。</returns>
	public Task<int> SetLocationOfSelectedAsync(double latitude, double longitude) {
		var selected = this.MediaContentLibraryViewModel.SelectedFiles.Value ?? [];
		return this.SetLocationAsync(selected.Select(x => x.FileModel.Id).ToArray(), latitude, longitude);
	}

	/// <summary>
	/// 指定した ID のアイテムの位置情報を、指定した地点に設定します（DB にだけ保存し、ファイルは書き換えません）。
	/// </summary>
	/// <param name="ids">メディアアイテムの ID 一覧。</param>
	/// <param name="latitude">緯度。</param>
	/// <param name="longitude">経度。</param>
	/// <returns>更新した件数。</returns>
	public async Task<int> SetLocationAsync(IReadOnlyCollection<long> ids, double latitude, double longitude) {
		if (ids.Count == 0) {
			return 0;
		}
		var idSet = ids.ToHashSet();
		var loaded = this.MediaContentLibraryViewModel.Files
			.Select(x => x.FileModel)
			.Where(x => idSet.Contains(x.Id))
			.ToArray();
		var count = await this._locationEditor.SetLocationAsync(ids, loaded, latitude, longitude);
		this.RefreshLocatedItems();
		return count;
	}

	/// <summary>
	/// ピンが選択されたときに呼び出す。ピンに含まれるメディアをすべて選択状態にする。
	/// </summary>
	/// <param name="pinVm">選択されたピン。</param>
	public void SelectPin(MapPinViewModel pinVm) {
		if (pinVm is null) {
			return;
		}
		var library = this.MediaContentLibraryViewModel;
		var items = pinVm.Items.ToArray();
		// 前に選んでいたファイルを残すと、詳細表示に切り替えたときに、ピンに含まれないファイルが表示される
		library.SelectedFile.Value = null;
		library.SelectedFiles.Value = items;
		if (items.Length == 1) {
			library.SelectedFile.Value = items[0];
		}
	}

	/// <summary>
	/// 選択状態に基づいてピンの PinState を更新
	/// </summary>
	private void UpdatePinStates(IMediaItemViewModel[]? selectedFiles) {
		if (this._mapPins.Count == 0) {
			return;
		}
		var selectedSet = selectedFiles?.ToHashSet() ?? [];
		foreach (var pin in this._mapPins) {
			var pinItems = pin.Items;
			var selectedCount = pinItems.Count(m => selectedSet.Contains(m));
			pin.PinState.Value = selectedCount switch {
				0 => PinState.Unselected,
				_ when selectedCount == pinItems.Count => PinState.Selected,
				_ => PinState.Indeterminate
			};
		}
	}

	/// <summary>
	/// 正方形のピンサイズを使って表示範囲内のピンを差分更新します。
	/// </summary>
	/// <param name="locationToPoint">緯度経度を画面座標へ変換する関数。</param>
	/// <param name="pinSize">ピンの幅・高さ（px）。</param>
	public void UpdateItemsForMapView(Func<ILocation, System.Drawing.Point> locationToPoint, int pinSize) {
		this.UpdateItemsForMapView(locationToPoint, pinSize, pinSize);
	}

	/// <summary>
	/// 表示範囲を更新し、範囲内（または拡張範囲内）のメディアをクラスタリングしてピンを差分更新します。
	/// </summary>
	/// <param name="locationToPoint">緯度経度を画面座標へ変換する関数。</param>
	/// <param name="pinWidth">ピンの幅（px）。</param>
	/// <param name="pinHeight">ピンの高さ（px）。</param>
	/// <param name="extendedNorthWest">画面端のポップアウト防止に使う拡張範囲の北西端（省略時は表示範囲を使用）。</param>
	/// <param name="extendedSouthEast">画面端のポップアウト防止に使う拡張範囲の南東端（省略時は表示範囲を使用）。</param>
	public void UpdateItemsForMapView(
		Func<ILocation, System.Drawing.Point> locationToPoint,
		int pinWidth,
		int pinHeight,
		ILocation? extendedNorthWest = null,
		ILocation? extendedSouthEast = null) {
		var nw = extendedNorthWest ?? this.BoundsNorthWest.Value;
		var se = extendedSouthEast ?? this.BoundsSouthEast.Value;
		if (nw is null || se is null) {
			return;
		}

		if (this._isLocatedItemsDirty) {
			this.RefreshLocatedItems();
		}

		var cellWidth = Math.Max(1, pinWidth);
		var cellHeight = Math.Max(1, pinHeight);
		var clusters = new List<ClusterBuilder>();
		// 同じ大きさのピン同士は、左上の座標の差が幅・高さ未満のときだけ重なるため、
		// ピンサイズのマス目で空間分割して隣接するマスの候補だけを調べる
		var grid = new Dictionary<(int X, int Y), List<ClusterBuilder>>();

		foreach (var item in this._locatedItems) {
			if (item.Location is not { } location) {
				continue;
			}

			// 範囲外チェック（経度は日付変更線をまたぐ表示範囲に対応する）
			if (nw.Latitude < location.Latitude || se.Latitude > location.Latitude) {
				continue;
			}
			if (!MapViewport.TryGetVisibleLongitude(location.Longitude, nw.Longitude, se.Longitude, out var visibleLongitude)) {
				continue;
			}

			// 日付変更線をまたいで ±360 度ずらした経度でなければ、元の位置をそのまま使う
			var viewLocation = Math.Abs(visibleLongitude - location.Longitude) < 1e-9
				? location
				: this._locationFactory.Create(location.Latitude, visibleLongitude, location.Altitude);
			var viewPoint = locationToPoint(viewLocation);
			var rect = new Rectangle(viewPoint, new System.Drawing.Size(cellWidth, cellHeight));
			var centerX = viewPoint.X + (cellWidth / 2);
			var centerY = viewPoint.Y + (cellHeight / 2);
			var cell = (X: (int)Math.Floor((double)viewPoint.X / cellWidth), Y: (int)Math.Floor((double)viewPoint.Y / cellHeight));

			ClusterBuilder? target = null;
			var targetDistanceSq = long.MaxValue;
			for (var dx = -1; dx <= 1; dx++) {
				for (var dy = -1; dy <= 1; dy++) {
					if (!grid.TryGetValue((cell.X + dx, cell.Y + dy), out var candidates)) {
						continue;
					}
					foreach (var candidate in candidates) {
						if (!rect.IntersectsWith(candidate.CoreRect)) {
							continue;
						}
						// 重なり同士でも確実に最寄りのクラスターを選ぶため、中心座標の二乗距離を比較する
						var deltaX = (long)(centerX - candidate.CenterX);
						var deltaY = (long)(centerY - candidate.CenterY);
						var distanceSq = (deltaX * deltaX) + (deltaY * deltaY);
						if (distanceSq < targetDistanceSq) {
							target = candidate;
							targetDistanceSq = distanceSq;
						}
					}
				}
			}

			if (target is null) {
				var cluster = new ClusterBuilder(item, rect, centerX, centerY);
				clusters.Add(cluster);
				if (!grid.TryGetValue(cell, out var cellClusters)) {
					cellClusters = [];
					grid[cell] = cellClusters;
				}
				cellClusters.Add(cluster);
			} else {
				target.Items.Add(item);
			}
		}

		this.ReconcilePins(clusters);
		this.UpdatePinStates(this.MediaContentLibraryViewModel.SelectedFiles.Value);
	}

	/// <summary>
	/// 地図を初めて表示したときと、ほかのビューアで検索し直したあとに表示したときだけ、すべてのファイルが入るように地図を合わせる。
	/// 詳細ビューアなどから戻ったときは、見ていた場所のままにする。
	/// </summary>
	/// <remarks>
	/// ファイルの読み込みは表示のあとに終わることがあるため、読み込みが進むたびに呼ぶ。検索が終わるまでは何度でも合わせ直す。
	/// </remarks>
	/// <param name="mapWidth">地図コントロールの幅</param>
	/// <param name="mapHeight">地図コントロールの高さ</param>
	public void FitToItemsIfPending(double mapWidth, double mapHeight) {
		if (this._isFitPending && this.FitToItems(mapWidth, mapHeight)) {
			this._isFitPending = this.MediaContentLibraryViewModel.IsSearching.Value;
		}
	}

	/// <summary>
	/// すべてのアイテムが表示されるように地図の中心とズームレベルを調整する
	/// </summary>
	/// <param name="mapWidth">地図コントロールの幅</param>
	/// <param name="mapHeight">地図コントロールの高さ</param>
	/// <returns>調整できたかどうか。位置のあるファイルがない場合と、地図の大きさが決まっていない場合は <see langword="false"/></returns>
	public bool FitToItems(double mapWidth, double mapHeight) {
		if (this._isLocatedItemsDirty) {
			this.RefreshLocatedItems();
		}

		if (this._locatedItems.Length == 0 || mapWidth <= 0 || mapHeight <= 0) {
			return false;
		}

		var minLat = double.MaxValue;
		var maxLat = double.MinValue;
		var minLon = double.MaxValue;
		var maxLon = double.MinValue;
		foreach (var item in this._locatedItems) {
			if (item.Location is not { } loc) {
				continue;
			}
			minLat = Math.Min(minLat, loc.Latitude);
			maxLat = Math.Max(maxLat, loc.Latitude);
			minLon = Math.Min(minLon, loc.Longitude);
			maxLon = Math.Max(maxLon, loc.Longitude);
		}

		this.Center.Value = this._locationFactory.Create((minLat + maxLat) / 2, (minLon + maxLon) / 2);

		double lonDiff = maxLon - minLon;
		if (lonDiff < 0) {
			lonDiff += 360;
		}

		if (lonDiff == 0 && maxLat - minLat == 0) {
			this.ZoomLevel.Value = 15;
			return true;
		}

		// 簡易的なズームレベル計算（Webメルカトル投影を考慮）
		// マージンを考慮して 80% の範囲に収める
		const double padding = 0.8;
		const int tileSize = 256;

		// 経度方向のズーム
		double zoomLon = Math.Log(mapWidth * 360.0 / (lonDiff * tileSize / padding), 2);

		// 緯度方向のズーム（メルカトル投影）
		double latRadMin = minLat * Math.PI / 180.0;
		double latRadMax = maxLat * Math.PI / 180.0;
		double latDiffMerc = Math.Log(Math.Tan((latRadMax / 2.0) + (Math.PI / 4.0))) - Math.Log(Math.Tan((latRadMin / 2.0) + (Math.PI / 4.0)));
		double zoomLat = double.IsInfinity(latDiffMerc) || latDiffMerc <= 0
			? MaxMapZoomLevel
			: Math.Log(mapHeight * 2 * Math.PI / (latDiffMerc * tileSize / padding), 2);

		this.ZoomLevel.Value = Math.Clamp(Math.Min(zoomLon, zoomLat), 2, MaxMapZoomLevel);
		return true;
	}

	/// <summary>
	/// クラスタリング結果を既存のピンコレクションへ差分反映し、同一代表アイテムのピンは再利用します。
	/// </summary>
	/// <param name="clusters">新しく計算されたクラスター一覧。</param>
	private void ReconcilePins(List<ClusterBuilder> clusters) {
		var existingByCoreId = new Dictionary<long, MapPinViewModel>(this._mapPins.Count);
		foreach (var pin in this._mapPins) {
			existingByCoreId[pin.Core.FileModel.Id] = pin;
		}

		var activeCoreIds = new HashSet<long>(clusters.Count);
		var pinsToAdd = new List<MapPinViewModel>();

		foreach (var cluster in clusters) {
			var coreId = cluster.Core.FileModel.Id;
			if (existingByCoreId.TryGetValue(coreId, out var existingPin)
				&& HasSameLocation(existingPin.Location, cluster.Core.Location)) {
				activeCoreIds.Add(coreId);
				existingPin.UpdateCluster(cluster.Items, cluster.CoreRect);
			} else {
				pinsToAdd.Add(new MapPinViewModel(cluster.Core, cluster.Items, cluster.CoreRect));
			}
		}

		for (var i = this._mapPins.Count - 1; i >= 0; i--) {
			var pin = this._mapPins[i];
			if (!activeCoreIds.Contains(pin.Core.FileModel.Id)) {
				this._mapPins.RemoveAt(i);
				pin.Dispose();
			}
		}

		if (pinsToAdd.Count > 0) {
			this._mapPins.AddRange(pinsToAdd);
		}
	}

	/// <summary>
	/// 2 つの位置情報が実質的に同じ緯度・経度かどうかを判定します。
	/// </summary>
	/// <param name="a">位置情報 A。</param>
	/// <param name="b">位置情報 B。</param>
	/// <returns>同じ位置の場合は <see langword="true"/>。</returns>
	private static bool HasSameLocation(ILocation? a, ILocation? b) {
		if (a is null || b is null) {
			return a is null && b is null;
		}
		return Math.Abs(a.Latitude - b.Latitude) < 1e-12
			&& Math.Abs(a.Longitude - b.Longitude) < 1e-12;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var pin in this._mapPins) {
				pin.Dispose();
			}
			this._mapPins.Clear();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// クラスタリング計算中に使う軽量データ構造。
	/// </summary>
	private sealed class ClusterBuilder {
		public ClusterBuilder(IMediaItemViewModel core, Rectangle coreRect, int centerX, int centerY) {
			this.Core = core;
			this.CoreRect = coreRect;
			this.CenterX = centerX;
			this.CenterY = centerY;
			this.Items = [core];
		}

		public IMediaItemViewModel Core {
			get;
		}

		public Rectangle CoreRect {
			get;
		}

		public int CenterX {
			get;
		}

		public int CenterY {
			get;
		}

		public List<IMediaItemViewModel> Items {
			get;
		}
	}
}