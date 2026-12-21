using System.Collections.ObjectModel;
using System.Collections.Specialized;
using MediaDeck.Common.Base;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 検索欄の 1 行（OR で結ぶ条件のまとまり）の ViewModel。行の中の条件は AND で結びます。
/// </summary>
public class SearchConditionRowViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="SearchConditionRowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="isPending">「＋ OR」で追加したばかりで、まだ条件がない行かどうか。</param>
	/// <param name="hasSearchConditionsToSave">スマートアルバムとして保存できる検索条件があるかどうか（親が所有するため本クラスでは破棄しない）。</param>
	/// <param name="emptyPlaceholderText">行にトークンがないときに表示するプレースホルダ文字列。</param>
	public SearchConditionRowViewModel(bool isPending, BindableReactiveProperty<bool> hasSearchConditionsToSave, string emptyPlaceholderText) {
		this.IsPending = isPending;
		this.HasSearchConditionsToSave = hasSearchConditionsToSave;
		this.IsFirst = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.IsNotFirst = this.IsFirst.Select(x => !x).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);

		var defaultPlaceholder = emptyPlaceholderText ?? string.Empty;
		this.PlaceholderText = new BindableReactiveProperty<string>(defaultPlaceholder).AddTo(this.CompositeDisposable);
		void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) {
			this.PlaceholderText.Value = this.Items.Count == 0 ? defaultPlaceholder : string.Empty;
		}
		this.Items.CollectionChanged += OnItemsChanged;
		Disposable.Create(() => this.Items.CollectionChanged -= OnItemsChanged).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 行に表示する検索条件を取得します。検索欄のトークン入力がこのコレクションへ直接候補を追加することがあります。
	/// </summary>
	public ObservableCollection<SearchConditionViewModel> Items {
		get;
	} = [];

	/// <summary>
	/// 「＋ OR」で追加したばかりで、まだ検索条件に反映していない行かどうかを取得または設定します。
	/// </summary>
	public bool IsPending {
		get;
		set;
	}

	/// <summary>
	/// 先頭の行かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsFirst {
		get;
	}

	/// <summary>
	/// 先頭以外の行（行削除ボタンを表示する OR 追加行）かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsNotFirst {
		get;
	}

	/// <summary>
	/// スマートアルバムとして保存できる検索条件があるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasSearchConditionsToSave {
		get;
	}

	/// <summary>
	/// 検索欄に表示するプレースホルダ文字列を取得します。トークンが 1 件以上あるときは空文字列になります。
	/// </summary>
	public BindableReactiveProperty<string> PlaceholderText {
		get;
	}
}