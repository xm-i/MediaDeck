using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// キー入力の判定をまとめたヘルパーです。
/// </summary>
internal static class KeyboardInputHelper {
	/// <summary>
	/// Enter キーだけが新しく押されたかどうかを判定します。押しっぱなしによる繰り返しと、修飾キーとの組み合わせは含めません。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>Enter キーだけが新しく押された場合は <c>true</c>。</returns>
	public static bool IsPlainEnter(KeyRoutedEventArgs e) {
		return e.Key == VirtualKey.Enter && !e.KeyStatus.WasKeyDown && !IsModifierKeyDown();
	}

	/// <summary>
	/// 文字の入力欄かどうかを判定します。数字や矢印などのキーを文字の入力に使うため、ショートカットより優先させるときに使います。
	/// </summary>
	/// <param name="element">フォーカスのある要素、またはキー入力の発生元。</param>
	/// <returns>文字の入力欄の場合は <c>true</c>。</returns>
	public static bool IsTextInput(object? element) {
		return element is TextBox or PasswordBox or RichEditBox or AutoSuggestBox;
	}

	/// <summary>
	/// Ctrl・Shift・Alt のいずれかが押されているかどうかを判定します。
	/// </summary>
	/// <returns>いずれかの修飾キーが押されている場合は <c>true</c>。</returns>
	public static bool IsModifierKeyDown() {
		return new[] { VirtualKey.Control, VirtualKey.Shift, VirtualKey.Menu }
			.Any(key => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down));
	}
}