using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.ImageComparison;
using MediaDeck.ViewModels.Panes.FilterPanes;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

[Inject(InjectServiceLifetime.Scoped)]
public class ViewerSelectorViewModel : ViewModelBase {
	/// <summary>短時間の検索でのちらつきを防ぐための表示遅延</summary>
	private static readonly TimeSpan SearchIndicatorDelay = TimeSpan.FromMilliseconds(250);

	private readonly UiConfigModel _uiConfig;
	private readonly ObservableList<ViewerPaneViewModelBase> _visibleViewerPanes = [];

	/// <summary>
	/// <see cref="ViewerSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="filterSelectorViewModel">フィルターセレクター ViewModel。</param>
	/// <param name="wrapViewerViewModel">グリッドの ViewModel。</param>
	/// <param name="listViewerViewModel">リストの ViewModel。</param>
	/// <param name="detailViewerViewModel">詳細の ViewModel。</param>
	/// <param name="mapViewerViewModel">地図の ViewModel。</param>
	/// <param name="calendarViewerViewModel">カレンダーの ViewModel。</param>
	/// <param name="comparison">画像を並べて比較する画面の ViewModel。</param>
	/// <param name="internalViewer">内部ビューアの ViewModel。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	public ViewerSelectorViewModel(
		TabStateModel tabState,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		FilterSelectorViewModel filterSelectorViewModel,
		WrapViewerViewModel wrapViewerViewModel,
		ListViewerViewModel listViewerViewModel,
		DetailViewerViewModel detailViewerViewModel,
		MapViewerViewModel mapViewerViewModel,
		CalendarViewerViewModel calendarViewerViewModel,
		ImageComparisonViewModel comparison,
		InternalViewerViewModel internalViewer,
		UiConfigModel uiConfig) {
		this._uiConfig = uiConfig;
		this.MediaContentLibraryViewModel = mediaContentLibraryViewModel;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this.FilterSelectorViewModel = filterSelectorViewModel;
		this.IsEmptyResult = mediaContentLibraryViewModel.TotalCount
			.Select(total => total == 0)
			.ToBindableReactiveProperty(mediaContentLibraryViewModel.TotalCount.Value == 0)
			.AddTo(this.CompositeDisposable);
		this.IsSearchIndicatorVisible = mediaContentLibraryViewModel.IsSearching
			.Select(searching => searching
				? Observable.Timer(SearchIndicatorDelay).Select(_ => true)
				: Observable.Return(false))
			.Switch()
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsSearchingWithoutResults = this.IsSearchIndicatorVisible
			.CombineLatest(mediaContentLibraryViewModel.LoadedCount, (visible, loaded) => visible && loaded == 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ViewerPaneViewModels = [
			wrapViewerViewModel,
			listViewerViewModel,
			detailViewerViewModel,
			mapViewerViewModel,
			calendarViewerViewModel
		];
		this.WrapViewerViewModel = wrapViewerViewModel.AddTo(this.CompositeDisposable);
		this.ListViewerViewModel = listViewerViewModel.AddTo(this.CompositeDisposable);
		this.DetailViewerViewModel = detailViewerViewModel.AddTo(this.CompositeDisposable);
		this.MapViewerViewModel = mapViewerViewModel.AddTo(this.CompositeDisposable);
		this.CalendarViewerViewModel = calendarViewerViewModel.AddTo(this.CompositeDisposable);

		// 隠しているビューが選ばれたまま保存されているタブは、一覧のビューで開く
		if (!this.ViewerPaneViewModels.Any(x => x.ViewerType == tabState.ViewerState.ActiveViewer.Value && uiConfig.IsViewerVisible(x.ViewerType))) {
			tabState.ViewerState.ActiveViewer.Value = uiConfig.GetFileListViewer();
		}
		var initialViewer = this.ViewerPaneViewModels.First(x => x.ViewerType == tabState.ViewerState.ActiveViewer.Value);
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

		this.Comparison = comparison.AddTo(this.CompositeDisposable);
		this.SubscribeComparison();
		this.InternalViewer = internalViewer.AddTo(this.CompositeDisposable);
		this.SubscribeInternalViewer();

		this.VisibleViewerPaneViewModels = this._visibleViewerPanes
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.SubscribeViewerVisibility(tabState.ViewerState);
	}

	/// <summary>
	/// 設定で隠したビューを、切り替えボタンから外します。隠したビューを表示しているときは、一覧のビューに切り替えます。
	/// </summary>
	/// <param name="viewerState">ビューの状態モデル。</param>
	private void SubscribeViewerVisibility(ViewerStateModel viewerState) {
		this.AddVisibleViewerPanes();
		Observable.Merge(this.ViewerPaneViewModels.Select(x => this._uiConfig.GetViewerVisibility(x.ViewerType).Skip(1)))
			.Subscribe(_ => {
				// 切り替えボタンの選択が外れないように、切り替え先のボタンを足し、切り替えてから、隠すボタンを外す
				this.AddVisibleViewerPanes();
				if (!this._uiConfig.IsViewerVisible(viewerState.ActiveViewer.Value)) {
					viewerState.ActiveViewer.Value = this._uiConfig.GetFileListViewer();
				}
				foreach (var pane in this._visibleViewerPanes.Where(x => !this._uiConfig.IsViewerVisible(x.ViewerType)).ToArray()) {
					this._visibleViewerPanes.Remove(pane);
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 切り替えボタンにまだ出していないビューのうち、隠していないものを、決まった並び順の位置に加えます。
	/// </summary>
	private void AddVisibleViewerPanes() {
		var index = 0;
		foreach (var pane in this.ViewerPaneViewModels) {
			if (index < this._visibleViewerPanes.Count && ReferenceEquals(this._visibleViewerPanes[index], pane)) {
				index++;
			} else if (this._uiConfig.IsViewerVisible(pane.ViewerType)) {
				this._visibleViewerPanes.Insert(index, pane);
				index++;
			}
		}
	}

	/// <summary>
	/// 切り替えボタンの並びで数えた番号のビューに切り替えます。番号のビューがない場合は何もしません。
	/// </summary>
	/// <param name="number">ビューの番号（1 始まり）。</param>
	/// <returns>番号のビューがある場合は <c>true</c>。</returns>
	public bool SelectViewerByNumber(int number) {
		if (number < 1 || number > this._visibleViewerPanes.Count) {
			return false;
		}
		this.SelectedViewerPane.Value = this._visibleViewerPanes[number - 1];
		return true;
	}

	/// <summary>
	/// 比較画面を、一覧の状態に合わせて閉じます。
	/// </summary>
	private void SubscribeComparison() {
		// 表示するビューアを切り替えたら、切り替えた先が比較画面に隠れたままにならないように閉じる
		this.SelectedViewerPane
			.Skip(1)
			.Subscribe(_ => this.Comparison.End())
			.AddTo(this.CompositeDisposable);
		// 検索し直すと、比較中の画像のモデルと ViewModel も破棄される
		var files = this.MediaContentLibraryViewModel.Files;
		Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (_, e) => h(e),
				h => files.CollectionChanged += h,
				h => files.CollectionChanged -= h)
			.Where(e => e.Action == NotifyCollectionChangedAction.Reset)
			.Subscribe(_ => this.Comparison.End())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 内部ビューアを、一覧のビューや比較画面の切り替えに合わせて閉じます。
	/// </summary>
	private void SubscribeInternalViewer() {
		// 表示するビューアを切り替えたら、切り替えた先が内部ビューアに隠れたままにならないように閉じる
		this.SelectedViewerPane
			.Skip(1)
			.Subscribe(_ => this.InternalViewer.CloseViewer())
			.AddTo(this.CompositeDisposable);
		// 比較中に閲覧履歴などから開いたら、比較を終える
		this.InternalViewer.IsOpen
			.Where(isOpen => isOpen)
			.Subscribe(_ => this.Comparison.End())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 内部ビューアの ViewModel を取得します。開いている間は、一覧の上に重ねて表示します。
	/// </summary>
	public InternalViewerViewModel InternalViewer {
		get;
	}

	/// <summary>
	/// 画像を並べて比較する画面の ViewModel を取得します。比較している間は、一覧の上に重ねて表示します。
	/// </summary>
	public ImageComparisonViewModel Comparison {
		get;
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

	/// <summary>
	/// 検索インジケーター（上部のプログレスバー）を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSearchIndicatorVisible {
		get;
	}

	/// <summary>
	/// 検索中で、かつまだ 1 件も結果が表示されていない状態かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSearchingWithoutResults {
		get;
	}

	public BindableReactiveProperty<ViewerPaneViewModelBase> SelectedViewerPane {
		get;
	} = new();

	/// <summary>
	/// すべてのビューの ViewModel を取得します（設定で隠しているものも含む）。
	/// </summary>
	public ViewerPaneViewModelBase[] ViewerPaneViewModels {
		get;
	}

	/// <summary>
	/// 切り替えボタンに出すビュー（設定で隠していないもの）の ViewModel を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ViewerPaneViewModelBase> VisibleViewerPaneViewModels {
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

	/// <summary>
	/// カレンダービューの ViewModel を取得します。
	/// </summary>
	public CalendarViewerViewModel CalendarViewerViewModel {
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