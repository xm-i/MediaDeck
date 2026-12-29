using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels;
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
		if (sender is not FrameworkElement { Tag: string tag }) {
			return;
		}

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