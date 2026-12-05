using System.Collections.Specialized;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// グルーピング表示時に右端へグループ一覧を表示し、クリックで該当グループへジャンプするためのペイン。
/// </summary>
public sealed partial class GroupJumpPane {
	private readonly SerialDisposable _viewModelDisposable = new();

	/// <summary>
	/// <see cref="GroupJumpPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupJumpPane() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// ユーザーが一覧のグループ項目をクリックし、対象グループへのジャンプを要求した際に発生します。
	/// </summary>
	public event EventHandler<MediaItemGroupViewModel>? GroupJumpRequested;

	/// <summary>
	/// コントロールがロードされた際の処理。ViewModel の購読を開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。購読を解除してリソースを解放します。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		this._viewModelDisposable.Disposable = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(ViewerPaneViewModelBase? oldViewModel, ViewerPaneViewModelBase? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModel のアクティブグループ変更・開閉状態・グループコレクションリセットを購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(ViewerPaneViewModelBase? viewModel) {
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			return;
		}

		var disposables = new CompositeDisposable();
		var libraryVm = viewModel.MediaContentLibraryViewModel;

		libraryVm.ActiveGroup
			.Subscribe(group => this.SyncSelectedGroup(group, scrollIntoView: true))
			.AddTo(disposables);

		viewModel.IsGroupJumpPaneOpen
			.Skip(1)
			.Where(isOpen => isOpen)
			.Subscribe(_ => this.SyncSelectedGroup(libraryVm.ActiveGroup.Value, scrollIntoView: true))
			.AddTo(disposables);

		void OnGroupedFilesCollectionChanged(object? _, NotifyCollectionChangedEventArgs e) {
			if (e.Action == NotifyCollectionChangedAction.Reset) {
				this.SyncSelectedGroup(libraryVm.ActiveGroup.Value, scrollIntoView: false);
			}
		}

		libraryVm.GroupedFiles.CollectionChanged += OnGroupedFilesCollectionChanged;
		Disposable.Create(() => libraryVm.GroupedFiles.CollectionChanged -= OnGroupedFilesCollectionChanged)
			.AddTo(disposables);

		this._viewModelDisposable.Disposable = disposables;
	}

	/// <summary>
	/// 一覧の選択状態およびスクロール位置を現在のアクティブグループへ同期します。
	/// </summary>
	/// <param name="group">選択対象とするグループ ViewModel。</param>
	/// <param name="scrollIntoView">選択項目が表示領域に入るようスクロールする場合は <c>true</c>。</param>
	private void SyncSelectedGroup(MediaItemGroupViewModel? group, bool scrollIntoView) {
		if (!ReferenceEquals(this.GroupListView.SelectedItem, group)) {
			this.GroupListView.SelectedItem = group;
		}
		if (scrollIntoView && group is not null && this.ViewModel?.IsGroupJumpPaneOpen.Value == true) {
			if (this.GroupListView.ContainerFromItem(group) is FrameworkElement container) {
				container.StartBringIntoView();
			} else {
				this.GroupListView.DispatcherQueue.TryEnqueue(() => {
					if (this.IsLoaded &&
						this.ViewModel?.IsGroupJumpPaneOpen.Value == true &&
						ReferenceEquals(this.ViewModel.MediaContentLibraryViewModel.ActiveGroup.Value, group) &&
						this.GroupListView.ContainerFromItem(group) is FrameworkElement delayedContainer) {
						delayedContainer.StartBringIntoView();
					}
				});
			}
		}
	}

	/// <summary>
	/// グループ項目クリック時にジャンプ要求イベントを発火します。
	/// </summary>
	private void GroupListView_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is MediaItemGroupViewModel group) {
			this.GroupJumpRequested?.Invoke(this, group);
		}
	}
}

/// <summary>
/// <see cref="GroupJumpPane"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="ViewerPaneViewModelBase"/> を提供します。
/// </summary>
public abstract class GroupJumpPaneUserControl : UserControlBase<ViewerPaneViewModelBase>;