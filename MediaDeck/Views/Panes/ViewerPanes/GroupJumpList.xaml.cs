using System.Collections.Specialized;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// グループの一覧をページ内目次のように表示し、現在位置のグループを選択状態で示すリスト。
/// 右側のグループ一覧パネルと、ビューアー右上のジャンプボタンのドロップダウンで共用します。
/// </summary>
public sealed partial class GroupJumpList {
	private readonly SerialDisposable _viewModelDisposable = new();

	/// <summary>
	/// <see cref="GroupJumpList"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupJumpList() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// ユーザーが一覧のグループをクリックしたときに発生します。
	/// </summary>
	public event EventHandler<MediaItemGroupViewModel>? GroupClicked;

	/// <summary>
	/// 現在位置のグループを選択し、一覧の表示範囲に入るようスクロールします。
	/// </summary>
	public void BringActiveGroupIntoView() {
		this.SyncSelectedGroup(this.ViewModel?.ActiveGroup.Value, scrollIntoView: true);
	}

	/// <summary>
	/// コントロールがロードされた際の処理。ViewModel の購読を開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。購読を解除します。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this._viewModelDisposable.Disposable = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(MediaContentLibraryViewModel? oldViewModel, MediaContentLibraryViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// 現在位置のグループの変更と、グループ一覧の作り直しを購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(MediaContentLibraryViewModel? viewModel) {
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			return;
		}

		var disposables = new CompositeDisposable();

		viewModel.ActiveGroup
			.Subscribe(group => this.SyncSelectedGroup(group, scrollIntoView: true))
			.AddTo(disposables);

		void OnGroupedFilesCollectionChanged(object? _, NotifyCollectionChangedEventArgs e) {
			if (e.Action == NotifyCollectionChangedAction.Reset) {
				this.SyncSelectedGroup(viewModel.ActiveGroup.Value, scrollIntoView: false);
			}
		}

		viewModel.GroupedFiles.CollectionChanged += OnGroupedFilesCollectionChanged;
		Disposable.Create(() => viewModel.GroupedFiles.CollectionChanged -= OnGroupedFilesCollectionChanged)
			.AddTo(disposables);

		this._viewModelDisposable.Disposable = disposables;
	}

	/// <summary>
	/// 一覧の選択状態およびスクロール位置を現在位置のグループへ同期します。
	/// </summary>
	/// <param name="group">選択するグループ。</param>
	/// <param name="scrollIntoView">選択したグループが表示範囲に入るようスクロールする場合は <c>true</c>。</param>
	private void SyncSelectedGroup(MediaItemGroupViewModel? group, bool scrollIntoView) {
		if (!ReferenceEquals(this.GroupListView.SelectedItem, group)) {
			this.GroupListView.SelectedItem = group;
		}
		if (!scrollIntoView || group is null || !this.IsShown()) {
			return;
		}
		if (this.GroupListView.ContainerFromItem(group) is FrameworkElement container) {
			container.StartBringIntoView();
			return;
		}
		// 仮想化でまだコンテナーが無いときは、一覧側でスクロールしてから次のフレームで位置を合わせる
		this.GroupListView.ScrollIntoView(group);
		this.GroupListView.DispatcherQueue.TryEnqueue(() => {
			if (this.IsShown() &&
				ReferenceEquals(this.ViewModel?.ActiveGroup.Value, group) &&
				this.GroupListView.ContainerFromItem(group) is FrameworkElement delayedContainer) {
				delayedContainer.StartBringIntoView();
			}
		});
	}

	/// <summary>
	/// 一覧がスクロールできる状態かどうかを取得します（開いていないドロップダウンの中ではロードされていない）。
	/// </summary>
	/// <returns>ロード済みで表示されている場合は <c>true</c>。</returns>
	private bool IsShown() {
		return this.IsLoaded && this.Visibility == Visibility.Visible;
	}

	/// <summary>
	/// グループのクリックを <see cref="GroupClicked"/> として通知します。
	/// </summary>
	private void GroupListView_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is MediaItemGroupViewModel group) {
			this.GroupClicked?.Invoke(this, group);
		}
	}
}

/// <summary>
/// <see cref="GroupJumpList"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="MediaContentLibraryViewModel"/> を提供します。
/// </summary>
public abstract class GroupJumpListUserControl : UserControlBase<MediaContentLibraryViewModel>;