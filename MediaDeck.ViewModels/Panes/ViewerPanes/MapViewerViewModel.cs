using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 地図上にメディアアイテムを配置・表示するマップビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MapViewerViewModel : ViewerPaneViewModelBase {
	private readonly ILocationFactory _locationFactory;
	private readonly MediaItemLocationEditor _locationEditor;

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

		this.Center = new BindableReactiveProperty<ILocation>(this._locationFactory.Create(35, 135)).AddTo(this.CompositeDisposable);
		this.MapPins = new BindableReactiveProperty<IEnumerable<MapPinViewModel>?>().AddTo(this.CompositeDisposable);
		this.BoundsNorthWest = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.BoundsSouthEast = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.ZoomLevel = new BindableReactiveProperty<double>(11).AddTo(this.CompositeDisposable);

		// 選択ファイルの変化を監視してピンの PinState を更新
		mediaContentLibraryViewModel.SelectedFiles
			.Subscribe(selectedFiles => this.UpdatePinStates(selectedFiles))
			.AddTo(this.CompositeDisposable);

		// ほかのビューアを表示している間に検索し直したら、次に地図を表示したときに合わせ直す
		mediaContentLibraryViewModel.IsSearching
			.Where(isSearching => isSearching && !this.IsSelected.Value)
			.Subscribe(_ => this._isFitPending = true)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 地図上のピンリスト
	/// </summary>
	public BindableReactiveProperty<IEnumerable<MapPinViewModel>?> MapPins {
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
	/// 位置情報を設定できる選択中のアイテムの数
	/// </summary>
	public int SelectedCount {
		get {
			return this.MediaContentLibraryViewModel.SelectedFiles.Value?.Length ?? 0;
		}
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
		if (this.MapPins.Value is not { } pins) {
			return;
		}
		var selectedSet = selectedFiles?.ToHashSet() ?? [];
		foreach (var pin in pins) {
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
	/// 表示範囲を更新し、範囲内メディアのみにピンを再生成する。
	/// </summary>
	public void UpdateItemsForMapView(Func<ILocation, System.Drawing.Point> locationToPoint, int pinSize) {
		if (this.BoundsNorthWest.Value is not { } nw || this.BoundsSouthEast.Value is not { } se) {
			return;
		}

		var list = new List<MapPinViewModel>();
		// 同じ大きさのピン同士は、左上の座標の差が縦横ともピンの大きさ未満のときだけ重なるため、
		// ピンの大きさのマス目で分けて隣接するマスのピンだけを調べる（全ピンとの比較による O(n²) を避ける）
		var cellSize = Math.Max(1, pinSize);
		var grid = new Dictionary<(int X, int Y), List<MapPinViewModel>>();

		foreach (var item in this.MediaContentLibraryViewModel.Files) {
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
			var rect = new Rectangle(viewPoint, new System.Drawing.Size(pinSize, pinSize));
			var cell = (X: (int)Math.Floor((double)viewPoint.X / cellSize), Y: (int)Math.Floor((double)viewPoint.Y / cellSize));

			MapPinViewModel? target = null;
			var targetDistance = double.MaxValue;
			for (var dx = -1; dx <= 1; dx++) {
				for (var dy = -1; dy <= 1; dy++) {
					if (!grid.TryGetValue((cell.X + dx, cell.Y + dy), out var pins)) {
						continue;
					}
					foreach (var pin in pins) {
						if (!rect.IntersectsWith(pin.CoreRectangle)) {
							continue;
						}
						var distance = rect.DistanceTo(pin.CoreRectangle);
						if (distance < targetDistance) {
							target = pin;
							targetDistance = distance;
						}
					}
				}
			}

			if (target is null) {
				var pin = new MapPinViewModel(item, rect);
				list.Add(pin);
				if (!grid.TryGetValue(cell, out var cellPins)) {
					cellPins = [];
					grid[cell] = cellPins;
				}
				cellPins.Add(pin);
			} else {
				target.AddItem(item);
			}
		}

		// 古いピンを Dispose する
		if (this.MapPins.Value is { } oldPins) {
			foreach (var oldPin in oldPins) {
				oldPin.Dispose();
			}
		}

		this.MapPins.Value = list.ToArray();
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
	private bool FitToItems(double mapWidth, double mapHeight) {
		var locations = this.MediaContentLibraryViewModel.Files
			.Select(x => x.Location)
			.Where(x => x is { })
			.ToList();

		if (locations.Count == 0 || mapWidth <= 0 || mapHeight <= 0) {
			return false;
		}

		var minLat = locations.Min(x => x!.Latitude);
		var maxLat = locations.Max(x => x!.Latitude);
		var minLon = locations.Min(x => x!.Longitude);
		var maxLon = locations.Max(x => x!.Longitude);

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
			? 21
			: Math.Log(mapHeight * 2 * Math.PI / (latDiffMerc * tileSize / padding), 2);

		this.ZoomLevel.Value = Math.Clamp(Math.Min(zoomLon, zoomLat), 2, 21);
		return true;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			if (this.MapPins.Value is { } pins) {
				foreach (var pin in pins) {
					pin.Dispose();
				}
			}
		}
		base.Dispose(disposing);
	}
}