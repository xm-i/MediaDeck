using CommunityToolkit.WinUI;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Controls;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// メディア一覧のリスト表示ビュー。
///
/// このクラスは以下の責務を持つ:
/// 1) ListView本体の横スクロール量をヘッダーに同期する
/// 2) ヘッダー境界ドラッグによるカラム幅変更を ViewModel に反映する
/// 3) ヘッダー右クリックで列表示ON/OFFメニューを表示する
///
/// カラム状態の永続化は ViewModel 側 (TabStateModel.ViewerState) で実施する。
/// </summary>
public sealed partial class ListViewer {
	private readonly SerialDisposable _viewModelDisposable = new();
	private readonly PointerEventHandler _pointerWheelHandler;
	private bool _isWheelHandlerAttached;
	private readonly GroupJumpPaneController _groupJumpController;
	private ItemsStackPanel? _itemsStackPanel;

	/// <summary>
	/// ListView テンプレートから取得した ScrollViewer。
	/// ヘッダーの横スクロール同期およびグループジャンプ追従に使用する。
	/// </summary>
	private ScrollViewer? _bodyScrollViewer;

	public ListViewer() {
		this.InitializeComponent();
		this.RegisterListKeyboardShortcuts(this.List);
		this.RegisterDragOut(this.List);
		this._pointerWheelHandler = new PointerEventHandler(this.HandleListPointerWheelChanged);
		this._groupJumpController = new GroupJumpPaneController(
			this.RootGrid,
			this.GroupJumpColumn,
			this.GroupJumpSplitter,
			this.GroupJumpPane,
			this.List,
			() => this._itemsStackPanel?.FirstVisibleIndex ?? -1);
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <inheritdoc />
	protected override RateFeedbackOverlay? ActiveRateFeedbackOverlay {
		get {
			return this.RateFeedbackView;
		}
	}

	/// <summary>
	/// 初期ロード時にイベント接続および ViewModel の購読を行います。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		// Ctrl+ホイールでサムネイルサイズを変更するため、ポインタホイールを捕捉する。
		// 解除されないまま再びロードされても、二重に登録しないようにする
		if (!this._isWheelHandlerAttached) {
			this.List.AddHandler(PointerWheelChangedEvent, this._pointerWheelHandler, true);
			this._isWheelHandlerAttached = true;
		}

		this.TryAttachBodyScrollViewer();
		this._groupJumpController.Attach();
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// アンロード時にイベント接続および ViewModel の購読を解除します。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		if (this._isWheelHandlerAttached) {
			this.List.RemoveHandler(PointerWheelChangedEvent, this._pointerWheelHandler);
			this._isWheelHandlerAttached = false;
		}
		this.DetachBodyScrollViewer();
		this._itemsStackPanel = null;
		this._groupJumpController.Detach();
		this._viewModelDisposable.Disposable = null;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(ListViewerViewModel? oldViewModel, ListViewerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModel のグルーピング状態を購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(ListViewerViewModel? viewModel) {
		this._groupJumpController.BindViewModel(viewModel);
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			this.List.ItemsSource = null;
			this.GroupedItemsViewSource.Source = null;
			return;
		}

		var disposables = new CompositeDisposable();
		viewModel.MediaContentLibraryViewModel.IsGrouped
			.Subscribe(isGrouped => UpdateGroupedItemsSource(this.List, this.GroupedItemsViewSource, viewModel.MediaContentLibraryViewModel, isGrouped))
			.AddTo(disposables);
		// 戻る・進むで選択を復元したら、そのアイテムが見える位置までスクロールする
		viewModel.MediaContentLibraryViewModel.SelectionRestored
			.Subscribe(item => this.List.ScrollIntoView(item))
			.AddTo(disposables);
		this._viewModelDisposable.Disposable = disposables;
	}

	/// <summary>
	/// パネルがロードされた際の処理。パネル参照を保持し、スクロール位置追従を初期化します。
	/// </summary>
	private void StackPanel_Loaded(object sender, RoutedEventArgs e) {
		this._itemsStackPanel = (ItemsStackPanel)sender;
		this.TryAttachBodyScrollViewer();
		this._groupJumpController.EnqueueViewportSync();
	}

	/// <summary>
	/// リスト内部の <see cref="ScrollViewer"/> を取得し、横スクロール同期およびグループ追従イベントを登録します。
	/// </summary>
	private void TryAttachBodyScrollViewer() {
		if (this._bodyScrollViewer is not null) {
			return;
		}
		this._bodyScrollViewer = this.List.FindDescendant<ScrollViewer>();
		if (this._bodyScrollViewer is { } sv) {
			sv.ViewChanged += this.BodyScrollViewer_ViewChanged;
		}
	}

	/// <summary>
	/// リスト内部の <see cref="ScrollViewer"/> からのイベント購読を解除します。
	/// </summary>
	private void DetachBodyScrollViewer() {
		if (this._bodyScrollViewer is { } sv) {
			sv.ViewChanged -= this.BodyScrollViewer_ViewChanged;
			this._bodyScrollViewer = null;
		}
	}

	/// <summary>
	/// 本文スクロール時にヘッダーの横オフセット同期およびグループジャンプパネルの追従ハイライトを更新します。
	/// </summary>
	private void BodyScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) {
		if (sender is ScrollViewer sv) {
			this.HeaderScrollViewer.ChangeView(sv.HorizontalOffset, null, null, true);
		}
		this._groupJumpController.OnViewerScrollChanged();
	}

	/// <summary>
	/// ヘッダー境界ドラッグ時にカラム幅を更新する。
	/// </summary>
	private void HeaderResizer_DragDelta(object sender, DragDeltaEventArgs e) {
		if (sender is FrameworkElement { Tag: ListViewerColumn column }) {
			var newWidth = Math.Max(column.MinWidth, column.Width.Value + e.HorizontalChange);
			column.Width.Value = newWidth;
		}
	}

	/// <summary>
	/// リサイズ境界にマウスが入った際、左右リサイズカーソルを表示する。
	/// </summary>
	private void HeaderResizer_PointerEntered(object sender, PointerRoutedEventArgs e) {
		this.ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
	}

	/// <summary>
	/// リサイズ境界からマウスが出た際、カーソル表示を元に戻す。
	/// </summary>
	private void HeaderResizer_PointerExited(object sender, PointerRoutedEventArgs e) {
		this.ProtectedCursor = null;
	}

	/// <summary>
	/// ヘッダー右クリックで列表示ON/OFFメニューを表示する。
	/// </summary>
	private void HeaderGrid_RightTapped(object sender, RightTappedRoutedEventArgs e) {
		if (this.ViewModel is not { } listVm) {
			return;
		}
		if (sender is not FrameworkElement element) {
			return;
		}
		var flyout = new MenuFlyout();
		foreach (var column in listVm.AllColumns) {
			if (!column.CanHide) {
				continue;
			}
			var capturedId = column.Id;
			var item = new ToggleMenuFlyoutItem {
				Text = string.IsNullOrEmpty(column.Header) ? capturedId : column.Header,
				IsChecked = column.IsVisible.Value,
			};
			item.Click += (_, _) => listVm.ToggleColumnVisibility(capturedId);
			flyout.Items.Add(item);
		}
		if (flyout.Items.Count > 0) {
			flyout.ShowAt(element, e.GetPosition(element));
			e.Handled = true;
		}
	}
}