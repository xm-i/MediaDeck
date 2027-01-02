using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Services;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;

namespace MediaDeck.Views;

[Inject(InjectServiceLifetime.Transient)]
public sealed partial class MainWindow : Window {
	/// <summary>
	/// タブの上に残すドラッグ用の余白の高さ（DIP）。タブ本体の位置が取得できない場合にだけ使う。
	/// タブのテンプレート（ModernTabViewItemStyle の LayoutRoot の上マージン）と合わせる。
	/// </summary>
	private const double TabStripTopDragHeight = 4;

	private readonly MainWindowViewModel _viewModel;
	private readonly CompositeDisposable _disposable = new();
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// タブのドラッグによるウィンドウ間の移動と切り離し。
	/// </summary>
	internal TabDragHelper TabDragHelper {
		get;
	}

	/// <summary>
	/// ポインターが乗っているタブ（左隣の区切り線を隠すために使う）。
	/// </summary>
	private TabViewItem? _hoveredTabItem;

	/// <summary>
	/// TabView のテンプレート内のタブ一覧（ドラッグ領域から除外するために使う）。
	/// </summary>
	private FrameworkElement? _tabListView;

	/// <summary>
	/// TabView のテンプレート内のタブ追加ボタン（ドラッグ領域から除外するために使う）。
	/// </summary>
	private FrameworkElement? _addTabButton;
	private bool _isClosingConfirmed = false;

	/// <summary>
	/// このウィンドウの ViewModel を取得します。
	/// </summary>
	public MainWindowViewModel ViewModel {
		get {
			return this._viewModel;
		}
	}

	/// <summary>
	/// <see cref="MainWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">このウィンドウの ViewModel。</param>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="windowManager">ウィンドウの管理サービス。</param>
	public MainWindow(MainWindowViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider, WindowManager windowManager) {
		this._viewModel = viewModel;
		this._stringProvider = stringProvider;
		this.InitializeComponent();
		MainWindowShortcuts.Register(this.MainTabView, viewModel, this.NavigationMenuControl);

		this.Title = stringProvider.GetString("App_Title");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		// グローバル通知バーの購読をウィンドウクローズ時に確実に破棄する
		viewModel.GlobalInfoBarViewModel.AddTo(this._disposable);

		// カスタムタイトルバーの設定（タブ行の全幅をドラッグ領域にし、タブやボタンなど操作できる部分は Window_Loaded 以降で除外する）
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);

		// ウィンドウ活性状態に応じた枠線の切り替え
		this.Activated += (s, e) => {
			var isDeactivated = e.WindowActivationState == WindowActivationState.Deactivated;
			this.DeactivatedBorder.Visibility = isDeactivated ? Visibility.Visible : Visibility.Collapsed;
			this.ActivatedBorder.Visibility = isDeactivated ? Visibility.Collapsed : Visibility.Visible;
		};

		this._viewModel.SelectedTab.Subscribe(tab => {
			if (tab != null && this.MainTabView.SelectedItem != tab) {
				this.MainTabView.SelectedItem = tab;
			}
		}).AddTo(this._disposable);

		this.TabDragHelper = new TabDragHelper(this, this.MainTabView, this.AppTitleBar, this.TabInsertIndicator, this.TabInsertIndicatorTransform, viewModel, windowManager).AddTo(this._disposable);

		this.Closed += (s, e) => this._disposable.Dispose();
		this.AppWindow.Closing += this.AppWindow_Closing;
		// 3 ペインとタブが操作できなくなる大きさまで縮められないようにする
		WindowSizeHelper.SetMinimumSize(this, 800, 500);

