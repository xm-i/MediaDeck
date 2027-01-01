using MediaDeck.Composition.Interfaces;

namespace MediaDeck.ViewModels.Help;

/// <summary>
/// ショートカットキーの表示文字列を作ります。キーの名前（Ctrl・Delete など）は、表示言語の書き方に合わせます。
/// </summary>
public static class ShortcutKeyText {
	/// <summary>
	/// 言語によって書き方が変わるキー。リソース（<c>KeyName_*</c>）から名前を取得します。
	/// </summary>
	private static readonly HashSet<string> _localizedKeys = ["Ctrl", "Shift", "Delete", "Space", "Esc"];

	/// <summary>
	/// キーの組み合わせを表示文字列にします（例: <c>Ctrl Shift B</c> は日本語で <c>Ctrl+Shift+B</c>、ドイツ語で <c>Strg+Umschalt+B</c>）。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="keys">同時に押すキーを空白で区切った文字列。</param>
	/// <returns>表示文字列。</returns>
	public static string Format(IStringProvider stringProvider, string keys) {
		ArgumentNullException.ThrowIfNull(stringProvider);
		ArgumentNullException.ThrowIfNull(keys);
		return string.Join('+', keys.Split(' ').Select(x => _localizedKeys.Contains(x) ? stringProvider.GetString($"KeyName_{x}") : x));
	}
}