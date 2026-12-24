using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.StatusPanes;
using MediaDeck.Views.Thumbnails;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.StatusPanes;

/// <summary>
/// バックグラウンドタスクの状態をステータスバーに表示するユーザーコントロール。
/// </summary>
public sealed partial class BackgroundTasksStatusIndicator {
	public BackgroundTasksStatusIndicator() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 詳しい進み具合の画面を開くボタンがクリックされたときに、一括サムネイル再生成ウィンドウで処理中または直前の実行を表示する。
	/// 詳しい画面があるタスクはサムネイルの再生成だけのため、項目は区別しない。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void OpenDetailButton_Click(object sender, RoutedEventArgs e) {
		this.TasksFlyout.Hide();
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<BulkThumbnailRegenerationWindow>(this, window => window.ViewModel.ShowCurrentRun());
	}

	/// <summary>
	/// bool値を表示状態に変換する。
	/// </summary>
	/// <param name="value">表示するかどうか</param>
	/// <returns>変換後の表示状態</returns>
	private Visibility ToVisibility(bool value) {
		return value ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// bool値を反転した表示状態に変換する。
	/// </summary>
	/// <param name="value">非表示にするかどうか</param>
	/// <returns>変換後の表示状態</returns>
	private Visibility ToInverseVisibility(bool value) {
		return value ? Visibility.Collapsed : Visibility.Visible;
	}
}

/// <summary>
/// BackgroundTasksStatusIndicatorの基底クラス。
/// </summary>
public abstract class BackgroundTasksStatusIndicatorUserControl : UserControlBase<BackgroundTasksViewModel>;