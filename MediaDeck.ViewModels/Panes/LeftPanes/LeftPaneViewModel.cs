using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.RepositoryPanes;

namespace MediaDeck.ViewModels.Panes.LeftPanes;

/// <summary>
/// 左ペインの配置と、左端のアイコンの列の ViewModel。
/// 上の段には、フォルダ・アルバム・タグ・履歴のうち 1 つを、下の段には、並べ替え・グループ・フィルターのうち選んだものを積みます。
/// </summary>
/// <remarks>
/// どちらの段の状態も、タブごとに保存します（<see cref="TabStateModel"/>）。
/// </remarks>
[Inject(InjectServiceLifetime.Scoped)]
public class LeftPaneViewModel : ViewModelBase {
	private readonly TabStateModel _tabState;

	/// <summary>
	/// <see cref="LeftPaneViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="repositorySelectorViewModel">上の段に表示するリポジトリの ViewModel。</param>
	/// <param name="filterSelectorViewModel">下の段に積むフィルターの ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public LeftPaneViewModel(
		TabStateModel tabState,
		RepositorySelectorViewModel repositorySelectorViewModel,
		FilterSelectorViewModel filterSelectorViewModel,
		IStringProvider stringProvider) {
		this._tabState = tabState;

		var closed = new LeftPaneLayout(false, false, false, false);
		this.Layout = Observable.CombineLatest(
				tabState.IsLeftPaneOpen,
				tabState.IsRepositoryPaneOpen,
				tabState.IsSortPaneOpen,
				tabState.IsGroupPaneOpen,
				tabState.IsFilterPaneOpen,
				(isPaneOpen, isRepositoryOpen, isSortOpen, isGroupOpen, isFilterOpen) =>
					isPaneOpen ? new LeftPaneLayout(isRepositoryOpen, isSortOpen, isGroupOpen, isFilterOpen) : closed)
			.ToBindableReactiveProperty(closed)
			.AddTo(this.CompositeDisposable);
		this.IsOpen = this.Layout.Select(x => x.IsOpen).ToBindableReactiveProperty().AddTo(this.CompositeDisposable);

		var noCount = Observable.Return(0);
		this.Items = [
			.. repositorySelectorViewModel.Repositories.Select(x =>
				this.CreateRepositoryItem(x, repositorySelectorViewModel.SelectedRepositoryPane, stringProvider).AddTo(this.CompositeDisposable)),
			this.CreateConditionItem(stringProvider, "Sort_Header.Text", "\uE8CB", true, x => x.IsSortOpen, tabState.IsSortPaneOpen, noCount).AddTo(this.CompositeDisposable),
			this.CreateConditionItem(stringProvider, "Group_Header.Text", "\uF168", false, x => x.IsGroupOpen, tabState.IsGroupPaneOpen, noCount).AddTo(this.CompositeDisposable),
			this.CreateConditionItem(stringProvider, "Filter_Header.Text", "\uE71C", false, x => x.IsFilterOpen, tabState.IsFilterPaneOpen, filterSelectorViewModel.SelectedCount).AddTo(this.CompositeDisposable)
		];

		this.ToggleCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleCommand.Subscribe(_ => this.TogglePane()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 左ペインに今出しているものを取得します。
	/// </summary>
	public BindableReactiveProperty<LeftPaneLayout> Layout {
		get;
	}

	/// <summary>
	/// 左ペインを表示しているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	}

	/// <summary>
	/// 左端のアイコンの列に並べる項目を、上から順に取得します。
	/// </summary>
	public LeftPaneItemViewModel[] Items {
		get;
	}

	/// <summary>
	/// 左ペイン全体の表示・非表示を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleCommand {
		get;
	}

	/// <summary>
	/// 上の段に開くリポジトリの項目を作ります。
	/// </summary>
	/// <param name="repository">押したときに開くリポジトリ。</param>
	/// <param name="selectedRepository">選択中のリポジトリ。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <returns>アイコンの列に並べる項目。</returns>
	private LeftPaneItemViewModel CreateRepositoryItem(RepositoryViewModelBase repository, Observable<RepositoryViewModelBase> selectedRepository, IStringProvider stringProvider) {
		return new LeftPaneItemViewModel(
			repository.Name,
			repository.IconGlyph,
			false,
			this.Layout.CombineLatest(selectedRepository, (layout, selected) => layout.IsRepositoryOpen && selected == repository),
			Observable.Return(0),
			repository.Name,
			stringProvider.GetString("LeftPane_CloseToolTipFormat", repository.Name),
			() => this.ToggleRepository(repository.RepositoryType));
	}

	/// <summary>
	/// 下の段に積む項目（並べ替え・グループ・フィルター）を作ります。
	/// </summary>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="nameKey">表示名のリソースキー。</param>
	/// <param name="iconGlyph">アイコン（Segoe Fluent Icons のグリフ文字）。</param>
	/// <param name="startsSection">上の項目との間に区切り線を引くかどうか。</param>
	/// <param name="isOpen">左ペインに今出しているものから、この項目を開いているかどうかを返す関数。</param>
	/// <param name="openState">この項目を開いているかどうかの、保存する値。左ペイン全体を隠していても変わりません。</param>
	/// <param name="activeCount">アイコンに重ねて出す、今効いているものの数。</param>
	/// <returns>アイコンの列に並べる項目。</returns>
	private LeftPaneItemViewModel CreateConditionItem(
		IStringProvider stringProvider,
		string nameKey,
		string iconGlyph,
		bool startsSection,
		Func<LeftPaneLayout, bool> isOpen,
		ReactiveProperty<bool> openState,
		Observable<int> activeCount) {
		var name = stringProvider.GetString(nameKey);
		return new LeftPaneItemViewModel(
			name,
			iconGlyph,
			startsSection,
			this.Layout.Select(isOpen),
			activeCount,
			stringProvider.GetString("LeftPane_OpenConditionToolTipFormat", name),
			stringProvider.GetString("LeftPane_CloseToolTipFormat", name),
			() => this.ToggleCondition(isOpen, openState));
	}

	/// <summary>
	/// リポジトリを上の段に開きます。すでに開いているときは、上の段を閉じます。
	/// </summary>
	/// <param name="repositoryType">対象のリポジトリの種別。</param>
	private void ToggleRepository(RepositoryType repositoryType) {
		var layout = this.Layout.Value;
		if (layout.IsRepositoryOpen && this._tabState.ActiveRepository.Value == repositoryType) {
			// 残るものがなければ、左ペインごと隠す
			if (!layout.HasConditions) {
				this._tabState.IsLeftPaneOpen.Value = false;
			}
			this._tabState.IsRepositoryPaneOpen.Value = false;
			return;
		}
		// 閉じる前に開いていたリポジトリが一瞬見えないように、切り替えてから開く
		this._tabState.ActiveRepository.Value = repositoryType;
		this._tabState.IsRepositoryPaneOpen.Value = true;
		this._tabState.IsLeftPaneOpen.Value = true;
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターの 1 つを、下の段に開きます。すでに開いているときは閉じます。
	/// </summary>
	/// <param name="isOpen">左ペインに今出しているものから、対象を開いているかどうかを返す関数。</param>
	/// <param name="openState">対象を開いているかどうかの、保存する値。</param>
	private void ToggleCondition(Func<LeftPaneLayout, bool> isOpen, ReactiveProperty<bool> openState) {
		if (!isOpen(this.Layout.Value)) {
			openState.Value = true;
			this._tabState.IsLeftPaneOpen.Value = true;
			return;
		}
		openState.Value = false;
		// 残るものがなければ、左ペインごと隠す
		if (!this.Layout.Value.IsOpen) {
			this._tabState.IsLeftPaneOpen.Value = false;
		}
	}

	/// <summary>
	/// 左ペイン全体の表示・非表示を切り替えます。隠す前に出していたものがそのまま戻ります。
	/// </summary>
	private void TogglePane() {
		if (this.Layout.Value.IsOpen) {
			this._tabState.IsLeftPaneOpen.Value = false;
			return;
		}
		this._tabState.IsLeftPaneOpen.Value = true;
		// どちらの段にも出すものがないときは、最後に見ていたリポジトリを開く
		if (!this.Layout.Value.IsOpen) {
			this._tabState.IsRepositoryPaneOpen.Value = true;
		}
	}
}