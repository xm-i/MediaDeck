using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Services;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Help;
using MediaDeck.Views.CustomProperties;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Help;
using MediaDeck.Views.Preferences;
using MediaDeck.Views.Tags;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views;

/// <summary>
/// 左下アクティビティバーに表示する通知アイコンと歯車メニューのコントロール。
/// </summary>
public sealed partial class NavigationMenu {
	private readonly IWindowService _windowService;
	private readonly SerialDisposable _unprocessedChangesSubscription = new();

	/// <summary>
	/// <see cref="NavigationMenu"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public NavigationMenu() {
		this.InitializeComponent();
		this._windowService = Ioc.Default.GetRequiredService<IWindowService>();
		this.Loaded += this.NavigationMenu_Loaded;
		this.Unloaded += this.NavigationMenu_Unloaded;
		// 実際のキー入力は MainWindowShortcuts で受け取るため、メニューにはキーの表示だけを付ける
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		this.ConfigMenuItem.KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "Ctrl ,");
		this.ShortcutsMenuItem.KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "F1");
	}

	/// <summary>
	/// 表示開始時に、未処理のファイル変更状態の購読を開始します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void NavigationMenu_Loaded(object sender, RoutedEventArgs e) {
		this.SubscribeUnprocessedChanges(this.ViewModel);
	}

	/// <summary>
	/// 表示終了時に、購読の解除とアニメーションの停止を行います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void NavigationMenu_Unloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this._unprocessedChangesSubscription.Disposable = null;
		this.NotificationPulseStoryboard.Stop();
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(NavigationMenuViewModel? oldViewModel, NavigationMenuViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.SubscribeUnprocessedChanges(newViewModel);
	}

	/// <summary>
	/// 未処理のファイル変更状態の購読を管理します。表示中のみ購読し、非表示時や ViewModel がない場合は解除してアニメーションを停止します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeUnprocessedChanges(NavigationMenuViewModel? viewModel) {
		if (viewModel is null || !this.IsLoaded) {
			this._unprocessedChangesSubscription.Disposable = null;
			this.NotificationPulseStoryboard.Stop();
			return;
		}
		this._unprocessedChangesSubscription.Disposable = viewModel.HasUnprocessedChanges.Subscribe(this.UpdatePulseAnimation);
	}

	/// <summary>
	/// 未処理のファイル変更の有無に応じて、同期通知アイコンのパルスアニメーションを切り替えます。
	/// </summary>
	/// <param name="hasChanges">未処理の変更が存在する場合は <c>true</c>。</param>
	private void UpdatePulseAnimation(bool hasChanges) {
		this.DispatcherQueue?.TryEnqueue(() => {
			if (!this.IsLoaded) {
				return;
			}
			if (hasChanges) {
				this.NotificationPulseStoryboard.Begin();
			} else {
				this.NotificationPulseStoryboard.Stop();
			}
		});
	}

	/// <summary>
	/// メニュー項目やボタンの Tag に応じて、対応する画面を開きます。
	/// </summary>
	/// <param name="sender">クリックされたメニュー項目またはボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void NavigationItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: string tag }) {
			OpenWindow(this, tag);
		}
	}

	/// <summary>
	/// 名前に応じて、対応する画面を開きます。「Exit」ではアプリを終了します。
	/// </summary>
	/// <param name="anchor">開くウィンドウの基準位置となる要素。</param>
	/// <param name="tag">画面の名前（メニュー項目の Tag と同じ）。</param>
	public static void OpenWindow(FrameworkElement anchor, string tag) {
		if (tag == "Exit") {
			(Application.Current as App)?.RequestShutdown();
			return;
		}

		var windowService = Ioc.Default.GetRequiredService<IWindowService>();
		switch (tag) {
			case "TagManager":
				windowService.ActivateCentered<TagManagerWindow>(anchor);
				break;
			case "CustomPropertyManager":
				windowService.ActivateCentered<CustomPropertyManagerWindow>(anchor);
				break;
			case "FolderManager":
				windowService.ActivateCentered<FolderManagerWindow>(anchor);
				break;
			case "AnnotationImport":
				windowService.ActivateCentered<AnnotationImportWindow>(anchor, window => window.ViewModel.Initialize(null));
				break;
			case "DuplicateDetector":
				windowService.ActivateCentered<DuplicateDetectorWindow>(anchor);
				break;
			case "Statistics":
				OpenStatisticsWindow(anchor, windowService);
				break;
			case "WebViewer":
				windowService.ActivateCentered<WebViewerWindow>(anchor);
				break;
			case "Maintenance":
				windowService.ActivateCentered<MaintenanceWindow>(anchor);
				break;
			case "Config":
				windowService.ActivateCentered<ConfigWindow>(anchor);
				break;
			case "Shortcuts":
				windowService.ActivateCentered<ShortcutsWindow>(anchor);
				break;
			case "About":
				windowService.ActivateCentered<AboutWindow>(anchor);
				break;
			case "License":
				windowService.ActivateCentered<LicenseWindow>(anchor);
				break;
			case "Feedback":
				windowService.ActivateCentered<FeedbackWindow>(anchor);
				break;
			case "LogConsole":
				windowService.ActivateCentered<LogConsoleWindow>(anchor);
				break;
		}
	}

	/// <summary>
	/// 統計ウィンドウを開きます。件数をクリックしたときは、基準要素のあるメインウィンドウで検索します。
	/// </summary>
	/// <param name="anchor">開くウィンドウの基準位置となる要素。</param>
	/// <param name="windowService">ウィンドウを開くサービス。</param>
	private static void OpenStatisticsWindow(FrameworkElement anchor, IWindowService windowService) {
		var mainWindow = Ioc.Default.GetRequiredService<WindowManager>().GetWindowFromElement(anchor) as MainWindow;
		windowService.ActivateCentered<StatisticsWindow>(anchor, window => {
			if (mainWindow is not null) {
				window.SearchHandler = mainWindow.ShowSearchResults;
				window.SearchConditionsProvider = mainWindow.GetSelectedSearchConditions;
			}
		});
	}

	private void UpdateNotificationButton_Click(object sender, RoutedEventArgs e) {
		this._windowService.ActivateCentered<UpdateNotificationWindow>(this);
	}

	private void SyncNotificationButton_Click(object sender, RoutedEventArgs e) {
		this._windowService.ActivateCentered<FileChangeSyncWindow>(this);
	}
}


public abstract class NavigationMenuUserControl : UserControlBase<NavigationMenuViewModel>;