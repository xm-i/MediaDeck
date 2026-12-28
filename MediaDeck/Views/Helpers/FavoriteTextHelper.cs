using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// お気に入りのボタンに付ける文字列を返す、XAML の関数バインディング（<c>x:Bind</c>）用のヘルパーです。
/// </summary>
public static class FavoriteTextHelper {
	/// <summary>
	/// ボタンを押したときの動作（お気に入りに追加・お気に入りから外す）を返します。
	/// </summary>
	/// <param name="isFavorite">今、お気に入りかどうか。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ActionText(bool isFavorite) {
		return Ioc.Default.GetRequiredService<IStringProvider>().GetString(isFavorite ? "Favorite_Remove" : "Favorite_Add");
	}
}