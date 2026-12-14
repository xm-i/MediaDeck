using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 地図上にメディアアイテムを配置・表示するマップビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MapViewerViewModel : ViewerPaneViewModelBase {
	private readonly ILocationFactory _locationFactory;

	/// <summary>
	/// <see cref="MapViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイル管理モデル。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="locationFactory">位置情報ファクトリ。</param>
	/// <param name="executionConfig">外部実行設定モデル。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス。</param>
	public MapViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ILocationFactory locationFactory,
		ExecutionConfigModel executionConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler)
		: base(ViewerType.Map, "Map", "\uE800", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, clipboardService, fileRecycler) {
		this._locationFactory = locationFactory;

		this.Center = new BindableReactiveProperty<ILocation>(this._locationFactory.Create(35, 135)).AddTo(this.CompositeDisposable);
		this.MapPins = new BindableReactiveProperty<IEnumerable<MapPinViewModel>?>().AddTo(this.CompositeDisposable);
		this.BoundsNorthWest = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.BoundsSouthEast = new BindableReactiveProperty<ILocation?>().AddTo(this.CompositeDisposable);
		this.ZoomLevel = new BindableReactiveProperty<double>(11).AddTo(this.CompositeDisposable);

		// 選択ファイルの変化を監視してピンの PinState を更新
		mediaContentLibraryViewModel.SelectedFiles
			.Subscribe(selectedFiles => this.UpdatePinStates(selectedFiles))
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
	/// ピンが選択されたときに呼び出す。対応するメディアを SelectedFiles に設定し、カメラ位置を更新する。
	/// </summary>
	public void SelectPin(MapPinViewModel pinVm) {
		if (pinVm is null) {
			return;
		}
		// ピンに含まれるメディアをすべて選択状態にする
		this.MediaContentLibraryViewModel.SelectedFiles.Value = pinVm.Items.ToArray();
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
	/// すべてのアイテムが表示されるように地図の中心とズームレベルを調整する
	/// </summary>
	/// <param name="mapWidth">地図コントロールの幅</param>
	/// <param name="mapHeight">地図コントロールの高さ</param>
	public void FitToItems(double mapWidth, double mapHeight) {
		var locations = this.MediaContentLibraryViewModel.Files
			.Select(x => x.Location)
			.Where(x => x is { })
			.ToList();

		if (locations.Count == 0) {
			return;
		}

		var minLat = locations.Min(x => x!.Latitude);
		var maxLat = locations.Max(x => x!.Latitude);
		var minLon = locations.Min(x => x!.Longitude);
		var maxLon = locations.Max(x => x!.Longitude);

		this.Center.Value = this._locationFactory.Create((minLat + maxLat) / 2, (minLon + maxLon) / 2);

		if (mapWidth <= 0 || mapHeight <= 0) {
			return;
		}

		double lonDiff = maxLon - minLon;
		if (lonDiff < 0) {
			lonDiff += 360;
		}

		if (lonDiff == 0 && maxLat - minLat == 0) {
			this.ZoomLevel.Value = 15;
			return;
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