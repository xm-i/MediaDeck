using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// グルーピング表示時に右端へグループ一覧を表示し、クリックで該当グループへジャンプするためのペイン。
/// 閉じているときは表示せず、代わりにビューアー右上に浮かせたジャンプボタン（<see cref="GroupJumpFloatingButton"/>）を使う。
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
	protected override void OnViewModelChanged(ViewerPaneViewModelBase? oldViewModel, ViewerPaneViewModelBase? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// パネルが開いたときに、現在位置のグループが一覧に見えるようにします。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(ViewerPaneViewModelBase? viewModel) {
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			return;
		}

		this._viewModelDisposable.Disposable = viewModel.IsGroupJumpPaneOpen
			.Skip(1)
			.Where(isOpen => isOpen)
			// パネルの列幅が決まってからスクロールさせるため、次のフレームに回す
			.Subscribe(_ => this.DispatcherQueue.TryEnqueue(this.GroupList.BringActiveGroupIntoView));
	}

	/// <summary>
	/// 一覧でクリックされたグループへのジャンプを要求します。
	/// </summary>
	private void GroupList_GroupClicked(object? sender, MediaItemGroupViewModel group) {
		this.ViewModel?.RequestGroupJump(group);
	}
}

/// <summary>
/// <see cref="GroupJumpPane"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="ViewerPaneViewModelBase"/> を提供します。
/// </summary>
public abstract class GroupJumpPaneUserControl : UserControlBase<ViewerPaneViewModelBase>;