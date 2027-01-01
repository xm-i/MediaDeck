using CommunityToolkit.WinUI;
using MediaDeck.Composition.Enum;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Controls;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムをグリッド状に表示するビュー。
/// 表示領域に合わせてアイテム幅を調整し、エクスプローラーのように均等な余白を実現します。
/// </summary>
public sealed partial class WrapViewer {
	private readonly SerialDisposable _viewModelDisposable = new();
	private readonly PointerEventHandler _pointerWheelHandler;
	private bool _isWheelHandlerAttached;
	private readonly GroupJumpPaneController _groupJumpController;
	private readonly VideoHoverPreviewController _videoHoverPreviewController;
	private ItemsWrapGrid? _wrapGrid;
	private ScrollViewer? _bodyScrollViewer;
	private XamlRoot? _xamlRoot;
	private double _lastLayoutAvailableWidth = double.NaN;
	private int _lastLayoutItemSize = -1;
	private double _lastLayoutScale = double.NaN;
	private int _expectedColumns;
	private int _overflowCheckVersion;

	public WrapViewer() {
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
			() => this._wrapGrid?.FirstVisibleIndex ?? -1);
		this._videoHoverPreviewController = new VideoHoverPreviewController(
			this.List,
			this.VideoHoverPreviewOverlay,
			this.VideoHoverPreviewFrame,
			this.VideoHoverPreviewPositionBar,
			this.VideoHoverPreviewPositionScale,
			"ThumbnailArea",
			() => this.ViewModel?.IsVideoHoverPreviewEnabled ?? false,
			() => this.ViewModel?.ThumbnailFitMode ?? ThumbnailFitMode.Cover,
			() => this.ViewModel?.IsThumbnailEnlargementDisabled ?? false);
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
	/// コントロールがロードされた際の処理。イベントハンドラを登録し、ViewModelの購読を開始します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		// 解除されないまま再びロードされても、二重に登録しないようにする
		if (!this._isWheelHandlerAttached) {
			this.List.AddHandler(PointerWheelChangedEvent, this._pointerWheelHandler, true);
			this._isWheelHandlerAttached = true;
		}
		this.TryAttachBodyScrollViewer();
		this.TryAttachXamlRoot();
		this._groupJumpController.Attach();
		this._videoHoverPreviewController.Attach();
		this.SubscribeViewModel(this.ViewModel);
		this.UpdateItemWidth();
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。多重登録やリークを防ぐためイベントハンドラおよびViewModelの購読を解除します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		if (this._isWheelHandlerAttached) {
			this.List.RemoveHandler(PointerWheelChangedEvent, this._pointerWheelHandler);
			this._isWheelHandlerAttached = false;
		}
		this.DetachBodyScrollViewer();
		this.DetachXamlRoot();
		this._overflowCheckVersion++;
		this.ResetLayoutCache();
		this._wrapGrid = null;
		this._groupJumpController.Detach();
		this._videoHoverPreviewController.Detach();
		this._viewModelDisposable.Disposable = null;
	}

	/// <summary>
	/// ViewModelが変更された際の処理。ItemSizeの変更を購読します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(WrapViewerViewModel? oldViewModel, WrapViewerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModelのプロパティ変更を購読します。古い購読は自動的に破棄されます。
	/// </summary>
	/// <param name="viewModel">購読対象のViewModel。</param>
	private void SubscribeViewModel(WrapViewerViewModel? viewModel) {
		this._groupJumpController.BindViewModel(viewModel);
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			this.List.ItemsSource = null;
			this.GroupedItemsViewSource.Source = null;
			return;
		}

		var disposables = new CompositeDisposable();
		viewModel.ItemSize
			.Subscribe(_ => this.UpdateItemWidth())
			.AddTo(disposables);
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
	/// パネルがロードされた際の処理。パネルの参照を保持し、アイテム幅を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void WrapGrid_Loaded(object sender, RoutedEventArgs e) {
		this._wrapGrid = (ItemsWrapGrid)sender;
		this.TryAttachBodyScrollViewer();
		this.TryAttachXamlRoot();
		this.ResetLayoutCache();
		this.UpdateItemWidth();
		this._groupJumpController.EnqueueViewportSync();
	}

	/// <summary>
	/// <see cref="FrameworkElement.XamlRoot"/> を取得し、拡大率変更などを検知するイベントを接続します。
	/// </summary>
	private void TryAttachXamlRoot() {
		if (this.XamlRoot is not { } current || ReferenceEquals(this._xamlRoot, current)) {
			return;
		}
		this.DetachXamlRoot();
		this._xamlRoot = current;
		current.Changed += this.XamlRoot_Changed;
	}

	/// <summary>
	/// 保持している <see cref="XamlRoot"/> から変更イベントの購読を解除します。
	/// </summary>
	private void DetachXamlRoot() {
		if (this._xamlRoot is { } xamlRoot) {
			xamlRoot.Changed -= this.XamlRoot_Changed;
			this._xamlRoot = null;
		}
	}

	/// <summary>
	/// ディスプレイの拡大率変更等で <see cref="XamlRoot"/> が変化した際にアイテム幅を再計算します。
	/// </summary>
	/// <param name="sender">変化した <see cref="XamlRoot"/>。</param>
	/// <param name="args">イベント引数。</param>
	private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) {
		// 最小化や拡大率の変更では、カーソルが動かなくても止める
		this._videoHoverPreviewController.Stop();
		this.UpdateItemWidth();
	}

	/// <summary>
	/// リスト内部の <see cref="ScrollViewer"/> を取得し、スクロール位置監視とサイズ変更イベントを接続します。
	/// </summary>
	private void TryAttachBodyScrollViewer() {
		if (this._bodyScrollViewer is not null) {
			return;
		}
		this._bodyScrollViewer = this.List.FindDescendant<ScrollViewer>();
		if (this._bodyScrollViewer is { } sv) {
			sv.ViewChanged += this.BodyScrollViewer_ViewChanged;
			sv.SizeChanged += this.BodyScrollViewer_SizeChanged;
		}
	}

	/// <summary>
	/// リスト内部の <see cref="ScrollViewer"/> からスクロール位置監視とサイズ変更イベントを解除します。
	/// </summary>
	private void DetachBodyScrollViewer() {
		if (this._bodyScrollViewer is { } sv) {
			sv.ViewChanged -= this.BodyScrollViewer_ViewChanged;
			sv.SizeChanged -= this.BodyScrollViewer_SizeChanged;
			this._bodyScrollViewer = null;
		}
	}

	/// <summary>
	/// 内部 <see cref="ScrollViewer"/> のサイズ変更時にアイテム幅を再計算します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void BodyScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateItemWidth();
	}

	/// <summary>
	/// ビューアーのスクロール位置変更時にグループジャンプパネルの追従ハイライトを更新します。
	/// </summary>
	private void BodyScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) {
		this._videoHoverPreviewController.Stop();
		this._groupJumpController.OnViewerScrollChanged();
	}

	/// <summary>
	/// リストのサイズが変更された際の処理。アイテム幅を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void List_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateItemWidth();
	}

	/// <summary>
	/// 前回のレイアウト計算キャッシュをリセットします。
	/// </summary>
	private void ResetLayoutCache() {
		this._lastLayoutAvailableWidth = double.NaN;
		this._lastLayoutItemSize = -1;
		this._lastLayoutScale = double.NaN;
		this._expectedColumns = 0;
	}

	/// <summary>
	/// アイテム幅計算に使う利用可能幅（DIP）を取得します。
	/// 親コンテナとのレイアウト丸め差を避けるため、利用可能な場合は内部 <see cref="ScrollViewer.ViewportWidth"/> を優先します。
	/// </summary>
	/// <returns>利用可能幅（DIP）。</returns>
	private double GetAvailableWidth() {
		if (this._bodyScrollViewer is { ViewportWidth: > 0 } scrollViewer) {
			return scrollViewer.ViewportWidth - this.List.Padding.Left - this.List.Padding.Right;
		}

		return this.List.ActualWidth
			- this.List.Padding.Left
			- this.List.Padding.Right
			- this.List.BorderThickness.Left
			- this.List.BorderThickness.Right;
	}

	/// <summary>
	/// 表示領域の幅とディスプレイの拡大率に合わせてアイテムの幅を動的に計算・設定します。
	/// これにより非整数拡大率でも最終列の折り返しを防ぎ、均等な配置を維持します。
	/// </summary>
	private void UpdateItemWidth() {
		if (this._wrapGrid == null || this.ViewModel == null) {
			return;
		}

		double availableWidth = this.GetAvailableWidth();
		int itemSize = this.ViewModel.ItemSize.Value;
		double rasterizationScale = this.XamlRoot?.RasterizationScale ?? 1.0;

		// 同じ条件で再計算すると、実配置チェックによる補正値を上書きしてしまうためスキップする
		if (!double.IsNaN(this._wrapGrid.ItemWidth)
			&& Math.Abs(this._lastLayoutAvailableWidth - availableWidth) < 1e-6
			&& this._lastLayoutItemSize == itemSize
			&& Math.Abs(this._lastLayoutScale - rasterizationScale) < 1e-6) {
			return;
		}

		int columns = WrapViewerViewModel.CalculateColumnCount(availableWidth, itemSize);
		double itemWidth = WrapViewerViewModel.CalculateItemWidth(
			availableWidth,
			itemSize,
			rasterizationScale);
		if (double.IsNaN(itemWidth)) {
			return;
		}

		this._lastLayoutAvailableWidth = availableWidth;
		this._lastLayoutItemSize = itemSize;
		this._lastLayoutScale = rasterizationScale;
		this._expectedColumns = columns;
		int version = ++this._overflowCheckVersion;

		// 同じ値での再代入による不要な再レイアウトを避ける
		if (double.IsNaN(this._wrapGrid.ItemWidth) || Math.Abs(this._wrapGrid.ItemWidth - itemWidth) > 1e-6) {
			this._wrapGrid.ItemWidth = itemWidth;
		}

		if (columns > 1) {
			this.ScheduleOverflowCheck(version, remainingRetries: 8);
		}
	}

	/// <summary>
	/// レイアウト確定後に実配置の列数を確認し、想定未満に折り返されていれば補正する処理を予約します。
	/// </summary>
	/// <param name="version">対象レイアウトのバージョン番号。</param>
	/// <param name="remainingRetries">残りの補正試行回数。</param>
	private void ScheduleOverflowCheck(int version, int remainingRetries) {
		this.DispatcherQueue.TryEnqueue(
			DispatcherQueuePriority.Low,
			() => this.CheckAndCorrectOverflow(version, remainingRetries));
	}

	/// <summary>
	/// 先頭可視行の実配置を確認し、幅不足で想定列数未満に折り返されていた場合に 1 DIP 単位で縮小補正します。
	/// </summary>
	/// <param name="version">対象レイアウトのバージョン番号。</param>
	/// <param name="remainingRetries">残りの補正試行回数。</param>
	private void CheckAndCorrectOverflow(int version, int remainingRetries) {
		if (version != this._overflowCheckVersion
			|| remainingRetries <= 0
			|| this._wrapGrid is null
			|| this.ViewModel is null
			|| this._expectedColumns <= 1) {
			return;
		}

		if (!this.HasUnexpectedLineWrap(this._expectedColumns)) {
			return;
		}

		double minSafeWidth = Math.Max(1.0, this.ViewModel.ItemSize.Value + WrapViewerViewModel.ItemMinimumHorizontalMargin);
		double currentWidth = this._wrapGrid.ItemWidth;
		if (!double.IsFinite(currentWidth)) {
			return;
		}

		double nextWidth = Math.Ceiling(currentWidth) - 1.0;
		if (nextWidth < minSafeWidth) {
			return;
		}

		this._wrapGrid.ItemWidth = nextWidth;
		this.ScheduleOverflowCheck(version, remainingRetries - 1);
	}

	/// <summary>
	/// 可視領域の先頭から最大 3 行を確認し、同一グループ内（または非グループ時）のアイテムが
	/// 想定列数未満で次行へ折り返されているかを判定します。
	/// </summary>
	/// <param name="expectedColumns">1 行に収まるべき想定列数。</param>
	/// <returns>幅不足による折り返しを検出した場合は <c>true</c>。</returns>
	private bool HasUnexpectedLineWrap(int expectedColumns) {
		if (this._wrapGrid is null || this.ViewModel is null) {
			return false;
		}

		int firstVisible = this._wrapGrid.FirstVisibleIndex;
		int lastVisible = this._wrapGrid.LastVisibleIndex;
		int totalItems = this.List.Items.Count;
		if (firstVisible < 0 || lastVisible < firstVisible || totalItems <= 1) {
			return false;
		}

		lastVisible = Math.Min(lastVisible, totalItems - 1);
		bool isGrouped = this.ViewModel.MediaContentLibraryViewModel.IsGrouped.Value;
		int cursor = firstVisible;
		int checkedRows = 0;

		while (cursor <= lastVisible && checkedRows < 3) {
			if (!this.TryGetContainerTop(cursor, out double rowTop)) {
				cursor++;
				continue;
			}

			int rowStart = cursor;
			bool hasUnknownRowStart = false;
			while (rowStart > 0) {
				if (!this.TryGetContainerTop(rowStart - 1, out double prevTop)) {
					hasUnknownRowStart = true;
					break;
				}
				if (Math.Abs(prevTop - rowTop) > 1.0) {
					break;
				}
				rowStart--;
			}

			int rowEnd = cursor;
			while (rowEnd + 1 <= lastVisible
				&& this.TryGetContainerTop(rowEnd + 1, out double sameRowTop)
				&& Math.Abs(sameRowTop - rowTop) <= 1.0) {
				rowEnd++;
			}

			if (!hasUnknownRowStart) {
				checkedRows++;
				int actualColumns = rowEnd - rowStart + 1;
				if (actualColumns >= expectedColumns) {
					return false;
				}

				if (rowEnd + 1 < totalItems
					&& this.TryGetContainerTop(rowEnd + 1, out double nextRowTop)
					&& nextRowTop > rowTop + 1.0
					&& (!isGrouped || this.IsInSameGroup(rowStart, rowEnd + 1))) {
					return true;
				}
			}

			cursor = rowEnd + 1;
		}

		return false;
	}

	/// <summary>
	/// 指定インデックスのコンテナ要素の上端座標（パネル基準）を取得します。
	/// </summary>
	/// <param name="index">アイテムインデックス。</param>
	/// <param name="top">取得した上端座標（DIP）。</param>
	/// <returns>コンテナが実現済みで座標を取得できた場合は <c>true</c>。</returns>
	private bool TryGetContainerTop(int index, out double top) {
		if (this._wrapGrid is not null
			&& this.List.ContainerFromIndex(index) is UIElement element
			&& element.ActualSize.Y > 0) {
			top = element.TransformToVisual(this._wrapGrid).TransformPoint(default).Y;
			return true;
		}

		top = 0;
		return false;
	}

	/// <summary>
	/// 2 つのアイテムインデックスが同じグループに属するかを判定します。
	/// </summary>
	/// <param name="indexA">比較対象のインデックス A。</param>
	/// <param name="indexB">比較対象のインデックス B。</param>
	/// <returns>同一グループに属する場合は <c>true</c>。</returns>
	private bool IsInSameGroup(int indexA, int indexB) {
		if (this.ViewModel is null || indexA < 0 || indexB < 0) {
			return false;
		}

		int groupStart = 0;
		foreach (var group in this.ViewModel.MediaContentLibraryViewModel.GroupedFiles) {
			int groupEnd = groupStart + group.Items.Count;
			if (indexA >= groupStart && indexA < groupEnd) {
				return indexB >= groupStart && indexB < groupEnd;
			}
			groupStart = groupEnd;
		}

		return false;
	}
}