		this._viewModel.WindowActivatedCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// ウィンドウを閉じる操作を処理します。最後のウィンドウではアプリの終了処理を始め、他にウィンドウがある場合はタブの扱いを確認します。
	/// </summary>
	/// <param name="sender">対象の AppWindow。</param>
	/// <param name="args">イベント引数。</param>
	private async void AppWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args) {
		if (Application.Current is App { IsShuttingDown: true } shuttingDownApp) {
			// 終了処理が済むまではウィンドウを残し、処理中であることが分かるようにする
			args.Cancel = !shuttingDownApp.IsExiting;
			return;
		}

		if (this._isClosingConfirmed) {
			return;
		}

		var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
		var otherWindows = windowManager.GetOtherWindows(this._viewModel.WindowId);

		// 最後のウィンドウの場合は、閉じる代わりにアプリの終了処理を始める（ウィンドウは終了処理の最後に閉じる）
		if (otherWindows.Count == 0) {
			args.Cancel = true;
			(Application.Current as App)?.RequestShutdown();
			return;
		}

		// タブが0個の場合は確認せずそのまま閉じる
		if (((System.Collections.Generic.IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count == 0) {
			return;
		}

		// 非同期ダイアログで確認するため、一旦クローズをキャンセル
		args.Cancel = true;
		// 確認ダイアログの表示に失敗した場合はウィンドウを開いたままにし、利用者に通知する
		await UiActionHelper.RunSafelyAsync(async () => {
			var dialog = Ioc.Default.GetRequiredService<CloseWindowDialog>();
			dialog.XamlRoot = this.Content.XamlRoot;
			dialog.Initialize(((System.Collections.Generic.IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count, otherWindows);

			var result = await ContentDialogGuard.ShowAsync(dialog);

			if (result == ContentDialogResult.Primary) {
				// 別のウィンドウに移動（マージ）。確認している間に移動先が閉じられていたら、残っている別のウィンドウへ移す。
				// どのウィンドウも残っていなければ、このウィンドウがタブを持ったままアプリの終了処理に入る
				var targetWindowId = dialog.SelectedTargetWindowId ?? otherWindows[0].WindowId;
				if (!this._viewModel.MoveAllTabsToWindow(targetWindowId) && windowManager.GetOtherWindows(this._viewModel.WindowId) is [var remaining, ..]) {
					this._viewModel.MoveAllTabsToWindow(remaining.WindowId);
				}
				this._isClosingConfirmed = true;
				this.Close();
			} else if (result == ContentDialogResult.Secondary) {
				// 移動せず閉じる（タブを破棄）
				this._isClosingConfirmed = true;
				this.Close();
			}
			// Cancel の場合は何もしない（ウィンドウは開いたまま維持）
		}, "ウィンドウを閉じる確認");
	}

	private void MainTabView_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args) {
		if (args.Item is TabViewModel tabViewModel) {
			this._viewModel.CloseTab(tabViewModel);
		}
	}

	private void MainTabView_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this.MainTabView.SelectedItem is TabViewModel tabViewModel) {
			if (this._viewModel.SelectedTab.Value != tabViewModel) {
				this._viewModel.SelectedTab.Value = tabViewModel;
			}
		}
		this.QueueUpdateTabSeparators();
	}

	private void MainTabView_TabItemsChanged(TabView sender, Windows.Foundation.Collections.IVectorChangedEventArgs args) {
		this.QueueUpdateTabSeparators();
	}

	private void TabViewItem_Loaded(object sender, RoutedEventArgs e) {
		this.QueueUpdateTabSeparators();
		this.DispatcherQueue.TryEnqueue(this.UpdateDragRegion);
	}

	private void TabViewItem_PointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) {
		this._hoveredTabItem = sender as TabViewItem;
		this.UpdateTabSeparators();
	}

	private void TabViewItem_PointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) {
		if (ReferenceEquals(this._hoveredTabItem, sender)) {
			this._hoveredTabItem = null;
		}
		this.UpdateTabSeparators();
	}

	/// <summary>
	/// 選択状態の反映を待ってから、タブ間の区切り線の表示を更新します。
	/// </summary>
	private void QueueUpdateTabSeparators() {
		this.DispatcherQueue.TryEnqueue(this.UpdateTabSeparators);
	}

	/// <summary>
	/// 選択中・ホバー中のタブの左隣にあるタブの区切り線を隠します（タブ自身の区切り線はスタイル側で隠す）。
	/// </summary>
	private void UpdateTabSeparators() {
		var count = ((System.Collections.Generic.IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count;
		TabViewItem? previous = null;
		for (var i = 0; i < count; i++) {
			if (this.MainTabView.ContainerFromIndex(i) is not TabViewItem item) {
				previous = null;
				continue;
			}
			if (previous is not null) {
				SetTabSeparatorVisible(previous, !item.IsSelected && !ReferenceEquals(item, this._hoveredTabItem));
			}
			previous = item;
		}
		if (previous is not null) {
			SetTabSeparatorVisible(previous, true);
		}
	}

	/// <summary>
	/// タブのテンプレート内の区切り線の表示状態を設定します。
	/// </summary>
	/// <param name="item">対象のタブ。</param>
	/// <param name="visible">表示する場合は <c>true</c>。</param>
	private static void SetTabSeparatorVisible(TabViewItem item, bool visible) {
		if (item.FindDescendant("Separator") is { } separator) {
			separator.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
		}
	}

	/// <summary>
	/// Ctrl+T: 新しいタブを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void NewTabAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args) {
		this._viewModel.AddTabCommand.Execute(Unit.Default);
		args.Handled = true;
	}

	/// <summary>
	/// Ctrl+W: 選択中のタブを閉じます（タブの閉じるボタンと同じ動作）。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void CloseTabAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args) {
		if (this._viewModel.SelectedTab.Value is { } tab) {
			this._viewModel.CloseTab(tab);
			args.Handled = true;
		}
	}

	/// <summary>
	/// 選択中のタブの検索条件の ViewModel を取得します（統計ウィンドウから使用）。
	/// </summary>
	/// <returns>検索条件の ViewModel。選択中のタブがない場合は <c>null</c>。</returns>
	public SearchConditionManagerViewModel? GetSelectedSearchConditions() {
		if (this._viewModel.SelectedTab.Value is not { } tab) {
			return null;
		}
		tab.EnsureLoaded();
		return tab.Content.Value?.ViewerSelectorViewModel.SearchConditionManagerViewModel;
	}

	/// <summary>
	/// 選択中のタブで、指定した条件だけで検索するか、今の条件に足して検索し、このウィンドウを前面に出します（統計ウィンドウから使用）。
	/// 利用者の操作として扱うので、戻るで元の検索に戻れます。
	/// </summary>
	/// <param name="conditions">検索条件。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索します。</param>
	public void ShowSearchResults(IReadOnlyList<ISearchCondition> conditions, SearchConditionRowTarget? addTo) {
		var searchConditions = this.GetSelectedSearchConditions();
		if (searchConditions is null) {
			return;
		}
		searchConditions.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list =>
			SearchConditionRows.ApplyValue(list, addTo, () => conditions.Select(x => x.Copy()).ToArray()));
		this.Activate();
	}

	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this._viewModel.WindowActivatedCommand.Execute(Unit.Default);

		// フロート通知に背景コンテンツへの影を落とす
		var notificationShadow = new ThemeShadow();
		notificationShadow.Receivers.Add(this.MainTabView);
		this.GlobalInfoBarControl.Shadow = notificationShadow;
		this.GlobalInfoBarControl.Translation = new System.Numerics.Vector3(0, 0, 32);

		// タブ行をタイトルバーとして使うため、キャプションボタン等のシステム領域の幅を確保する（DPI 変更時も追従）
		this.UpdateTitleBarInsets();
		this.InitializeDragRegion();
		if (this.Content.XamlRoot is { } xamlRoot) {
			xamlRoot.Changed += (_, _) => {
				this.UpdateTitleBarInsets();
				this.UpdateDragRegion();
			};
		}
	}

	/// <summary>
	/// タブ行のドラッグ領域の更新に必要な要素を取得し、配置が変わるたびに更新されるようにします。
	/// </summary>
	private void InitializeDragRegion() {
		this._tabListView = this.MainTabView.FindDescendant("TabListView") as FrameworkElement;
		this._addTabButton = this.MainTabView.FindDescendant("AddButton") as FrameworkElement;
		if (this._addTabButton is { } addTabButton) {
			QuickToolTip.SetIsEnabled(addTabButton, true);
		}
		// タブの増減やウィンドウのサイズ変更で位置が変わる要素は、いずれかの大きさも必ず変わる
		FrameworkElement?[] elements = [this._tabListView, this._addTabButton, this.TabStripFooterRoot, this.NavigationMenuControl];
		foreach (var element in elements) {
			element?.SizeChanged += (_, _) => this.UpdateDragRegion();
		}
		// ウィンドウを狭めてタブ行が縮んでも、選択中のタブが見える位置に残るようにする
		this._tabListView?.SizeChanged += (_, _) => this.BringSelectedTabIntoView();
		this.UpdateDragRegion();
	}

	/// <summary>
	/// 選択中のタブが見えるように、タブ行をスクロールします。
	/// </summary>
	private void BringSelectedTabIntoView() {
		if (this.MainTabView.SelectedItem is { } selected && this.MainTabView.ContainerFromItem(selected) is TabViewItem item) {
			item.StartBringIntoView();
		}
	}

	/// <summary>
	/// タブ行のドラッグ領域を更新します。
	/// タブ行の全幅（<see cref="AppTitleBar"/>）をドラッグ領域とし、タブ・タブ追加ボタン・メニューの部分だけ操作できるようにします。
	/// タブより上の余白はタブの上でもドラッグできるよう、操作できる部分から外します。
	/// </summary>
	private void UpdateDragRegion() {
		if (this.Content.XamlRoot is not { } xamlRoot) {
			return;
		}
		var scale = xamlRoot.RasterizationScale;
		if (scale <= 0) {
			return;
		}

		// ドラッグ領域の高さをタブ行の高さに合わせる
		var stripBottom = Math.Max(GetWindowBounds(this._tabListView)?.Bottom ?? 0, GetWindowBounds(this.TabStripFooterRoot)?.Bottom ?? 0);
		if (stripBottom > 0 && Math.Abs(this.AppTitleBar.Height - stripBottom) > 0.5) {
			this.AppTitleBar.Height = stripBottom;
		}

		// タブ本体より上の余白はドラッグできるよう、操作できる部分の上端をタブ本体の上端にそろえる
		var tabTop = this.GetTabBodyTop();
		FrameworkElement?[] interactiveElements = [this._tabListView, this._addTabButton, this.NavigationMenuControl];
		var passthroughRects = new List<RectInt32>();
		foreach (var element in interactiveElements) {
			if (GetWindowBounds(element) is not { } bounds) {
				continue;
			}
			var top = Math.Max(bounds.Top, tabTop);
			if (bounds.Bottom <= top) {
				continue;
			}
			passthroughRects.Add(new RectInt32(
				(int)Math.Round(bounds.Left * scale),
				(int)Math.Round(top * scale),
				(int)Math.Round(bounds.Width * scale),
				(int)Math.Round((bounds.Bottom - top) * scale)));
		}
		InputNonClientPointerSource.GetForWindowId(this.AppWindow.Id).SetRegionRects(NonClientRegionKind.Passthrough, [.. passthroughRects]);
	}

	/// <summary>
	/// タブ本体（タブのテンプレートの TabContainer）のウィンドウ内での上端（DIP）を取得します。
	/// </summary>
	/// <returns>タブ本体の上端。タブがまだ表示されていない場合は、タブ一覧の上端に既定の余白を足した値。</returns>
	private double GetTabBodyTop() {
		var count = ((IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count;
		for (var i = 0; i < count; i++) {
			if (this.MainTabView.ContainerFromIndex(i) is TabViewItem item
				&& item.FindDescendant("TabContainer") is FrameworkElement tabBody
				&& GetWindowBounds(tabBody) is { } bounds) {
				return bounds.Top;
			}
		}
		return (GetWindowBounds(this._tabListView)?.Top ?? 0) + TabStripTopDragHeight;
	}

	/// <summary>
	/// 要素のウィンドウ内での範囲（DIP）を取得します。
	/// </summary>
	/// <param name="element">対象の要素。</param>
	/// <returns>要素の範囲。表示されていない場合は <c>null</c>。</returns>
	private static Rect? GetWindowBounds(FrameworkElement? element) {
		if (element is null || element.Visibility != Visibility.Visible || element.ActualWidth <= 0 || element.ActualHeight <= 0) {
			return null;
		}
		return element.TransformToVisual(null).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
	}

	/// <summary>
	/// タイトルバーの左右にあるシステム領域（キャプションボタンなど）の幅を、タブ行の余白に反映します。
	/// 幅が取得できない場合は XAML の既定値のままにします。
	/// </summary>
	private void UpdateTitleBarInsets() {
		var scale = this.Content.XamlRoot?.RasterizationScale ?? 1.0;
		if (scale <= 0) {
			return;
		}
		var titleBar = this.AppWindow.TitleBar;
		if (titleBar.RightInset > 0) {
			this.TitleBarRightInsetColumn.Width = new GridLength(titleBar.RightInset / scale);
		}
		this.TitleBarLeftInset.Padding = new Thickness(titleBar.LeftInset / scale, 0, 0, 0);
	}

	private async void TabHeader_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e) {
		if (sender is FrameworkElement fe && fe.DataContext is TabViewModel tabViewModel) {
			// await の後では既定処理を止められないため、先に処理済みにする
			e.Handled = true;
			await UiActionHelper.RunSafelyAsync(() => this.ShowRenameTabDialogAsync(tabViewModel), "タブ名の変更");
		}
	}

	private async void TabViewItem_KeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e) {
		if (e.Key == Windows.System.VirtualKey.F2) {
			if (sender is FrameworkElement fe && fe.DataContext is TabViewModel tabViewModel) {
				// await の後では既定処理を止められないため、先に処理済みにする
				e.Handled = true;
				await UiActionHelper.RunSafelyAsync(() => this.ShowRenameTabDialogAsync(tabViewModel), "タブ名の変更");
			}
		}
	}

	private async Task ShowRenameTabDialogAsync(TabViewModel tabViewModel) {
		var dialog = Ioc.Default.GetRequiredService<TabRenameDialog>();
		dialog.XamlRoot = this.Content.XamlRoot;
		dialog.Initialize(tabViewModel.TabState.DisplayName.Value);

		var result = await ContentDialogGuard.ShowAsync(dialog);
		if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(dialog.ResultText)) {
			tabViewModel.TabState.DisplayName.Value = dialog.ResultText;
		}
	}

	/// <summary>
	/// タブの移動先であることを示す黄色の枠線の表示を切り替えます。
	/// </summary>
	/// <param name="highlight">表示する場合は <c>true</c></param>
	public void HighlightBorder(bool highlight) {
		this.MoveTargetBorder.Visibility = highlight ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// タブのメニューが閉じたとき、移動先を示す枠線を消します。
	/// 項目を選んだときや Esc で閉じたときは、項目からポインターが外れたことが通知されないため。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void TabContextFlyout_Closed(object? sender, object e) {
		Ioc.Default.GetRequiredService<WindowManager>().UnhighlightAllWindows();
	}

	private void TabContextFlyout_Opening(object sender, object e) {
		if (sender is MenuFlyout flyout) {
			var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
			var currentWindowId = this._viewModel.WindowId;
			var otherWindows = windowManager.GetOtherWindows(currentWindowId);
			var canMove = (this._viewModel.Tabs as System.Collections.Generic.IReadOnlyList<TabViewModel>).Count > 1;

			var openInNewWindowItem = flyout.Items.OfType<MenuFlyoutItem>().FirstOrDefault(x => x.Name == "OpenInNewWindowItem");
			var moveToWindowSubItem = flyout.Items.OfType<MenuFlyoutSubItem>().FirstOrDefault(x => x.Name == "MoveToWindowSubItem");
			var renameTabItem = flyout.Items.OfType<MenuFlyoutItem>().FirstOrDefault(x => x.Name == "RenameTabItem");
			var closeTabItem = flyout.Items.OfType<MenuFlyoutItem>().FirstOrDefault(x => x.Name == "CloseTabItem");

			renameTabItem?.Text = this._stringProvider.GetString("TabViewModel_RenameTab");
			closeTabItem?.Text = this._stringProvider.GetString("TabViewModel_CloseTab");

			if (otherWindows.Count == 0) {
				// ウィンドウが1つのみの場合
				if (openInNewWindowItem != null) {
					openInNewWindowItem.Visibility = Visibility.Visible;
					openInNewWindowItem.Text = this._stringProvider.GetString("TabViewModel_MoveToNewWindow");
					openInNewWindowItem.IsEnabled = canMove;
				}
				moveToWindowSubItem?.Visibility = Visibility.Collapsed;
			} else {
				// 他にウィンドウがある場合
				openInNewWindowItem?.Visibility = Visibility.Collapsed;
				if (moveToWindowSubItem != null) {
					moveToWindowSubItem.Visibility = Visibility.Visible;
					moveToWindowSubItem.Text = this._stringProvider.GetString("TabViewModel_MoveToAnotherWindow");
					moveToWindowSubItem.Items.Clear();

					// "新しいウィンドウ" 項目を追加
					var newWindowItem = new MenuFlyoutItem {
						Text = this._stringProvider.GetString("TabViewModel_NewWindow"),
						IsEnabled = canMove
					};
					newWindowItem.Click += this.OpenInNewWindow_Click;
					moveToWindowSubItem.Items.Add(newWindowItem);

					// セパレーター
					moveToWindowSubItem.Items.Add(new MenuFlyoutSeparator());

					// 既存のウィンドウリスト
					foreach (var (windowId, tabName, tabCount) in otherWindows) {
						string itemText;
						if (tabCount <= 1) {
							itemText = tabName;
						} else {
							itemText = this._stringProvider.GetPluralString("TabViewModel_OtherTabsFormat", tabCount - 1, tabName, tabCount - 1);
						}

						var item = new MenuFlyoutItem {
							Text = itemText,
							Tag = windowId
						};
						item.Click += this.MoveToExistingWindow_Click;
						item.PointerEntered += (s, e) => this.MoveWindowMenuItem_PointerEntered(s, windowId);
						item.PointerExited += (s, e) => this.MoveWindowMenuItem_PointerExited(s, windowId);
						moveToWindowSubItem.Items.Add(item);
					}
				}
			}
		}
	}

	private async void RenameTab_Click(object sender, RoutedEventArgs e) {
		if (sender is MenuFlyoutItem menuItem && menuItem.DataContext is TabViewModel tabViewModel) {
			await UiActionHelper.RunSafelyAsync(() => this.ShowRenameTabDialogAsync(tabViewModel), "タブ名の変更");
		}
	}

	private void CloseTab_Click(object sender, RoutedEventArgs e) {
		if (sender is MenuFlyoutItem menuItem && menuItem.DataContext is TabViewModel tabViewModel) {
			this._viewModel.CloseTab(tabViewModel);
		}
	}

	private void OpenInNewWindow_Click(object sender, RoutedEventArgs e) {
		if (sender is MenuFlyoutItem menuItem && menuItem.DataContext is TabViewModel tabViewModel) {
			var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
			var currentWindowId = this._viewModel.WindowId;
			var tabId = tabViewModel.TabState.TabId;
			this._viewModel.DetachTab(tabViewModel);
			windowManager.MoveTabToNewWindow(tabId, currentWindowId);
		}
	}

	private void MoveToExistingWindow_Click(object sender, RoutedEventArgs e) {
		if (sender is MenuFlyoutItem menuItem && menuItem.Tag is Guid targetWindowId) {
			var tabViewModel = this.GetTabContextFromFlyout(menuItem);
			if (tabViewModel != null) {
				// 移動先のタブの末尾へ移す
				this._viewModel.MoveTabToWindow(tabViewModel.TabState.TabId, targetWindowId, int.MaxValue);
			}
		}
	}

	private TabViewModel? GetTabContextFromFlyout(FrameworkElement element) {
		// MenuFlyoutItemのDataContextはTabViewItemのDataContext（TabViewModel）
		if (element.DataContext is TabViewModel tc) {
			return tc;
		}
		return null;
	}


	/// <summary>
	/// メニュー項目にマウスがホバーしたときに、対応するウィンドウのボーダーをハイライトする。
	/// ユーザーが移動先を視認できるようにするためのハンドラ。
	/// </summary>
	/// <param name="sender">イベント発信元のMenuFlyoutItem</param>
	/// <param name="targetWindowId">ホバーされたウィンドウID</param>
	private void MoveWindowMenuItem_PointerEntered(object sender, Guid targetWindowId) {
		var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
		windowManager.HighlightWindow(targetWindowId);
	}

	/// <summary>
	/// メニュー項目からマウスがホバーを外れたときに、対応するウィンドウのボーダーハイライトを解除する。
	/// </summary>
	/// <param name="sender">イベント発信元のMenuFlyoutItem</param>
	/// <param name="targetWindowId">ホバーを外れたウィンドウID</param>
	private void MoveWindowMenuItem_PointerExited(object sender, Guid targetWindowId) {
		var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
		windowManager.UnhighlightWindow(targetWindowId);
	}

}