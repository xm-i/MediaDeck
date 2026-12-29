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
	/// 左ペインを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLeftPaneOpen {
		get;
	}

	/// <summary>
	/// 右ペイン（詳細）を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRightPaneOpen {
		get;
	}

	/// <summary>
	/// 左ペインの列の幅を取得します。表示中は保存された幅、隠しているときは 0 になり、
	/// スプリッターで変えた幅は表示中のときだけタブの状態に保存します。
	/// </summary>
	public BindableReactiveProperty<double> LeftPaneColumnWidth {
		get;
	}

	/// <summary>
	/// 右ペインの列の幅を取得します。表示中は保存された幅、隠しているときは 0 になり、
	/// スプリッターで変えた幅は表示中のときだけタブの状態に保存します。
	/// </summary>
	public BindableReactiveProperty<double> RightPaneColumnWidth {
		get;
	}

	/// <summary>
	/// 左ペインの表示・非表示を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleLeftPaneCommand {
		get;
	}

	/// <summary>
	/// 右ペインの表示・非表示を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleRightPaneCommand {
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

		this.IsLeftPaneOpen = this.TabState.IsLeftPaneOpen.ToTwoWayBindableReactiveProperty(this.TabState.IsLeftPaneOpen.Value, this.CompositeDisposable);
		this.IsRightPaneOpen = this.TabState.IsRightPaneOpen.ToTwoWayBindableReactiveProperty(this.TabState.IsRightPaneOpen.Value, this.CompositeDisposable);
		this.LeftPaneColumnWidth = CreatePaneColumnWidth(this.TabState.LeftPaneWidth, this.TabState.IsLeftPaneOpen, this.CompositeDisposable);
		this.RightPaneColumnWidth = CreatePaneColumnWidth(this.TabState.RightPaneWidth, this.TabState.IsRightPaneOpen, this.CompositeDisposable);
		this.ToggleLeftPaneCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleLeftPaneCommand.Subscribe(_ => this.IsLeftPaneOpen.Value = !this.IsLeftPaneOpen.Value).AddTo(this.CompositeDisposable);
		this.ToggleRightPaneCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleRightPaneCommand.Subscribe(_ => this.IsRightPaneOpen.Value = !this.IsRightPaneOpen.Value).AddTo(this.CompositeDisposable);
		this.RepositoryPaneHeight = this.TabState.RepositoryPaneHeight.ToTwoWayBindableReactiveProperty(this.TabState.RepositoryPaneHeight.Value, this.CompositeDisposable);

		this.ViewerSelectorViewModel = viewerSelectorViewModel;
		this.FilterSelectorViewModel = filterSelectorViewModel;
		this.SortSelectorViewModel = sortSelectorViewModel;
		this.GroupSelectorViewModel = groupSelectorViewModel;
		this.DetailSelectorViewModel = detailSelectorViewModel;
		this.RepositorySelectorViewModel = repositorySelectorViewModel;
		this.StatusBarViewModel = statusBarViewModel.AddTo(this.CompositeDisposable);

		// 画像を並べて比較している間は、選択中のファイルの代わりに、比較画面で対象にしている画像だけを詳細ペインに出す
		var comparisonTarget = this.ViewerSelectorViewModel.Comparison.ActiveItem
			.Select(x => x is null ? null : new[] { x.Item });
		this.ViewerSelectorViewModel.MediaContentLibraryViewModel.SelectedFiles
			.CombineLatest(comparisonTarget, (selected, target) => target ?? selected)
			.DistinctUntilChanged()
			.Subscribe(x => {
				this.DetailSelectorViewModel.TargetFiles.Value = x.Select(v => v.FileModel).ToArray();
			}).AddTo(this.CompositeDisposable);

		// 複数選択時は個別ファイルの Changed を購読しないため、まとまり単位の更新完了後に 1 回だけ再計算する
		this.ViewerSelectorViewModel.MediaContentLibraryViewModel.BatchUpdated
			.Subscribe(_ => {
				if (this.DetailSelectorViewModel.TargetFiles.Value is { Length: > 1 }) {
					this.DetailSelectorViewModel.Refresh();
				}
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターを左ペインに置くときの、それらの領域の最小の高さ。
	/// </summary>
	public const double SortFilterPaneMinHeight = 280;

	/// <summary>
	/// 左右のペインを表示するときの列の最小幅。
	/// </summary>
	public const double PaneMinWidth = 100;

	/// <summary>
	/// ペインの表示状態に応じた列の最小幅を返します（隠しているときは 0）。
	/// </summary>
	/// <param name="isOpen">ペインを表示するかどうか。</param>
	/// <returns>列に設定する最小幅。</returns>
	public static double GetPaneMinWidth(bool isOpen) {
		return isOpen ? PaneMinWidth : 0;
	}

	/// <summary>
	/// ペインの列の幅を、保存された幅と表示状態から作ります。
	/// 隠しているときは 0 にし、列の幅の変更（スプリッター操作）は表示中かつ正の値のときだけ保存された幅へ書き戻します。
	/// </summary>
	/// <param name="paneWidth">タブの状態に保存するペインの幅。</param>
	/// <param name="isOpen">ペインを表示するかどうか。</param>
	/// <param name="disposables">作成したプロパティと購読を登録する <see cref="CompositeDisposable"/>。</param>
	/// <returns>列の幅に双方向でバインドするプロパティ。</returns>
	public static BindableReactiveProperty<double> CreatePaneColumnWidth(ReactiveProperty<double> paneWidth, ReactiveProperty<bool> isOpen, CompositeDisposable disposables) {
		var columnWidth = new BindableReactiveProperty<double>(isOpen.Value ? paneWidth.Value : 0).AddTo(disposables);
		isOpen.CombineLatest(paneWidth, (open, width) => open ? width : 0)
			.Subscribe(width => columnWidth.Value = width)
			.AddTo(disposables);
		columnWidth
			.Where(width => isOpen.Value && width > 0 && double.IsFinite(width))
			.Subscribe(width => paneWidth.Value = width)
			.AddTo(disposables);
		return columnWidth;
	}

	/// <summary>
	/// メディアライブラリのデータを再読み込みします。
	/// </summary>
	public virtual void Reload() {
		this.ViewerSelectorViewModel.MediaContentLibraryViewModel.Reload();
	}

	/// <summary>
	/// まだ保存していない入力（説明文とカスタムプロパティ）の保存を始めます。
	/// </summary>
	public void SavePendingEdits() {
		this.DetailSelectorViewModel.PropertiesViewModel.CommitEdits();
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