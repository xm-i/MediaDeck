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
	/// <see cref="TabContentPane"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <summary>
	/// 並べ替え・グループ・フィルターを左ペインに置くときの、それらの領域の最小の高さ。
	/// </summary>
	private const double SortFilterPaneMinHeight = 280;

	/// <summary>
	/// ツールバーを検索欄と同じ行に置くときに、検索欄に確保する最小の幅。
	/// </summary>
	private const double SearchBoxMinWidth = 320;

	private readonly SerialDisposable _layoutSubscription = new();

	public TabContentPane() {
		this.InitializeComponent();
		this.Loaded += (_, _) => {
			this.SubscribeLayout(this.ViewModel);
			this.UpdateRepositoryPaneMaxHeight(this.RootGrid.ActualHeight);
		};
		this.Unloaded += (_, _) => this._layoutSubscription.Disposable = null;
		// 子要素が処理済みにしたクリックでも、マウスの戻る・進むボタンは受け取る
		this.AddHandler(PointerPressedEvent, new PointerEventHandler(this.OnPointerPressed), handledEventsToo: true);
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
		if (this.IsLoaded) {
			this.SubscribeLayout(newViewModel);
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
		this.SortFilterPaneRow.MinHeight = hasLeftPaneItems ? SortFilterPaneMinHeight : 0;
		this.UpdateRepositoryPaneMaxHeight(this.RootGrid.ActualHeight);
	}

	/// <summary>
	/// 並べ替え・グループ・フィルターのうち、左ペインに置くものがあるかどうかを返します。
	/// </summary>
	/// <param name="sortInToolbar">並べ替えをツールバーに置くかどうか。</param>
	/// <param name="groupInToolbar">グループをツールバーに置くかどうか。</param>
	/// <param name="filterInToolbar">フィルターをツールバーに置くかどうか。</param>
	/// <returns>左ペインに置くものがある場合は <c>true</c>。</returns>
	private bool HasLeftPaneItems(bool sortInToolbar, bool groupInToolbar, bool filterInToolbar) {
		return !(sortInToolbar && groupInToolbar && filterInToolbar);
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
	/// 検索欄の幅を確保できないときはツールバーを下の行に下げ、確保できるときは検索欄の右に戻します。
	/// </summary>
	private void SearchToolbarLayout_SizeChanged(object sender, SizeChangedEventArgs e) {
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
		host.Margin = wrap ? new Thickness(8, 0, 8, 4) : new Thickness(0, 4, 8, 4);
	}

	/// <summary>
	/// 真偽値を反転します（x:Load のバインド用）。
	/// </summary>
	/// <param name="value">反転する値。</param>
	/// <returns>反転した値。</returns>
	private bool Invert(bool value) {
		return !value;
	}

	private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateRepositoryPaneMaxHeight(e.NewSize.Height);
	}

	/// <summary>
	/// ウィンドウ縮小時にソート・フィルター領域が最小高さを下回らないよう、上段リポジトリ領域の最大高さを制限します。
	/// </summary>
	/// <param name="containerHeight">ルートグリッドの現在の高さ。</param>
	private void UpdateRepositoryPaneMaxHeight(double containerHeight) {
		if (double.IsNaN(containerHeight) || containerHeight <= 0) {
			return;
		}
		var availableHeight = containerHeight - this.RootGrid.Padding.Top - this.RootGrid.Padding.Bottom;
		// スプリッターは左ペインに項目がないときは読み込まれない（null）
		var splitter = this.RepositoryRowSplitter;
		var splitterHeight = splitter is { ActualHeight: > 0 } ? splitter.ActualHeight : 4.0;
		var minRepositoryHeight = this.RepositoryPaneRow.MinHeight;
		var minSortFilterHeight = this.SortFilterPaneRow.MinHeight;
		this.RepositoryPaneRow.MaxHeight = Math.Max(minRepositoryHeight, availableHeight - splitterHeight - minSortFilterHeight);
	}
}

/// <summary>
/// TabContentPane の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class TabContentPaneUserControl : UserControlBase<TabContentViewModel>;