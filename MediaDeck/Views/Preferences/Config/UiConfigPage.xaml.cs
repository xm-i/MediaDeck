using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// UI設定ページ。
/// </summary>
public sealed partial class UiConfigPage : UiConfigPageBase {
	/// <summary>
	/// <see cref="UiConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UiConfigPage() {
		this.InitializeComponent();
	}

	/// <summary>
	/// メンテナンス画面を、閲覧履歴のタブを選んだ状態で開きます。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenMaintenanceButton_Click(object sender, RoutedEventArgs e) {
		var windowService = Ioc.Default.GetRequiredService<IWindowService>();
		windowService.ActivateCentered<MaintenanceWindow>(
			windowService.GetOpenSubWindow<ConfigWindow>(),
			window => window.ViewModel.SelectTab(MaintenanceTab.ViewHistory));
	}
}

/// <summary>
/// UiConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class UiConfigPageBase : PageBase<UiConfigPageViewModel>;