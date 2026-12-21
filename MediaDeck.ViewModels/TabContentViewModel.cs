using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.GroupPanes;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Panes.SortPanes;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels;

/// <summary>
/// 1つのタブのコンテンツ本体に対応するViewModel。
/// 初回アクティブ化時にタブ固有のDIスコープから解決される。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TabContentViewModel : ViewModelBase {
	/// <summary>
	/// このタブの状態モデルを取得します。
	/// </summary>
	public TabStateModel TabState {
		get;
	}

	/// <summary>
	/// ビューアーセレクターViewModelを取得します。
	/// </summary>
	public ViewerSelectorViewModel ViewerSelectorViewModel {
		get;
	}

	/// <summary>
	/// フィルターセレクターViewModelを取得します。
	/// </summary>
	public FilterSelectorViewModel FilterSelectorViewModel {
		get;
	}

	/// <summary>
	/// ソートセレクターViewModelを取得します。
	/// </summary>
	public SortSelectorViewModel SortSelectorViewModel {
		get;
	}

	/// <summary>
	/// グルーピングセレクターViewModelを取得します。
	/// </summary>
	public GroupSelectorViewModel GroupSelectorViewModel {
		get;
	}

	/// <summary>
	/// 詳細セレクターViewModelを取得します。
	/// </summary>
	public DetailSelectorViewModel DetailSelectorViewModel {
		get;
	}

	/// <summary>
	/// リポジトリセレクターViewModelを取得します。
	/// </summary>
	public RepositorySelectorViewModel RepositorySelectorViewModel {
		get;
	}

	/// <summary>
	/// ステータスバーViewModelを取得します。
	/// </summary>
	public StatusBarViewModel StatusBarViewModel {
		get;
	}

	/// <summary>
	/// 左ペインの幅を取得します。
	/// </summary>
	public BindableReactiveProperty<double> LeftPaneWidth {
		get;
	}

	/// <summary>
	/// 右ペインの幅を取得します。
	/// </summary>
	public BindableReactiveProperty<double> RightPaneWidth {
		get;
	}

	/// <summary>
	/// リポジトリペインの高さを取得します。
	/// </summary>
	public BindableReactiveProperty<double> RepositoryPaneHeight {
		get;
	}

	/// <summary>
	/// 並べ替えを結果上部のツールバーに表示するかどうか（false の場合は左ペイン）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowSortInToolbar {
		get;
	}

	/// <summary>
	/// グループを結果上部のツールバーに表示するかどうか（false の場合は左ペイン）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowGroupInToolbar {
		get;
	}

	/// <summary>
	/// フィルターを結果上部のツールバーに表示するかどうか（false の場合は左ペイン）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowFilterInToolbar {
		get;
	}

	/// <summary>
	/// <see cref="TabContentViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="viewerSelectorViewModel">ビューアーセレクターViewModel。</param>
	/// <param name="filterSelectorViewModel">フィルターセレクターViewModel。</param>
	/// <param name="sortSelectorViewModel">ソートセレクターViewModel。</param>
	/// <param name="groupSelectorViewModel">グルーピングセレクターViewModel。</param>
	/// <param name="detailSelectorViewModel">詳細セレクターViewModel。</param>
	/// <param name="repositorySelectorViewModel">リポジトリセレクターViewModel。</param>
	/// <param name="statusBarViewModel">ステータスバーViewModel。</param>
	/// <param name="uiConfig">UI設定モデル。</param>
	public TabContentViewModel(
		TabStateModel tabState,
		ViewerSelectorViewModel viewerSelectorViewModel,
		FilterSelectorViewModel filterSelectorViewModel,
		SortSelectorViewModel sortSelectorViewModel,
		GroupSelectorViewModel groupSelectorViewModel,
		DetailSelectorViewModel detailSelectorViewModel,
		RepositorySelectorViewModel repositorySelectorViewModel,
		StatusBarViewModel statusBarViewModel,
		UiConfigModel uiConfig) {
		this.TabState = tabState;

		this.ShowSortInToolbar = uiConfig.ShowSortInToolbar.ToBindableReactiveProperty(uiConfig.ShowSortInToolbar.Value).AddTo(this.CompositeDisposable);
		this.ShowGroupInToolbar = uiConfig.ShowGroupInToolbar.ToBindableReactiveProperty(uiConfig.ShowGroupInToolbar.Value).AddTo(this.CompositeDisposable);
		this.ShowFilterInToolbar = uiConfig.ShowFilterInToolbar.ToBindableReactiveProperty(uiConfig.ShowFilterInToolbar.Value).AddTo(this.CompositeDisposable);

		this.LeftPaneWidth = this.TabState.LeftPaneWidth.ToTwoWayBindableReactiveProperty(this.TabState.LeftPaneWidth.Value, this.CompositeDisposable);
		this.RightPaneWidth = this.TabState.RightPaneWidth.ToTwoWayBindableReactiveProperty(this.TabState.RightPaneWidth.Value, this.CompositeDisposable);
		this.RepositoryPaneHeight = this.TabState.RepositoryPaneHeight.ToTwoWayBindableReactiveProperty(this.TabState.RepositoryPaneHeight.Value, this.CompositeDisposable);

		this.ViewerSelectorViewModel = viewerSelectorViewModel;
		this.FilterSelectorViewModel = filterSelectorViewModel;
		this.SortSelectorViewModel = sortSelectorViewModel;
		this.GroupSelectorViewModel = groupSelectorViewModel;
		this.DetailSelectorViewModel = detailSelectorViewModel;
		this.RepositorySelectorViewModel = repositorySelectorViewModel;
		this.StatusBarViewModel = statusBarViewModel.AddTo(this.CompositeDisposable);

		this.ViewerSelectorViewModel.MediaContentLibraryViewModel.SelectedFiles.Subscribe(x => {
			this.DetailSelectorViewModel.TargetFiles.Value = x.Select(v => v.FileModel).ToArray();
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターを左ペインに置くときの、それらの領域の最小の高さ。
	/// </summary>
	public const double SortFilterPaneMinHeight = 280;

	/// <summary>
	/// メディアライブラリのデータを再読み込みします。
	/// </summary>
	public virtual void Reload() {
		this.ViewerSelectorViewModel.MediaContentLibraryViewModel.Reload();
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターのうち、左ペインに置くものがあるかどうかを返します。
	/// </summary>
	/// <param name="sortInToolbar">並べ替えをツールバーに置くかどうか。</param>
	/// <param name="groupInToolbar">グループをツールバーに置くかどうか。</param>
	/// <param name="filterInToolbar">フィルターをツールバーに置くかどうか。</param>
	/// <returns>左ペインに置くものがある場合は <c>true</c>。</returns>
	public static bool HasLeftPaneItems(bool sortInToolbar, bool groupInToolbar, bool filterInToolbar) {
		return !(sortInToolbar && groupInToolbar && filterInToolbar);
	}

	/// <summary>
	/// コンテナ高さと各制約から、上段リポジトリ領域の最大高さを算出します。
	/// </summary>
	/// <param name="containerHeight">親から割り当てられたコンテナの高さ。</param>
	/// <param name="verticalPadding">ルートグリッドの上下パディング合計。</param>
	/// <param name="splitterHeight">リポジトリ行スプリッターの高さ。</param>
	/// <param name="minRepositoryHeight">リポジトリ領域の最小高さ。</param>
	/// <param name="minSortFilterHeight">下段の並べ替え・グループ・フィルター領域の最小高さ。</param>
	/// <param name="hasLeftPaneItems">左ペインに並べ替え・グループ・フィルターが置かれているかどうか。</param>
	/// <returns>上段リポジトリ領域に設定する最大高さ。コンテナ高さが不正な場合は <see cref="double.PositiveInfinity"/>。</returns>
	public static double CalculateRepositoryPaneMaxHeight(
		double containerHeight,
		double verticalPadding,
		double splitterHeight,
		double minRepositoryHeight,
		double minSortFilterHeight,
		bool hasLeftPaneItems) {
		if (!double.IsFinite(containerHeight) || containerHeight <= 0) {
			return double.PositiveInfinity;
		}
		var safeVerticalPadding = double.IsFinite(verticalPadding) && verticalPadding > 0 ? verticalPadding : 0;
		var safeSplitterHeight = double.IsFinite(splitterHeight) && splitterHeight > 0 ? splitterHeight : 0;
		var safeMinRepositoryHeight = double.IsFinite(minRepositoryHeight) && minRepositoryHeight > 0 ? minRepositoryHeight : 0;
		var safeMinSortFilterHeight = double.IsFinite(minSortFilterHeight) && minSortFilterHeight > 0 ? minSortFilterHeight : 0;

		var availableHeight = containerHeight - safeVerticalPadding;
		if (!hasLeftPaneItems) {
			return Math.Max(safeMinRepositoryHeight, availableHeight);
		}
		return Math.Max(safeMinRepositoryHeight, availableHeight - safeSplitterHeight - safeMinSortFilterHeight);
	}
}