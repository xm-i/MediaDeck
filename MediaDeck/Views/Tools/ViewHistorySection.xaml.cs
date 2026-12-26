using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// メンテナンス画面の、閲覧履歴の消去の区画。
/// </summary>
public sealed partial class ViewHistorySection : ViewHistorySectionUserControl {
	/// <summary>
	/// <see cref="ViewHistorySection"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ViewHistorySection() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 文字列が空でないかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列</param>
	/// <returns>空でない場合は true</returns>
	public static bool HasText(string? value) {
		return !string.IsNullOrEmpty(value);
	}

	/// <summary>
	/// 新しい操作を受け付けられるかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="isBusy">消去している途中かどうか</param>
	/// <returns>途中でない場合は true</returns>
	public static bool IsIdle(bool isBusy) {
		return !isBusy;
	}

	/// <summary>
	/// 確認してから、閲覧履歴をすべて消去します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void ClearButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_ClearViewHistoryDialog_Title",
				stringProvider => stringProvider.GetString("Maintenance_ClearViewHistoryDialog_Content"),
				"Maintenance_ClearViewHistoryDialog_PrimaryButton")) {
				await vm.ClearAsync();
			}
		}, "閲覧履歴の消去");
	}
}

/// <summary>
/// ViewHistorySection の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ViewHistorySectionUserControl : UserControlBase<ViewHistoryMaintenanceViewModel>;