using System.Collections.Specialized;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// <see cref="WrapViewer"/> および <see cref="ListViewer"/> で共有する、グループジャンプパネルのレイアウト制御・
/// 幅同期・スクロール追従・グループ先頭ジャンプを管理するコントローラー。
/// </summary>
internal sealed class GroupJumpPaneController {
	private const double MinPaneWidth = 140;
	private const double MinViewerWidth = 200;
	private const double DefaultSplitterWidth = 4;
	private const long JumpSyncSuppressionMs = 400;

	private readonly Grid _rootGrid;
	private readonly ColumnDefinition _groupJumpColumn;
	private readonly FrameworkElement _groupJumpSplitter;
	private readonly GroupJumpPane _groupJumpPane;
	private readonly ListViewBase _listControl;
	private readonly Func<int> _getFirstVisibleIndex;
	private readonly SerialDisposable _viewModelDisposable = new();

	private ViewerPaneViewModelBase? _viewModel;
	private long _widthPropertyChangedToken;
	private bool _isAttached;
	private bool _isUpdatingColumnWidth;
	private int _lastSyncedFirstVisibleIndex = -1;
	private long _suppressActiveGroupSyncUntilTick;
	private int _jumpRequestVersion;

	/// <summary>
	/// <see cref="GroupJumpPaneController"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="rootGrid">親ビューアーのルート <see cref="Grid"/>。</param>
	/// <param name="groupJumpColumn">グループジャンプパネルを配置する列定義。</param>
	/// <param name="groupJumpSplitter">幅調整用のスプリッター要素。</param>
	/// <param name="groupJumpPane">グループジャンプパネル本体。</param>
	/// <param name="listControl">スクロール対象の <see cref="ListViewBase"/>。</param>
	/// <param name="getFirstVisibleIndex">現在先頭に表示されているアイテムのインデックスを取得するデリゲート。</param>
	public GroupJumpPaneController(
		Grid rootGrid,
		ColumnDefinition groupJumpColumn,
		FrameworkElement groupJumpSplitter,
		GroupJumpPane groupJumpPane,
		ListViewBase listControl,
		Func<int> getFirstVisibleIndex) {
		this._rootGrid = rootGrid;
		this._groupJumpColumn = groupJumpColumn;
		this._groupJumpSplitter = groupJumpSplitter;
		this._groupJumpPane = groupJumpPane;
		this._listControl = listControl;
		this._getFirstVisibleIndex = getFirstVisibleIndex;
	}

	/// <summary>
	/// UI イベントおよび依存関係プロパティ変更通知への購読を開始します。
	/// </summary>
	public void Attach() {
		if (this._isAttached) {
			return;
		}
		this._isAttached = true;
		this._rootGrid.SizeChanged += this.OnRootGridSizeChanged;
		this._widthPropertyChangedToken = this._groupJumpColumn.RegisterPropertyChangedCallback(
			ColumnDefinition.WidthProperty,
			this.OnGroupJumpColumnWidthChanged);
	}

	/// <summary>
	/// すべての UI イベント購読および ViewModel 購読を解除し、内部状態をリセットします。
	/// </summary>
	public void Detach() {
		if (!this._isAttached) {
			return;
		}
		this._isAttached = false;
		this._rootGrid.SizeChanged -= this.OnRootGridSizeChanged;
		this._groupJumpColumn.UnregisterPropertyChangedCallback(
			ColumnDefinition.WidthProperty,
			this._widthPropertyChangedToken);
		this._widthPropertyChangedToken = 0;
		this._viewModelDisposable.Disposable = null;
		this._viewModel = null;
		this._lastSyncedFirstVisibleIndex = -1;
		this._jumpRequestVersion++;
	}

	/// <summary>
	/// 対象の ViewModel を紐づけ、グルーピング状態やパネル設定の変更を購読します。
	/// </summary>
	/// <param name="viewModel">紐づける ViewModel。<c>null</c> の場合は購読を解除してパネルを非表示にします。</param>
	public void BindViewModel(ViewerPaneViewModelBase? viewModel) {
		this._viewModel = viewModel;
		this._lastSyncedFirstVisibleIndex = -1;
		this._jumpRequestVersion++;

		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			this.UpdatePaneLayout();
			return;
		}

		var disposables = new CompositeDisposable();
		var libraryVm = viewModel.MediaContentLibraryViewModel;

		libraryVm.IsGrouped
			.Subscribe(isGrouped => {
				this.UpdatePaneLayout();
				this.ResetScrollSync();
				if (isGrouped) {
					this.EnqueueViewportSync();
				}
			})
			.AddTo(disposables);

