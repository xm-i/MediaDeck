using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.FolderManager;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.FolderManager;

/// <summary>
/// フォルダ一覧の管理（登録・削除・スキャン）を行うビュー。
/// </summary>
public sealed partial class FolderManagerView {
	/// <summary>ダイアログ表示用親ウィンドウを取得または設定します。</summary>
	public Window? ParentWindow {
		get;
		set;
	}

	/// <summary>
	/// <see cref="FolderManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderManagerView() {
		this.InitializeComponent();
	}

	private async void AddFolderButton_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.PickAndAddFolderAsync, "フォルダーの追加");
	}

	private async void RemoveFolderButton_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.ConfirmAndRemoveFolderAsync, "フォルダーの登録解除");
	}

	private async void AddExcludedFolderButton_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.PickAndAddExcludedFolderAsync, "除外するフォルダーの追加");
	}

	/// <summary>
	/// フォルダー選択ダイアログを表示し、選択されたフォルダー（複数可）を、選択中の登録フォルダーのスキャンから除外します。
	/// </summary>
	private async Task PickAndAddExcludedFolderAsync() {
		// ダイアログを開いている間に選択が変わっても、開いたときのフォルダーに追加する
		if (this.ViewModel?.SelectedFolder.Value is not FolderViewModel target) {
			return;
		}
		var filePickerService = Ioc.Default.GetRequiredService<IFilePickerService>();
		var folderPaths = await filePickerService.PickFoldersAsync(target.FolderPath, this.ParentWindow);
		if (folderPaths.Count == 0) {
			return;
		}
		target.AddExcludedFoldersCommand.Execute(folderPaths);
	}

	/// <summary>
	/// フォルダー選択ダイアログを表示し、選択されたフォルダーを管理対象に追加します。
	/// </summary>
	private async Task PickAndAddFolderAsync() {
		if (this.ViewModel is null) {
			return;
		}
		var filePickerService = Ioc.Default.GetRequiredService<IFilePickerService>();
		var folderPath = await filePickerService.PickFolderAsync(this.ParentWindow);
		if (string.IsNullOrWhiteSpace(folderPath)) {
			return;
		}
		this.ViewModel.AddFolderCommand.Execute(folderPath);
	}

	/// <summary>
	/// 削除確認ダイアログを表示し、承認された場合は選択中のフォルダーを管理対象から外します。
	/// </summary>
	private async Task ConfirmAndRemoveFolderAsync() {
		if (this.ViewModel?.SelectedFolder.Value is not FolderViewModel target) {
			return;
		}

		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var dialog = new ContentDialog {
			XamlRoot = this.Content.XamlRoot,
			Title = stringProvider.GetString("FolderManager_DeleteConfirmation_Title"),
			Content = stringProvider.GetString("FolderManager_DeleteConfirmation_Content"),
			// ディスク上のフォルダは削除せず登録を解除するだけなので、「削除」ではなく専用の文言を使う
			PrimaryButtonText = stringProvider.GetString("FolderManager_DeleteConfirmation_PrimaryButton"),
			CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
			// 誤って登録を解除しないよう、既定のボタンはキャンセルにする
			DefaultButton = ContentDialogButton.Close
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);

		var result = await ContentDialogGuard.ShowAsync(dialog);

		if (result != ContentDialogResult.Primary) {
			return;
		}
		this.ViewModel.RemoveFolderCommand.Execute(target);
	}
}

/// <summary>
/// フォルダマネージャ View の基底コントロール。
/// </summary>
public abstract class FolderManagerViewUserControl : UserControlBase<FolderManagerViewModel>;