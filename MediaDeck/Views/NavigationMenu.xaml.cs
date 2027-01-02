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

public sealed partial class NavigationMenu {
	private readonly IWindowService _windowService;

	public NavigationMenu() {
		this.InitializeComponent();
		this._windowService = Ioc.Default.GetRequiredService<IWindowService>();
		this.Loaded += this.NavigationMenu_Loaded;
		// 実際のキー入力は MainWindowShortcuts で受け取るため、メニューにはキーの表示だけを付ける
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		this.ConfigMenuItem.KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "Ctrl ,");
		this.ShortcutsMenuItem.KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "F1");
	}

	private void NavigationMenu_Loaded(object sender, RoutedEventArgs e) {
		if (this.ViewModel == null) {
			return;
		}
		this.ViewModel.HasUnprocessedChanges.Subscribe(hasChanges => {
			this.DispatcherQueue?.TryEnqueue(() => {
				if (hasChanges) {
					this.NotificationPulseStoryboard.Begin();
				} else {
					this.NotificationPulseStoryboard.Stop();
				}
			});
		})
			.AddTo(this.ViewModel.CompositeDisposable);
	}

	/// <summary>
	/// メニュー項目やボタンの Tag に応じて、対応する画面を開きます。
	/// </summary>
	/// <param name="sender">クリックされたメニュー項目またはボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void NavigationItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: string tag }) {
			this.OpenWindow(tag);
		}
	}

	/// <summary>
	/// 名前に応じて、対応する画面を開きます。「Exit」ではアプリを終了します。
	/// </summary>
	/// <param name="tag">画面の名前（メニュー項目の Tag と同じ）。</param>
	public void OpenWindow(string tag) {
		if (tag == "Exit") {
			(Application.Current as App)?.RequestShutdown();
			return;
		}

		switch (tag) {
			case "TagManager":
				this._windowService.ActivateCentered<TagManagerWindow>(this);
				break;
			case "CustomPropertyManager":
				this._windowService.ActivateCentered<CustomPropertyManagerWindow>(this);
				break;
			case "FolderManager":
				this._windowService.ActivateCentered<FolderManagerWindow>(this);
				break;
			case "DuplicateDetector":
				this._windowService.ActivateCentered<DuplicateDetectorWindow>(this);
				break;
			case "Statistics":
				this.OpenStatisticsWindow();
				break;
			case "WebViewer":
				this._windowService.ActivateCentered<WebViewerWindow>(this);
				break;
			case "Maintenance":
				this._windowService.ActivateCentered<MaintenanceWindow>(this);
				break;
			case "Config":
				this._windowService.ActivateCentered<ConfigWindow>(this);
				break;
			case "Shortcuts":
				this._windowService.ActivateCentered<ShortcutsWindow>(this);
				break;
			case "About":
				this._windowService.ActivateCentered<AboutWindow>(this);
				break;
			case "License":
				this._windowService.ActivateCentered<LicenseWindow>(this);
				break;
			case "Feedback":
				this._windowService.ActivateCentered<FeedbackWindow>(this);
				break;
			case "LogConsole":
				this._windowService.ActivateCentered<LogConsoleWindow>(this);
				break;
		}
	}

	/// <summary>
	/// 統計ウィンドウを開きます。件数をクリックしたときは、このメニューのあるメインウィンドウで検索します。
	/// </summary>
	private void OpenStatisticsWindow() {
		var mainWindow = Ioc.Default.GetRequiredService<WindowManager>().GetWindowFromElement(this) as MainWindow;
		this._windowService.ActivateCentered<StatisticsWindow>(this, window => {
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