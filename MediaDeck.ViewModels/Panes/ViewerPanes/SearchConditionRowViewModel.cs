using System.Collections.ObjectModel;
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
	public SearchConditionRowViewModel(bool isPending) {
		this.IsPending = isPending;
		this.IsFirst = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.IsNotFirst = this.IsFirst.Select(x => !x).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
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
	/// 先頭以外の行（前に「または」を表示する行）かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsNotFirst {
		get;
	}
}