using MediaDeck.Common.Base;
using MediaDeck.Common.Collections;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// グルーピング表示における 1 つのグループを表す ViewModel。
/// 将来の折りたたみ・SemanticZoom 拡張に対応できるプロパティ構造を備えます。
/// </summary>
public class MediaItemGroupViewModel : ViewModelBase {
	private readonly ObservableList<IMediaItemViewModel> _items = [];

	/// <summary>
	/// <see cref="MediaItemGroupViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="groupId">グループ識別子。</param>
	/// <param name="title">グループ表示名。</param>
	public MediaItemGroupViewModel(string groupId, string title) {
		this.GroupId = groupId;
		this.Title = title;
		this.ItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.ItemCountText = this.ItemCount
			.Select(c => $"({c:N0})")
			.ToBindableReactiveProperty("(0)")
			.AddTo(this.CompositeDisposable);
		this.IsExpanded = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.Items = this._items.ToNotifyCollectionChangedResetOnRange().AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// グループを一意に識別するIDを取得します。
	/// </summary>
	public string GroupId {
		get;
	}

	/// <summary>
	/// グループヘッダーに表示するタイトルを取得します。
	/// </summary>
	public string Title {
		get;
	}

	/// <summary>
	/// グループに属するアイテム件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// 件数の表示用フォーマット済み文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> ItemCountText {
		get;
	}

	/// <summary>
	/// グループが展開されているかどうかを取得または設定します（将来の折りたたみ機能用）。
	/// </summary>
	public BindableReactiveProperty<bool> IsExpanded {
		get;
	}

	/// <summary>
	/// グループに属するメディアアイテム ViewModel のバインディング用コレクションを取得します。
	/// </summary>
	public ResetOnRangeNotifyCollectionChangedList<IMediaItemViewModel> Items {
		get;
	}

	/// <summary>
	/// 指定されたメディアアイテム群をこのグループの末尾へ追加し、件数を更新します。
	/// 複数件追加時は単一の <c>Reset</c> 通知が発行されます。
	/// </summary>
	/// <param name="items">追加するメディアアイテム一覧。</param>
	public void AddItems(IReadOnlyList<IMediaItemViewModel> items) {
		if (items.Count == 0) {
			return;
		}
		if (items.Count == 1) {
			this._items.Add(items[0]);
		} else {
			this._items.AddRange(items);
		}
		this.ItemCount.Value = this._items.Count;
	}

	/// <summary>
	/// 指定されたメディアアイテムをこのグループから削除し、件数を更新します。
	/// </summary>
	/// <param name="item">削除対象のメディアアイテム。</param>
	/// <returns>削除された場合は <c>true</c>。</returns>
	public bool RemoveItem(IMediaItemViewModel item) {
		if (!this._items.Remove(item)) {
			return false;
		}
		this.ItemCount.Value = this._items.Count;
		return true;
	}
}