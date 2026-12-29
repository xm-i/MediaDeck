using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 元に戻しにくい操作の前に、実行してよいかを確認するダイアログを表示するヘルパークラス。
/// </summary>
public static class ConfirmationDialogHelper {
	/// <summary>
	/// 確認ダイアログを表示します。Enter で誤って実行しないよう、既定のボタンはキャンセルにします。
	/// </summary>
	/// <param name="xamlRoot">表示先の XamlRoot。画面に表示されていない場合は <c>null</c>。</param>
	/// <param name="titleKey">タイトルのリソースキー。</param>
	/// <param name="createContent">文字列プロバイダーから本文を作る関数。</param>
	/// <param name="primaryButtonKey">実行するボタンのリソースキー。</param>
	/// <returns>実行が選ばれた場合は <c>true</c>。</returns>
	public static Task<bool> ConfirmAsync(XamlRoot? xamlRoot, string titleKey, Func<IStringProvider, string> createContent, string primaryButtonKey) {
		return ConfirmAsync(xamlRoot, titleKey, [], createContent, primaryButtonKey);
	}

	/// <summary>
	/// タイトルに名前などを入れて、確認ダイアログを表示します。Enter で誤って実行しないよう、既定のボタンはキャンセルにします。
	/// </summary>
	/// <param name="xamlRoot">表示先の XamlRoot。画面に表示されていない場合は <c>null</c>。</param>
	/// <param name="titleKey">タイトルのリソースキー。</param>
	/// <param name="titleArguments">タイトルに入れる値。</param>
	/// <param name="createContent">文字列プロバイダーから本文を作る関数。</param>
	/// <param name="primaryButtonKey">実行するボタンのリソースキー。</param>
	/// <returns>実行が選ばれた場合は <c>true</c>。</returns>
	public static async Task<bool> ConfirmAsync(
		XamlRoot? xamlRoot,
		string titleKey,
		object[] titleArguments,
		Func<IStringProvider, string> createContent,
		string primaryButtonKey) {
		if (xamlRoot is null) {
			return false;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var dialog = new ContentDialog {
			XamlRoot = xamlRoot,
			Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
			Title = titleArguments.Length == 0 ? stringProvider.GetString(titleKey) : stringProvider.GetString(titleKey, titleArguments),
			Content = createContent(stringProvider),
			PrimaryButtonText = stringProvider.GetString(primaryButtonKey),
			CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
			DefaultButton = ContentDialogButton.Close,
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}