using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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
	/// <param name="isBusy">処理中かどうか</param>
	/// <returns>処理中でない場合は true</returns>
	public static bool IsIdle(bool isBusy) {
		return !isBusy;
	}

	/// <summary>
	/// 確認してから、閲覧履歴をすべて消去します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void ClearViewHistoryButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await this.ConfirmClearViewHistoryAsync()) {
				await vm.ClearViewHistoryAsync();
			}
		}, "閲覧履歴の消去");
	}

	/// <summary>
	/// 閲覧履歴の消去を確認するダイアログを表示します。Enter で誤って実行しないよう、既定のボタンはキャンセルにします。
	/// </summary>
	/// <returns>消去が選ばれた場合は <c>true</c>。</returns>
	private async Task<bool> ConfirmClearViewHistoryAsync() {
		if (this.XamlRoot is null) {
			return false;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var dialog = new ContentDialog {
			XamlRoot = this.XamlRoot,
			Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
			Title = stringProvider.GetString("UiConfigPage_ClearViewHistoryDialog_Title"),
			Content = stringProvider.GetString("UiConfigPage_ClearViewHistoryDialog_Content"),
			PrimaryButtonText = stringProvider.GetString("UiConfigPage_ClearViewHistoryDialog_PrimaryButton"),
			CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
			DefaultButton = ContentDialogButton.Close,
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}

/// <summary>
/// UiConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class UiConfigPageBase : PageBase<UiConfigPageViewModel>;