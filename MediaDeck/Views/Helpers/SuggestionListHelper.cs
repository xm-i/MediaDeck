using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// <see cref="AutoSuggestBox"/> の、入力したときに開く候補の一覧を扱います。
/// </summary>
internal static class SuggestionListHelper {
	/// <summary>
	/// 候補の一覧を探します。
	/// </summary>
	/// <remarks>
	/// 候補の一覧は、入力欄のテンプレートにあるポップアップの中にあり、XAML から指定できない。入力欄からたどっても
	/// ポップアップの中身は見つからないため、ポップアップを探してからその中を探す。
	/// </remarks>
	/// <param name="suggestBox">候補の出る入力欄。</param>
	/// <returns>候補の一覧。入力欄がまだ表示されていない場合は <see langword="null"/>。</returns>
	public static ListView? FindList(AutoSuggestBox suggestBox) {
		return suggestBox.FindDescendant<Popup>()?.Child?.FindDescendantOrSelf<ListView>();
	}

	/// <summary>
	/// 候補の一覧を、先頭の候補が見える位置まで戻します。
	/// </summary>
	/// <param name="suggestBox">候補の出る入力欄。</param>
	public static void ScrollToTop(AutoSuggestBox suggestBox) {
		if (FindList(suggestBox) is { Items.Count: > 0 } list) {
			list.ScrollIntoView(list.Items[0]);
		}
	}
}