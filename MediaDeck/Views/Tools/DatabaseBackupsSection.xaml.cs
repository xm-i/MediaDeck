using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// メンテナンス画面の、データベースのバックアップの作成・一覧・復元・削除の区画。
/// </summary>
public sealed partial class DatabaseBackupsSection : DatabaseBackupsSectionUserControl {
	/// <summary>
	/// <see cref="DatabaseBackupsSection"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DatabaseBackupsSection() {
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
	/// 一覧の読み込み中か、バックアップの操作中かどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="isLoading">一覧の読み込み中かどうか</param>
	/// <param name="isBusy">バックアップの操作中かどうか</param>
	/// <returns>どちらかの場合は true</returns>
	public static bool IsWorking(bool isLoading, bool isBusy) {
		return isLoading || isBusy;
	}

	/// <summary>
	/// 新しい操作を受け付けられるかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="isBusy">バックアップの操作中かどうか</param>
	/// <returns>操作中でない場合は true</returns>
	public static bool IsIdle(bool isBusy) {
		return !isBusy;
	}

	/// <summary>
	/// 確認してから、行のバックアップの復元を予約し、アプリを再起動します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void RestoreButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: DatabaseBackupItem item } || this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_RestoreBackupDialog_Title",
				stringProvider => stringProvider.GetString("Maintenance_RestoreBackupDialog_ContentFormat", item.CreatedAtText),
				"Maintenance_RestoreBackupDialog_PrimaryButton")
				&& await vm.ReserveRestoreAsync(item)) {
				(Application.Current as App)?.RequestRestart();
			}
		}, "データベースのバックアップの復元");
	}

	/// <summary>
	/// 確認してから、行のバックアップを削除します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void DeleteButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: DatabaseBackupItem item } || this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_DeleteBackupDialog_Title",
				stringProvider => stringProvider.GetString("Maintenance_DeleteBackupDialog_ContentFormat", item.CreatedAtText, item.FileSizeText),
				"DialogButton_MoveToRecycleBin")) {
				await vm.DeleteAsync(item);
			}
		}, "データベースのバックアップの削除");
	}
}

/// <summary>
/// DatabaseBackupsSection の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DatabaseBackupsSectionUserControl : UserControlBase<DatabaseBackupsViewModel>;