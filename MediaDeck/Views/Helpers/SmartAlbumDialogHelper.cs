using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Views.Dialogs;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 現在の検索条件をスマートアルバムとして保存するダイアログを表示するヘルパークラス。
/// </summary>
public static class SmartAlbumDialogHelper {
	/// <summary>
	/// スマートアルバム名・親パスの入力ダイアログを表示し、確定時に保存処理を実行します。
	/// </summary>
	/// <param name="xamlRoot">ダイアログを表示する <see cref="XamlRoot"/>。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="saveAsync">確定時の保存処理。</param>
	/// <returns>スマートアルバムを保存してダイアログを閉じた場合は <see langword="true"/>。</returns>
	public static async Task<bool> ShowCreateDialogAsync(
		XamlRoot xamlRoot,
		IStringProvider stringProvider,
		Func<string, Task<SmartAlbumSaveResult>> saveAsync) {
		var dialog = Ioc.Default.GetRequiredService<NewAlbumDialog>();
		dialog.XamlRoot = xamlRoot;
		dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
		dialog.Title = stringProvider.GetString("AlbumRepository_SmartAlbumDialogTitle");
		dialog.InitializeSubmit(async path => {
			var result = await saveAsync(path);
			return result switch {
				SmartAlbumSaveResult.Created => null,
				SmartAlbumSaveResult.DuplicatePath => stringProvider.GetString("AlbumRepository_SmartAlbumDuplicate", path),
				SmartAlbumSaveResult.NoConditions => stringProvider.GetString("AlbumRepository_SmartAlbumNoConditions"),
				_ => stringProvider.GetString("UiAction_Error_Message"),
			};
		});
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}