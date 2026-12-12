using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.FilterPanes;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

[Inject(InjectServiceLifetime.Scoped)]
public class ViewerSelectorViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="ViewerSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件管理ViewModel。</param>
	/// <param name="filterSelectorViewModel">フィルターセレクターViewModel。</param>
	/// <param name="wrapViewerViewModel">サムネイル表示ViewModel。</param>
	/// <param name="listViewerViewModel">リスト表示ViewModel。</param>
	/// <param name="detailViewerViewModel">詳細表示ViewModel。</param>
	/// <param name="mapViewerViewModel">地図表示ViewModel。</param>
	public ViewerSelectorViewModel(
		TabStateModel tabState,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		FilterSelectorViewModel filterSelectorViewModel,
		WrapViewerViewModel wrapViewerViewModel,
		ListViewerViewModel listViewerViewModel,
		DetailViewerViewModel detailViewerViewModel,
		MapViewerViewModel mapViewerViewModel) {
		this.MediaContentLibraryViewModel = mediaContentLibraryViewModel;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this.FilterSelectorViewModel = filterSelectorViewModel;
		this.ViewerPaneViewModels = [
			wrapViewerViewModel,
			listViewerViewModel,
			detailViewerViewModel,
			mapViewerViewModel
		];
		this.WrapViewerViewModel = wrapViewerViewModel.AddTo(this.CompositeDisposable);
		this.ListViewerViewModel = listViewerViewModel.AddTo(this.CompositeDisposable);
		this.DetailViewerViewModel = detailViewerViewModel.AddTo(this.CompositeDisposable);
		this.MapViewerViewModel = mapViewerViewModel.AddTo(this.CompositeDisposable);

		var initialViewer = this.ViewerPaneViewModels.FirstOrDefault(x => x.ViewerType == tabState.ViewerState.ActiveViewer.Value) ?? wrapViewerViewModel;
		this.SelectedViewerPane.Value = initialViewer;
		initialViewer.IsSelected.Value = true;

		this.ItemSize = tabState.ViewerState.ItemSize.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ItemSize.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);

		this.ShowOverlay = tabState.ViewerState.ShowOverlay.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowOverlay.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this.ShowInfo = tabState.ViewerState.ShowInfo.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowInfo.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);

		this.SelectedViewerPane.Pairwise()
			.Subscribe(x => {
				x.Previous?.IsSelected.Value = false;
				x.Current?.IsSelected.Value = true;
				if (x.Current is not null) {
					tabState.ViewerState.ActiveViewer.Value = x.Current.ViewerType;
				}
			})
			.AddTo(this.CompositeDisposable);

	}

	public MediaContentLibraryViewModel MediaContentLibraryViewModel {
		get;
	}

	public SearchConditionManagerViewModel SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// フィルターセレクターViewModelを取得します。検索結果が空のときに、適用中のフィルターを解除するために使用します。
	/// </summary>
	public FilterSelectorViewModel FilterSelectorViewModel {
		get;
	}

	public BindableReactiveProperty<ViewerPaneViewModelBase> SelectedViewerPane {
		get;
	} = new();

	public ViewerPaneViewModelBase[] ViewerPaneViewModels {
		get;
	}

	public WrapViewerViewModel WrapViewerViewModel {
		get;
	}

	public ListViewerViewModel ListViewerViewModel {
		get;
	}

	public DetailViewerViewModel DetailViewerViewModel {
		get;
	}

	public MapViewerViewModel MapViewerViewModel {
		get;
	}

	public BindableReactiveProperty<int> ItemSize {
		get;
	} = new(150);

	public BindableReactiveProperty<bool> ShowOverlay {
		get;
	}

	public BindableReactiveProperty<bool> ShowInfo {
		get;
	}

}