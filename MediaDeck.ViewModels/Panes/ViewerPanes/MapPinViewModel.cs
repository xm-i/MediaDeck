using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Core.Models.Maps;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// マップピン ViewModel
/// </summary>
public class MapPinViewModel : ViewModelBase {
	private readonly ObservableList<IMediaItemViewModel> _items = [];

	/// <summary>
	/// 追加済みのアイテム。多数のアイテムをまとめたピンで、重複確認がリストの線形探索にならないようにする。
	/// </summary>
	private readonly HashSet<IMediaItemViewModel> _itemSet = [];

	/// <summary>
	/// モデル (内部用)
	/// </summary>
	private MapPin Model {
		get;
	}

	/// <summary>
	/// クラスタに含まれるアイテムリスト
	/// </summary>
	public IReadOnlyList<IMediaItemViewModel> Items {
		get {
			return this._items;
		}
	}

	/// <summary>
	/// 代表アイテム
	/// </summary>
	public IMediaItemViewModel Core {
		get;
	}

	/// <summary>
	/// 位置情報
	/// </summary>
	public ILocation? Location {
		get;
	}

	/// <summary>
	/// 表示領域 (クラスタリング計算用)
	/// </summary>
	public Rectangle CoreRectangle {
		get {
			return this.Model.CoreRectangle;
		}
	}

	/// <summary>
	/// 件数
	/// </summary>
	public BindableReactiveProperty<int> Count {
		get;
	}

	/// <summary>
	/// 複数アイテムをまとめたクラスターかどうか（2 件以上のとき <see langword="true"/>）
	/// </summary>
	public BindableReactiveProperty<bool> IsCluster {
		get;
	}

	/// <summary>
	/// ピン状態
	/// </summary>
	public BindableReactiveProperty<PinState> PinState {
		get;
	}

	/// <summary>
	/// 選択中か
	/// </summary>
	public ReadOnlyReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// 一部選択中か
	/// </summary>
	public ReadOnlyReactiveProperty<bool> IsIndeterminate {
		get;
	}

	/// <summary>
	/// 選択中か（XAML バインディング用）
	/// </summary>
	public BindableReactiveProperty<bool> IsSelectedState {
		get;
	}

	/// <summary>
	/// 一部選択中か（XAML バインディング用）
	/// </summary>
	public BindableReactiveProperty<bool> IsIndeterminateState {
		get;
	}

	/// <summary>
	/// 代表アイテム 1 件のみでマップピンを初期化します。
	/// </summary>
	/// <param name="core">代表アイテム。</param>
	/// <param name="rect">表示領域。</param>
	public MapPinViewModel(IMediaItemViewModel core, Rectangle rect)
		: this(core, [core], rect) {
	}

