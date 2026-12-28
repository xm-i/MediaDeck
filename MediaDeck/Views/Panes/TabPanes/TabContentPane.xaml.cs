using MediaDeck.ViewModels;

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.TabPanes;

/// <summary>
/// タブのコンテンツ領域（各ペインとグリッドスプリッターの配置）を表示するビュー。
/// </summary>
public sealed partial class TabContentPane {
	/// <summary>
	/// 左ペインに項目があるときの、リポジトリ行スプリッターの既定高さ。
	/// CommunityToolkit の GridSplitter は既定の最小寸法により 8 DIP で配置される。
	/// </summary>
	private const double DefaultRepositorySplitterHeight = 8.0;

	/// <summary>
	/// レイアウト値更新の不要な再適用を避けるための許容誤差。
	/// </summary>
	private const double LayoutChangeTolerance = 1e-3;

	/// <summary>
	/// ツールバーを検索欄と同じ行に置くときに、検索欄（隣のボタンを含む）に確保する最小の幅。
	/// </summary>
	private const double SearchBoxMinWidth = 396;

	/// <summary>ツールバーの位置の見直しを予約済みかどうか。</summary>
	private bool _isToolbarPlacementQueued;

	private readonly SerialDisposable _layoutSubscription = new();
	private bool _isAttached;

