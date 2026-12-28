using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Preferences;
using MediaDeck.Views.Help;
using MediaDeck.Views.Preferences;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.StatusPanes;

/// <summary>
/// ステータスバーを表示するユーザーコントロール
/// </summary>
public sealed partial class StatusBarPane {
	public StatusBarPane() {
		this.InitializeComponent();
	}

	private void ViewerModeSegmented_SelectionChanged(object sender, Microsoft.UI.Xaml.Controls.SelectionChangedEventArgs e) {
		if (this.ViewModel == null) {
			return;
		}

		if (e.AddedItems.Count != 1 || e.AddedItems[0] is not ViewerPaneViewModelBase selectedViewerPane) {
			return;
		}

		this.ViewModel.ViewerSelector.SelectedViewerPane.Value = selectedViewerPane;
	}

	/// <summary>
	/// エラー件数バッジがクリックされたときに、ログコンソールを開きます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void LogErrorsButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<LogConsoleWindow>(this);
	}

	/// <summary>
	/// 表示メニューの「表示する項目を選ぶ」がクリックされたときに、設定の「表示する項目」ページを開きます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void DisplayItemsMenuItem_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<ConfigWindow>(
			this,
			window => window.ViewModel.SelectPage(ConfigPageKind.DisplayItems));
	}
}

/// <summary>
/// StatusBarPaneの基底クラス。UserControlBaseを介してViewModelプロパティを提供します。
/// </summary>
public abstract class StatusBarPaneUserControl : UserControlBase<StatusBarViewModel>;