		viewModel.IsGroupJumpPaneOpen
			.Subscribe(_ => this.UpdatePaneLayoutKeepingScrollPosition())
			.AddTo(disposables);

		viewModel.GroupJumpPaneWidth
			.Subscribe(_ => this.UpdatePaneLayout())
			.AddTo(disposables);

		// 右側の一覧と右上のジャンプボタンのどちらからの要求もここで受ける
		viewModel.GroupJumpRequested
			.Subscribe(this.JumpToGroup)
			.AddTo(disposables);

		void OnGroupedFilesCollectionChanged(object? _, NotifyCollectionChangedEventArgs e) {
			this._lastSyncedFirstVisibleIndex = -1;
		}

		libraryVm.GroupedFiles.CollectionChanged += OnGroupedFilesCollectionChanged;
		Disposable.Create(() => libraryVm.GroupedFiles.CollectionChanged -= OnGroupedFilesCollectionChanged)
			.AddTo(disposables);

		this._viewModelDisposable.Disposable = disposables;
		this.UpdatePaneLayout();
	}

	/// <summary>
	/// ビューアーのスクロール位置変更時に呼び出し、現在の先頭可視グループを右パネルへ追従させます。
	/// </summary>
	public void OnViewerScrollChanged() {
		if (Environment.TickCount64 < this._suppressActiveGroupSyncUntilTick) {
			return;
		}
		this.SyncActiveGroupFromViewport();
	}

	/// <summary>
	/// レイアウト更新後の次ディスパッチャターンで現在表示領域の先頭グループ同期を予約します。
	/// </summary>
	public void EnqueueViewportSync() {
		this._listControl.DispatcherQueue.TryEnqueue(() => {
			if (!this._isAttached || this._viewModel is null) {
				return;
			}
			if (Environment.TickCount64 < this._suppressActiveGroupSyncUntilTick) {
				return;
			}
			this.SyncActiveGroupFromViewport();
		});
	}

	/// <summary>
	/// 前回同期した可視インデックスのキャッシュをリセットします。
	/// </summary>
	private void ResetScrollSync() {
		this._lastSyncedFirstVisibleIndex = -1;
	}

	/// <summary>
	/// パネルの開閉に合わせて列を更新し、開閉前に先頭に見えていたアイテムの位置へスクロールを戻します。
	/// ビューアーの幅が変わると表示位置がずれる（先頭に戻ることもある）ため、開閉の前後で位置を保つ。
	/// </summary>
	private void UpdatePaneLayoutKeepingScrollPosition() {
		var anchorIndex = this._getFirstVisibleIndex();
		var anchor = anchorIndex >= 0 && anchorIndex < this._listControl.Items.Count
			? this._listControl.Items[anchorIndex]
			: null;

		this.UpdatePaneLayout();
		if (anchor is null) {
			return;
		}

		var version = ++this._jumpRequestVersion;
		this._suppressActiveGroupSyncUntilTick = Environment.TickCount64 + JumpSyncSuppressionMs;
		// 幅の変更によるレイアウトが終わってから位置を確かめる
		this._listControl.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
			if (!this._isAttached || version != this._jumpRequestVersion) {
				return;
			}
			var firstIndex = this._getFirstVisibleIndex();
			if (firstIndex >= 0 &&
				firstIndex < this._listControl.Items.Count &&
				ReferenceEquals(this._listControl.Items[firstIndex], anchor)) {
				return;
			}
			this._listControl.ScrollIntoView(anchor, ScrollIntoViewAlignment.Leading);
		});
	}

	/// <summary>
	/// ルートグリッドのサイズ変更時にパネル最大幅を再計算します。
	/// </summary>
	private void OnRootGridSizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdatePaneLayout();
	}

	/// <summary>
	/// グルーピング有効状態・開閉状態・コンテナ幅に応じて列定義と可視状態を更新します。
	/// </summary>
	private void UpdatePaneLayout() {
		this._isUpdatingColumnWidth = true;
		try {
			var viewModel = this._viewModel;
			// 閉じているときはパネルごと隠す（ジャンプは右上に浮かせたボタンから行う）
			if (viewModel is null || !viewModel.MediaContentLibraryViewModel.IsGrouped.Value || !viewModel.IsGroupJumpPaneOpen.Value) {
				this._groupJumpSplitter.Visibility = Visibility.Collapsed;
				this._groupJumpPane.Visibility = Visibility.Collapsed;
				this._groupJumpColumn.MinWidth = 0;
				this._groupJumpColumn.MaxWidth = double.PositiveInfinity;
				this._groupJumpColumn.Width = new GridLength(0);
				return;
			}

			this._groupJumpSplitter.Visibility = Visibility.Visible;
			this._groupJumpPane.Visibility = Visibility.Visible;

			var containerWidth = this._rootGrid.ActualWidth;
			var splitterWidth = this._groupJumpSplitter.ActualWidth > 0 ? this._groupJumpSplitter.ActualWidth : DefaultSplitterWidth;
			var maxWidth = containerWidth > 0
				? Math.Max(MinPaneWidth, containerWidth - MinViewerWidth - splitterWidth)
				: double.PositiveInfinity;

			var desiredWidth = Math.Max(MinPaneWidth, viewModel.GroupJumpPaneWidth.Value);
			var clampedWidth = double.IsInfinity(maxWidth)
				? desiredWidth
				: Math.Clamp(desiredWidth, MinPaneWidth, maxWidth);

			// MinWidth > MaxWidth となる一時状態の例外を防ぐため MaxWidth -> MinWidth の順で設定する
			this._groupJumpColumn.MaxWidth = maxWidth;
			this._groupJumpColumn.MinWidth = MinPaneWidth;

			if (!this._groupJumpColumn.Width.IsAbsolute || Math.Abs(this._groupJumpColumn.Width.Value - clampedWidth) > 0.5) {
				this._groupJumpColumn.Width = new GridLength(clampedWidth);
			}
		} finally {
			this._isUpdatingColumnWidth = false;
		}
	}

	/// <summary>
	/// <see cref="CommunityToolkit.WinUI.Controls.GridSplitter"/> 等による列幅変更をタブ状態モデルへ書き戻します。
	/// </summary>
	private void OnGroupJumpColumnWidthChanged(DependencyObject sender, DependencyProperty dp) {
		if (this._isUpdatingColumnWidth ||
			this._viewModel is null ||
			!this._viewModel.MediaContentLibraryViewModel.IsGrouped.Value ||
			!this._viewModel.IsGroupJumpPaneOpen.Value) {
			return;
		}

		if (this._groupJumpColumn.Width.IsAbsolute) {
			var newWidth = this._groupJumpColumn.Width.Value;
			if (newWidth >= MinPaneWidth && Math.Abs(this._viewModel.GroupJumpPaneWidth.Value - newWidth) > 0.5) {
				this._viewModel.GroupJumpPaneWidth.Value = newWidth;
			}
		}
	}

	/// <summary>
	/// 先頭可視アイテムのインデックスから現在のグループを O(1) で特定し、アクティブグループを更新します。
	/// </summary>
	private void SyncActiveGroupFromViewport() {
		if (this._viewModel is null || !this._viewModel.MediaContentLibraryViewModel.IsGrouped.Value) {
			return;
		}

		var firstIndex = this._getFirstVisibleIndex();
		if (firstIndex < 0 || firstIndex == this._lastSyncedFirstVisibleIndex || firstIndex >= this._listControl.Items.Count) {
			return;
		}

		this._lastSyncedFirstVisibleIndex = firstIndex;
		if (this._listControl.Items[firstIndex] is IMediaItemViewModel item) {
			this._viewModel.MediaContentLibraryViewModel.UpdateActiveGroupForItem(item);
		}
	}

	/// <summary>
	/// 指定したグループの先頭アイテムへスクロールジャンプします。
	/// </summary>
	/// <param name="group">ジャンプ先のグループ。</param>
	private void JumpToGroup(MediaItemGroupViewModel group) {
		if (this._viewModel is null || !this._viewModel.MediaContentLibraryViewModel.IsGrouped.Value || group.Items.Count == 0) {
			return;
		}

		var firstItem = group.Items[0];
		var version = ++this._jumpRequestVersion;
		this._suppressActiveGroupSyncUntilTick = Environment.TickCount64 + JumpSyncSuppressionMs;
		this._lastSyncedFirstVisibleIndex = -1;
		this._viewModel.MediaContentLibraryViewModel.ActiveGroup.Value = group;

		this._listControl.ScrollIntoView(firstItem, ScrollIntoViewAlignment.Leading);

		// 仮想化未生成領域への長距離ジャンプ時に生じる位置ズレを次フレームで 1 回補正する
		this._listControl.DispatcherQueue.TryEnqueue(() => {
			if (!this._isAttached || version != this._jumpRequestVersion || this._viewModel is null) {
				return;
			}
			var firstIndex = this._getFirstVisibleIndex();
			if (firstIndex < 0 ||
				firstIndex >= this._listControl.Items.Count ||
				!ReferenceEquals(this._listControl.Items[firstIndex], firstItem)) {
				this._listControl.ScrollIntoView(firstItem, ScrollIntoViewAlignment.Leading);
			}
		});
	}
}