	/// <summary>
	/// <see cref="TabContentPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TabContentPane() {
		this.InitializeComponent();
		this.Loading += this.TabContentPane_Loading;
		this.Loaded += this.TabContentPane_Loaded;
		this.Unloaded += this.TabContentPane_Unloaded;
		this.SizeChanged += this.TabContentPane_SizeChanged;
		// 子要素が処理済みにしたクリックでも、マウスの戻る・進むボタンは受け取る
		this.AddHandler(PointerPressedEvent, new PointerEventHandler(this.OnPointerPressed), handledEventsToo: true);
	}

	/// <summary>
	/// ビジュアルツリー接続開始時にレイアウト設定を購読し、初回レイアウト前に左ペイン構成を確定します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void TabContentPane_Loading(FrameworkElement sender, object args) {
		this._isAttached = true;
		this.SubscribeLayout(this.ViewModel);
	}

	/// <summary>
	/// コントロールの読み込み完了時に、未購読なら購読を開始した上でリポジトリ領域の最大高さを同期します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TabContentPane_Loaded(object sender, RoutedEventArgs e) {
		if (!this._isAttached) {
			this._isAttached = true;
			this.SubscribeLayout(this.ViewModel);
		}
		this.UpdateRepositoryPaneMaxHeight(this.ActualHeight);
	}

	/// <summary>
	/// コントロールのアンロード時にレイアウト設定の購読を解除します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TabContentPane_Unloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this._isAttached = false;
		this._layoutSubscription.Disposable = null;
	}

	/// <summary>
	/// マウスの戻る・進むボタン（第 4・第 5 ボタン）で、検索条件の履歴を戻る・進むします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnPointerPressed(object sender, PointerRoutedEventArgs e) {
		if (this.ViewModel?.ViewerSelectorViewModel.SearchConditionManagerViewModel is not { } searchViewModel) {
			return;
		}
		switch (e.GetCurrentPoint(this).Properties.PointerUpdateKind) {
			case PointerUpdateKind.XButton1Pressed:
				searchViewModel.GoBackCommand.Execute(Unit.Default);
				e.Handled = true;
				break;
			case PointerUpdateKind.XButton2Pressed:
				searchViewModel.GoForwardCommand.Execute(Unit.Default);
				e.Handled = true;
				break;
			default:
				// 戻る・進むボタン以外は各ペインに任せる
				break;
		}
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TabContentViewModel? oldViewModel, TabContentViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this._isAttached || this.IsLoaded) {
			this._isAttached = true;
			this.SubscribeLayout(newViewModel);
		} else {
			this._layoutSubscription.Disposable = null;
		}
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターの配置設定を購読し、左ペインのレイアウトに反映します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeLayout(TabContentViewModel? viewModel) {
		if (viewModel is null) {
			this._layoutSubscription.Disposable = null;
			return;
		}
		this._layoutSubscription.Disposable = Observable.CombineLatest(
				viewModel.ShowSortInToolbar,
				viewModel.ShowGroupInToolbar,
				viewModel.ShowFilterInToolbar,
				this.HasLeftPaneItems)
			.Subscribe(this.ApplyLeftPaneLayout);
	}

	/// <summary>
	/// 左ペインに並べ替え・グループ・フィルターが残るかどうかで、リポジトリ領域の広さを切り替えます。
	/// </summary>
	/// <param name="hasLeftPaneItems">左ペインに置く項目があるかどうか。</param>
	private void ApplyLeftPaneLayout(bool hasLeftPaneItems) {
		Grid.SetRowSpan(this.RepositorySelectorPane, hasLeftPaneItems ? 1 : 3);
		this.SortFilterPaneRow.MinHeight = hasLeftPaneItems ? TabContentViewModel.SortFilterPaneMinHeight : 0;
		this.UpdateRepositoryPaneMaxHeight(this.ActualHeight, hasLeftPaneItems);
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターのうち、左ペインに置くものがあるかどうかを返します。
	/// </summary>
	/// <param name="sortInToolbar">並べ替えをツールバーに置くかどうか。</param>
	/// <param name="groupInToolbar">グループをツールバーに置くかどうか。</param>
	/// <param name="filterInToolbar">フィルターをツールバーに置くかどうか。</param>
	/// <returns>左ペインに置くものがある場合は <c>true</c>。</returns>
	private bool HasLeftPaneItems(bool sortInToolbar, bool groupInToolbar, bool filterInToolbar) {
		return TabContentViewModel.HasLeftPaneItems(sortInToolbar, groupInToolbar, filterInToolbar);
	}

	/// <summary>
	/// 現在の状態において、左ペインに並べ替え・グループ・フィルターが置かれているかどうかを返します。
	/// </summary>
	/// <returns>左ペインに置く項目がある場合は <c>true</c>。</returns>
	private bool HasCurrentLeftPaneItems() {
		if (this.ViewModel is { } viewModel) {
			return TabContentViewModel.HasLeftPaneItems(
				viewModel.ShowSortInToolbar.Value,
				viewModel.ShowGroupInToolbar.Value,
				viewModel.ShowFilterInToolbar.Value);
		}
		return this.SortFilterPaneRow.MinHeight > 0;
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターのうち、ツールバーに置くものがあるかどうかを返します。
	/// </summary>
	/// <param name="sortInToolbar">並べ替えをツールバーに置くかどうか。</param>
	/// <param name="groupInToolbar">グループをツールバーに置くかどうか。</param>
	/// <param name="filterInToolbar">フィルターをツールバーに置くかどうか。</param>
	/// <returns>ツールバーに置くものがある場合は <c>true</c>。</returns>
	private bool HasToolbarItems(bool sortInToolbar, bool groupInToolbar, bool filterInToolbar) {
		return sortInToolbar || groupInToolbar || filterInToolbar;
	}

	/// <summary>
	/// 検索欄またはツールバーの大きさが変わったときに、ツールバーの位置の見直しを予約します。
	/// </summary>
	/// <remarks>
	/// このイベントは画面の配置を計算している途中で発生するため、その場では移さず、配置の計算が終わってから移す。
	/// ツールバーを移すと検索欄の配置がもう一度計算される。以前はここでアプリが終了することがあったが、原因は検索欄の中身が
	/// 途中まで作り直された状態になっていたことで、<see cref="ViewerPanes.SearchConditionManagerView.TokenItemsProperty"/> で防いでいる。
	/// </remarks>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchToolbarLayout_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (this._isToolbarPlacementQueued) {
			return;
		}
		this._isToolbarPlacementQueued = this.DispatcherQueue.TryEnqueue(this.UpdateToolbarPlacement);
	}

	/// <summary>
	/// 検索欄の幅を確保できないときはツールバーを下の行に下げ、確保できるときは検索欄の右に戻します。
	/// </summary>
	private void UpdateToolbarPlacement() {
		this._isToolbarPlacementQueued = false;
		var host = this.ResultToolbarHost;
		var toolbarWidth = host.ActualWidth;
		var availableWidth = this.SearchToolbarGrid.ActualWidth;
		if (availableWidth <= 0) {
			return;
		}
		// ツールバーに何も置かないとき（幅 0）は下げない
		var wrap = toolbarWidth > 0 && availableWidth - toolbarWidth - host.Margin.Left - host.Margin.Right < SearchBoxMinWidth;
		if (wrap == (Grid.GetRow(host) == 1)) {
			return;
		}
		Grid.SetRow(host, wrap ? 1 : 0);
		Grid.SetColumn(host, wrap ? 0 : 1);
		// WrapPanel は最後の項目のあとにも間隔（8）を含むため、右側の余白は付けない
		host.Margin = wrap ? new Thickness(8, 0, 0, 4) : new Thickness(0, 4, 0, 4);
	}

	/// <summary>
	/// Ctrl+B で左ペインの表示を切り替えます。
	/// </summary>
	/// <param name="sender">アクセラレーター。</param>
	/// <param name="args">イベント引数。</param>
	private void ToggleLeftPaneAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		this.ViewModel?.ToggleLeftPaneCommand.Execute(Unit.Default);
		args.Handled = true;
	}

	/// <summary>
	/// Ctrl+Shift+B で右ペイン（詳細）の表示を切り替えます。
	/// </summary>
	/// <param name="sender">アクセラレーター。</param>
	/// <param name="args">イベント引数。</param>
	private void ToggleRightPaneAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		this.ViewModel?.ToggleRightPaneCommand.Execute(Unit.Default);
		args.Handled = true;
	}

	/// <summary>
	/// ペインの表示状態に応じた列の最小幅を返します（x:Bind 用。隠しているときは 0）。
	/// </summary>
	/// <param name="isOpen">ペインを表示するかどうか。</param>
	/// <returns>列に設定する最小幅。</returns>
	private double PaneMinWidth(bool isOpen) {
		return TabContentViewModel.GetPaneMinWidth(isOpen);
	}

	/// <summary>
	/// 真偽値を反転します（x:Load のバインド用）。
	/// </summary>
	/// <param name="value">反転する値。</param>
	/// <returns>反転した値。</returns>
	private bool Invert(bool value) {
		return !value;
	}

	/// <summary>
	/// 親から割り当てられたコンテナの高さ変更時に、上段リポジトリ領域の最大高さを更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TabContentPane_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateRepositoryPaneMaxHeight(e.NewSize.Height);
	}

	/// <summary>
	/// リポジトリ行スプリッターの高さが変化したときに、上段リポジトリ領域の最大高さを更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void RepositoryRowSplitter_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (Math.Abs(e.NewSize.Height - e.PreviousSize.Height) <= LayoutChangeTolerance) {
			return;
		}
		this.UpdateRepositoryPaneMaxHeight(this.ActualHeight);
	}

	/// <summary>
	/// ウィンドウ縮小時にソート・フィルター領域が最小高さを下回らないよう、上段リポジトリ領域の最大高さを制限します。
	/// </summary>
	/// <param name="containerHeight">親から割り当てられたコンテナの高さ。</param>
	/// <param name="hasLeftPaneItemsOverride">左ペイン項目の有無を明示指定する場合の値。</param>
	private void UpdateRepositoryPaneMaxHeight(double containerHeight, bool? hasLeftPaneItemsOverride = null) {
		if (!double.IsFinite(containerHeight) || containerHeight <= 0) {
			return;
		}
		var hasLeftPaneItems = hasLeftPaneItemsOverride ?? this.HasCurrentLeftPaneItems();
		var verticalPadding = this.RootGrid.Padding.Top + this.RootGrid.Padding.Bottom;
		// スプリッターは左ペインに項目がないときは読み込まれない（null）
		var splitter = this.RepositoryRowSplitter;
		var splitterHeight = hasLeftPaneItems
			? (splitter is { ActualHeight: > 0 } ? splitter.ActualHeight : DefaultRepositorySplitterHeight)
			: 0.0;
		var minSortFilterHeight = hasLeftPaneItems ? TabContentViewModel.SortFilterPaneMinHeight : 0.0;
		var targetMaxHeight = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding,
			splitterHeight,
			this.RepositoryPaneRow.MinHeight,
			minSortFilterHeight,
			hasLeftPaneItems);
		var currentMaxHeight = this.RepositoryPaneRow.MaxHeight;
		if (!double.IsFinite(currentMaxHeight) || Math.Abs(currentMaxHeight - targetMaxHeight) > LayoutChangeTolerance) {
			this.RepositoryPaneRow.MaxHeight = targetMaxHeight;
		}
	}
}

/// <summary>
/// TabContentPane の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class TabContentPaneUserControl : UserControlBase<TabContentViewModel>;