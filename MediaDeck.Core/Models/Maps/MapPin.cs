using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// マップピン
/// </summary>
/// <remarks>
/// このグループを一つのピンとして表示する
/// </remarks>
public class MapPin : ModelBase {
	/// <summary>
	/// 追加済みのアイテム。多数のアイテムをまとめたピンで重複判定が線形探索にならないようにする。
	/// </summary>
	private readonly HashSet<IMediaItemModel> _itemSet = [];

	/// <summary>
	/// 一括置換中に中間カウント（0 件）を通知しないための抑止フラグ。
	/// </summary>
	private bool _suppressCountSync;

	/// <summary>
	/// 代表メディア
	/// </summary>
	public ReactiveProperty<IMediaItemModel> Core {
		get;
	} = new();

	/// <summary>
	/// 表示領域
	/// </summary>
	/// <remarks>
	/// この領域がかぶるアイテムを吸収していく
	/// </remarks>
	public Rectangle CoreRectangle {
		get;
		set;
	}

	/// <summary>
	/// 件数
	/// </summary>
	public ReactiveProperty<int> Count {
		get;
	} = new(0);

	/// <summary>
	/// メディアアイテムリスト
	/// VM作成中にコレクションが変化する可能性がある場合は必ずSyncRootでロックすること。
	/// </summary>
	public ObservableList<IMediaItemModel> Items {
		get;
	} = [];

	public ILocation? Location {
		get;
	}

	/// <summary>
	/// ピン状態
	/// </summary>
	public IBindableReactiveProperty<PinState> PinState {
		get;
	} = new BindableReactiveProperty<PinState>(Maps.PinState.Unselected);

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="core">代表ファイル</param>
	/// <param name="rectangle">表示領域</param>
	public MapPin(IMediaItemModel core, Rectangle rectangle) {
		this.Core.Value = core;
		this._itemSet.Add(core);
		this.Items.Add(core);
		this.CoreRectangle = rectangle;
		this.Location = this.Core.Value.Location;
		this.Count.Value = this.Items.Count;
		this.Items.ObserveCountChanged().Subscribe(x => {
			if (!this._suppressCountSync) {
				this.Count.Value = x;
			}
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 重複を O(1) で判定しながらアイテムを 1 件追加します。
	/// </summary>
	/// <param name="item">追加するアイテム。</param>
	/// <returns>追加された場合は <see langword="true"/>、既に含まれている場合は <see langword="false"/>。</returns>
	public bool AddItemFast(IMediaItemModel item) {
		if (!this._itemSet.Add(item)) {
			return false;
		}
		this.Items.Add(item);
		return true;
	}

	/// <summary>
	/// ピンに含まれるアイテムをまとめて置き換えます。件数変更通知の連発を避けるために使用します。
	/// </summary>
	/// <param name="items">置き換えるアイテム一覧。</param>
	public void ReplaceItems(IReadOnlyList<IMediaItemModel> items) {
		this._itemSet.Clear();
		var unique = new List<IMediaItemModel>(items.Count);
		foreach (var item in items) {
			if (this._itemSet.Add(item)) {
				unique.Add(item);
			}
		}
		this._suppressCountSync = true;
		try {
			this.Items.Clear();
			if (unique.Count > 0) {
				this.Items.AddRange(unique);
			}
		} finally {
			this._suppressCountSync = false;
			this.Count.Value = this.Items.Count;
		}
	}

	public override string ToString() {
		return $"<[{base.ToString()}] {this.Core.Value.FilePath}>";
	}
}

/// <summary>
/// ピン状態
/// </summary>
public enum PinState {
	Selected,
	Indeterminate,
	Unselected
}