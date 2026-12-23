using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tools;

/// <summary>
/// メンテナンス画面の、データベース更新前のバックアップの一覧と削除の区画。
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
	/// 確認してから、行のバックアップを削除します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void DeleteButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: DatabaseBackupItem item } || this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await this.ConfirmDeleteAsync(item)) {
				await vm.DeleteAsync(item);
			}
		}, "データベースのバックアップの削除");
	}

	/// <summary>
	/// 削除の確認ダイアログを表示します。Enter で誤って実行しないよう、既定のボタンはキャンセルにします。
	/// </summary>
	/// <param name="item">削除するバックアップの行。</param>
	/// <returns>削除が選ばれた場合は <c>true</c>。</returns>
	private async Task<bool> ConfirmDeleteAsync(DatabaseBackupItem item) {
		if (this.XamlRoot is null) {
			return false;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var dialog = new ContentDialog {
			XamlRoot = this.XamlRoot,
			Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
			Title = stringProvider.GetString("Maintenance_DeleteBackupDialog_Title"),
			Content = stringProvider.GetString("Maintenance_DeleteBackupDialog_ContentFormat", item.CreatedAtText, item.FileSizeText),
			PrimaryButtonText = stringProvider.GetString("DialogButton_MoveToRecycleBin"),
			CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
			DefaultButton = ContentDialogButton.Close,
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}

/// <summary>
/// DatabaseBackupsSection の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DatabaseBackupsSectionUserControl : UserControlBase<DatabaseBackupsViewModel>;