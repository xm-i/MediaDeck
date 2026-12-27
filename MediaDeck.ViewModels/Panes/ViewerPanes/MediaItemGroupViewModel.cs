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
	/// <param name="shortTitle">一覧で見出しにする短い名前。<c>null</c> のときは <paramref name="title"/> を使う。</param>
	/// <param name="context">短い名前を補う文脈（フォルダーなら親フォルダーのパス）。</param>
	public MediaItemGroupViewModel(string groupId, string title, string? shortTitle = null, string? context = null) {
		this.GroupId = groupId;
		this.Title = title;
		this.ShortTitle = string.IsNullOrEmpty(shortTitle) ? title : shortTitle;
		this.Context = context ?? string.Empty;
		this.ItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.ItemCountNumberText = this.ItemCount
			.Select(c => $"{c:N0}")
			.ToBindableReactiveProperty("0")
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
	/// グループ一覧で見出しにする短い名前を取得します（フォルダーなら末尾のフォルダー名）。
	/// </summary>
	public string ShortTitle {
		get;
	}

	/// <summary>
	/// <see cref="ShortTitle"/> を補う文脈を取得します（フォルダーなら親フォルダーのパス。無い場合は空文字）。
	/// </summary>
	public string Context {
		get;
	}

	/// <summary>
	/// <see cref="Context"/> を表示するかどうかを取得します。
	/// </summary>
	public bool HasContext {
		get {
			return this.Context.Length > 0;
		}
	}

	/// <summary>
	/// グループに属するアイテム件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// 括弧を付けない件数の表示用文字列を取得します（グループ一覧の右端に表示）。
	/// </summary>
	public BindableReactiveProperty<string> ItemCountNumberText {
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
	/// 表示中のグループへの追加は 1 件ずつの <c>Add</c> 通知にし、空のグループへの追加は単一の <c>Reset</c> 通知にまとめます。
	/// </summary>
	/// <param name="items">追加するメディアアイテム一覧。</param>
	public void AddItems(IReadOnlyList<IMediaItemViewModel> items) {
		if (items.Count == 0) {
			return;
		}
		if (this._items.Count == 0) {
			this._items.AddRange(items);
		} else {
			// Reset で通知すると、表示中のカードがすべて作り直され、続きを読み込むたびに一覧がちらつく
			foreach (var item in items) {
				this._items.Add(item);
			}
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

	/// <summary>
	/// グループの見出しを返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>グループの見出し。</returns>
	public override string ToString() {
		return this.Title;
	}
}