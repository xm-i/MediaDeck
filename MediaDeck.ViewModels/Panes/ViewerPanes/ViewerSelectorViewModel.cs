using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.FilterPanes;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

[Inject(InjectServiceLifetime.Scoped)]
public class ViewerSelectorViewModel : ViewModelBase {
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
		this.IsEmptyResult = mediaContentLibraryViewModel.TotalCount
			.Select(total => total == 0)
			.ToBindableReactiveProperty(mediaContentLibraryViewModel.TotalCount.Value == 0)
			.AddTo(this.CompositeDisposable);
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

		// ビューア以外（地図の「この範囲を一覧で見る」など）から表示するビューアが切り替えられたときに追従する
		tabState.ViewerState.ActiveViewer
			.Subscribe(viewerType => {
				if (this.SelectedViewerPane.Value?.ViewerType == viewerType) {
					return;
				}
				if (this.ViewerPaneViewModels.FirstOrDefault(x => x.ViewerType == viewerType) is { } pane) {
					this.SelectedViewerPane.Value = pane;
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
	/// フィルターセレクターの ViewModel を取得します（検索結果が 0 件のときにフィルターを解除するために使う）。
	/// </summary>
	public FilterSelectorViewModel FilterSelectorViewModel {
		get;
	}

	/// <summary>
	/// 検索が完了し、結果が 0 件であるかどうかを取得します（検索中は false）。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmptyResult {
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