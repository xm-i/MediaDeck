using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Panes.LeftPanes;
using MediaDeck.Views.Helpers;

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
	/// 上下の段の境目を動かせるときの、リポジトリ行スプリッターの既定高さ。
	/// </summary>
	private const double DefaultRepositorySplitterHeight = 8.0;

	/// <summary>
	/// レイアウト値更新の不要な再適用を避けるための許容誤差。
	/// </summary>
	private const double LayoutChangeTolerance = 1e-3;

	/// <summary>
	/// ツールバーを検索欄と同じ行に置くときに、検索欄（隣のボタンを含む）に確保する最小の幅。
	/// </summary>
	private const double SearchBoxMinWidth = 380;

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
	/// 左ペインに出しているものを購読し、上下の段のレイアウトに反映します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeLayout(TabContentViewModel? viewModel) {
		if (viewModel is null) {
			this._layoutSubscription.Disposable = null;
			return;
		}
		this._layoutSubscription.Disposable = viewModel.LeftPaneViewModel.Layout.Subscribe(this.ApplyLeftPaneLayout);
	}

	/// <summary>
	/// 上下の段の境目を動かせるかどうかで、上の段の広さと、段ごとの高さの制限を切り替えます。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	private void ApplyLeftPaneLayout(LeftPaneLayout layout) {
		// 境目を動かせないときは、上の段が、下の段の行（最後の行）を除いた残りをすべて使う
		Grid.SetRowSpan(this.RepositorySection, layout.IsSplit ? 1 : 3);
		this.SortFilterPaneRow.MinHeight = layout.IsSplit ? TabContentViewModel.SortFilterPaneMinHeight : 0;
		this.UpdateRepositoryPaneMaxHeight(this.ActualHeight, layout.IsSplit);
	}

	/// <summary>
	/// 下の段を置く行を返します（x:Bind 用）。上の段を閉じているときは、いちばん上から使います。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	/// <returns>行の番号。</returns>
	private int ConditionsRow(LeftPaneLayout layout) {
		if (!layout.IsRepositoryOpen) {
			return 0;
		}
		return layout.IsSplit ? 2 : 3;
	}

	/// <summary>
	/// 下の段が使う行の数を返します（x:Bind 用）。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	/// <returns>行の数。</returns>
	private int ConditionsRowSpan(LeftPaneLayout layout) {
		return this.RootGrid.RowDefinitions.Count - this.ConditionsRow(layout);
	}

	/// <summary>
	/// 上の段と下の段の間の区切り線の表示状態を返します（x:Bind 用）。境目を動かせるときは、スプリッターが線を出します。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	/// <returns>区切り線の表示状態。</returns>
	private Visibility ConditionsSeparatorVisibility(LeftPaneLayout layout) {
		return layout.IsRepositoryOpen && layout.HasConditions && !layout.IsSplit ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// グループのセクションの上の区切り線の表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	/// <returns>区切り線の表示状態。</returns>
	private Visibility GroupSeparatorVisibility(LeftPaneLayout layout) {
		return layout.IsGroupOpen && layout.IsSortOpen ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// フィルターのセクションの上の区切り線の表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="layout">左ペインに出しているもの。</param>
	/// <returns>区切り線の表示状態。</returns>
	private Visibility FilterSeparatorVisibility(LeftPaneLayout layout) {
		return layout.IsFilterOpen && (layout.IsSortOpen || layout.IsGroupOpen) ? Visibility.Visible : Visibility.Collapsed;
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
		this.QueueToolbarPlacement();
	}

	/// <summary>
	/// ツールバーのフィルターの一覧が閉じたときに、開いている間は見送っていたツールバーの位置の見直しを予約します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ToolbarFilterSelector_CompactListClosed(object? sender, EventArgs e) {
		this.QueueToolbarPlacement();
	}

	/// <summary>
	/// ツールバーの位置の見直しを予約します。すでに予約していれば何もしません。
	/// </summary>
	private void QueueToolbarPlacement() {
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
		// フィルターを選ぶとボタンの幅が変わる。一覧を開いたままツールバーを移すと、一覧だけが元の場所に残るため、閉じるまで待つ
		if (this.ToolbarFilterSelector is { IsCompactListOpen: true }) {
			return;
		}
		var host = this.ResultToolbarHost;
		var toolbarWidth = host.ActualWidth;
		var grid = this.SearchToolbarGrid;
		var availableWidth = grid.ActualWidth - grid.Padding.Left - grid.Padding.Right;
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
		// WrapPanel は最後の項目のあとにも間隔（8）を含むため、その分だけ右へはみ出させる
		host.Margin = wrap ? new Thickness(0, 8, -8, 0) : new Thickness(8, 0, -8, 0);
	}

	/// <summary>
	/// 詳細ペインの編集 Flyout が閉じたときに、必要であればアクティブなビューア（一覧の選択中ファイルなど）へフォーカスを戻します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">閉じた Flyout の情報。</param>
	private void DetailSelectorView_EditFlyoutClosed(object? sender, EditFlyoutClosedEventArgs e) {
		// パススルーされた外クリックのフォーカス遷移が落ち着いたあとで判定する
		this.DispatcherQueue.TryEnqueue(() => {
			if (FlyoutFocusHelper.ShouldReturnFocusToViewer(e.FlyoutRoot, e.TriggerButton)) {
				this.ViewerSelectorView.FocusActiveContent();
			}
		});
	}

	/// <summary>
	/// Ctrl+B で左ペインの表示を切り替えます。
	/// </summary>
	/// <param name="sender">アクセラレーター。</param>
	/// <param name="args">イベント引数。</param>
	private void ToggleLeftPaneAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		this.ViewModel?.LeftPaneViewModel.ToggleCommand.Execute(Unit.Default);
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
	/// <param name="isSplitOverride">上下の段の境目を動かせるかどうかを明示指定する場合の値。</param>
	private void UpdateRepositoryPaneMaxHeight(double containerHeight, bool? isSplitOverride = null) {
		if (!double.IsFinite(containerHeight) || containerHeight <= 0) {
			return;
		}
		var isSplit = isSplitOverride ?? this.ViewModel?.LeftPaneViewModel.Layout.Value.IsSplit ?? false;
		if (!isSplit) {
			// 保存されている高さが、下の段の行を画面の外へ押し出さないようにする。上の段は、残りの行も合わせて使う
			this.RepositoryPaneRow.MaxHeight = this.RepositoryPaneRow.MinHeight;
			return;
		}
		var verticalPadding = this.RootGrid.Padding.Top + this.RootGrid.Padding.Bottom;
		// スプリッターは、境目を動かせるようになってから読み込まれるまでの間は null
		var splitterHeight = this.RepositoryRowSplitter is { ActualHeight: > 0 } splitter ? splitter.ActualHeight : DefaultRepositorySplitterHeight;
		var targetMaxHeight = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding,
			splitterHeight,
			this.RepositoryPaneRow.MinHeight,
			TabContentViewModel.SortFilterPaneMinHeight);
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