	/// <summary>
	/// 代表アイテムと構成アイテム一覧を指定して、一括でマップピンを初期化します。
	/// </summary>
	/// <param name="core">代表アイテム。</param>
	/// <param name="items">クラスターに含まれるアイテム一覧。</param>
	/// <param name="rect">表示領域。</param>
	public MapPinViewModel(IMediaItemViewModel core, IReadOnlyList<IMediaItemViewModel> items, Rectangle rect) {
		this.Core = core;
		this.Model = new MapPin(core.FileModel, rect).AddTo(this.CompositeDisposable);
		this.Location = this.Model.Location;

		this.ApplyItems(items);

		// モデルのプロパティと同期
		this.Count = this.Model.Count.AsObservable().ToBindableReactiveProperty(this.Model.Count.Value).AddTo(this.CompositeDisposable);
		this.IsCluster = this.Count.Select(x => x > 1).ToBindableReactiveProperty(this.Count.Value > 1).AddTo(this.CompositeDisposable);
		this.PinState = this.Model.PinState.AsObservable().ToBindableReactiveProperty(this.Model.PinState.Value).AddTo(this.CompositeDisposable);

		this.IsSelected = this.PinState.Select(x => x == MediaDeck.Core.Models.Maps.PinState.Selected).ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsIndeterminate = this.PinState.Select(x => x == MediaDeck.Core.Models.Maps.PinState.Indeterminate).ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsSelectedState = this.PinState.Select(x => x == MediaDeck.Core.Models.Maps.PinState.Selected).ToBindableReactiveProperty(this.PinState.Value == MediaDeck.Core.Models.Maps.PinState.Selected).AddTo(this.CompositeDisposable);
		this.IsIndeterminateState = this.PinState.Select(x => x == MediaDeck.Core.Models.Maps.PinState.Indeterminate).ToBindableReactiveProperty(this.PinState.Value == MediaDeck.Core.Models.Maps.PinState.Indeterminate).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// アイテムを 1 件追加します。
	/// </summary>
	/// <param name="item">追加するアイテム。</param>
	public void AddItem(IMediaItemViewModel item) {
		if (!this._itemSet.Add(item)) {
			return;
		}
		this._items.Add(item);
		this.Model.AddItemFast(item.FileModel);
	}

	/// <summary>
	/// 既存ピンを再利用しながら、構成アイテムと表示領域を差分更新します。
	/// </summary>
	/// <param name="items">更新後のクラスター構成アイテム。</param>
	/// <param name="rect">更新後の表示領域。</param>
	public void UpdateCluster(IReadOnlyList<IMediaItemViewModel> items, Rectangle rect) {
		this.Model.CoreRectangle = rect;
		if (this.HasSameItems(items)) {
			return;
		}
		this.ApplyItems(items);
	}

	/// <summary>
	/// ピンの選択状態に応じた重なり順（ZIndex）を返します。
	/// </summary>
	/// <returns>ZIndex 値。</returns>
	public int GetZIndex() {
		return this.PinState.Value switch {
			MediaDeck.Core.Models.Maps.PinState.Selected => 10,
			MediaDeck.Core.Models.Maps.PinState.Indeterminate => 5,
			_ => 0,
		};
	}

	/// <summary>
	/// このピンに含まれるアイテムの位置情報の範囲を返します。
	/// </summary>
	/// <returns>最小・最大緯度経度と、位置に広がりがあるかどうか。</returns>
	public (double MinLat, double MaxLat, double MinLon, double MaxLon, bool HasSpread) GetLocationBounds() {
		double? refLon = null;
		var minLat = double.MaxValue;
		var maxLat = double.MinValue;
		var minOffset = double.MaxValue;
		var maxOffset = double.MinValue;
		var hasAny = false;

		foreach (var item in this._items) {
			if (item.Location is not { } loc) {
				continue;
			}
			hasAny = true;
			refLon ??= loc.Longitude;
			minLat = Math.Min(minLat, loc.Latitude);
			maxLat = Math.Max(maxLat, loc.Latitude);

			// 日付変更線付近で広がりが 360 度近くに膨らまないよう、基準経度からの最短差で集計する
			var offset = loc.Longitude - refLon.Value;
			if (offset is > 180.0 or < -180.0) {
				offset = ((offset + 540.0) % 360.0) - 180.0;
			}
			minOffset = Math.Min(minOffset, offset);
			maxOffset = Math.Max(maxOffset, offset);
		}

		if (!hasAny || refLon is null) {
			return (0, 0, 0, 0, false);
		}

		var minLon = refLon.Value + minOffset;
		var maxLon = refLon.Value + maxOffset;
		var hasSpread = (maxLat - minLat) > 1e-5 || (maxOffset - minOffset) > 1e-5;
		return (minLat, maxLat, minLon, maxLon, hasSpread);
	}

	/// <summary>
	/// 現在の構成アイテムが指定された一覧と完全に同じ集合かどうかを判定します。
	/// </summary>
	/// <param name="items">比較対象のアイテム一覧。</param>
	/// <returns>同じ構成の場合は <see langword="true"/>。</returns>
	private bool HasSameItems(IReadOnlyList<IMediaItemViewModel> items) {
		if (items.Count != this._items.Count) {
			return false;
		}
		for (var i = 0; i < items.Count; i++) {
			if (!this._itemSet.Contains(items[i])) {
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// 構成アイテム一覧を重複なく一括で反映します。
	/// </summary>
	/// <param name="items">反映するアイテム一覧。</param>
	private void ApplyItems(IReadOnlyList<IMediaItemViewModel> items) {
		this._itemSet.Clear();
		this._items.Clear();

		var fileModels = new List<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel>(items.Count);
		var added = new List<IMediaItemViewModel>(items.Count);
		foreach (var item in items) {
			if (this._itemSet.Add(item)) {
				added.Add(item);
				fileModels.Add(item.FileModel);
			}
		}
		if (added.Count > 0) {
			this._items.AddRange(added);
		}
		this.Model.ReplaceItems(fileModels);
	}
}