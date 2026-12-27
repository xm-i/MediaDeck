using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// メンテナンス画面の、未使用のサムネイルの削除の区画。
/// </summary>
public sealed partial class UnusedThumbnailSection : UnusedThumbnailSectionUserControl {
	/// <summary>
	/// <see cref="UnusedThumbnailSection"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UnusedThumbnailSection() {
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
	/// 文字列が空でないときだけ表示します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列</param>
	/// <returns>空でない場合は Visible</returns>
	public static Visibility VisibleIfText(string? value) {
		return HasText(value) ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 確認してから、見つかっている未使用のサムネイルを削除します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void DeleteButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_DeleteUnusedThumbnailsDialog_Title",
				_ => vm.DeleteConfirmationText,
				"DialogButton_Delete")) {
				await vm.DeleteAsync();
			}
		}, "未使用のサムネイルの削除");
	}
}

/// <summary>
/// UnusedThumbnailSection の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class UnusedThumbnailSectionUserControl : UserControlBase<UnusedThumbnailMaintenanceViewModel>;