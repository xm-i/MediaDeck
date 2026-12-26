using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// ビューの種類ごとのアイコン。切り替えボタンと設定画面で同じものを使います。
/// </summary>
public static class ViewerTypeIcon {
	/// <summary>
	/// ビューの種類に対応するアイコンを取得します。
	/// </summary>
	/// <param name="viewerType">ビューの種類。</param>
	/// <returns>Segoe Fluent Icons のグリフ文字。</returns>
	/// <exception cref="ArgumentOutOfRangeException">アイコンのない種類を渡した場合。</exception>
	public static string GetGlyph(ViewerType viewerType) {
		return viewerType switch {
			ViewerType.Wrap => "\uE80A",
			ViewerType.List => "\uE8FD",
			ViewerType.Detail => "\uE954",
			// 地図の絵の U+E800 は新しい Segoe Fluent Icons にしかなく、Windows 10 などで □ になるため、どの環境にもある地球を使う
			ViewerType.Map => "\uE909",
			ViewerType.Calendar => "\uE787",
			_ => throw new ArgumentOutOfRangeException(nameof(viewerType), viewerType, null)
		};
	}
}
