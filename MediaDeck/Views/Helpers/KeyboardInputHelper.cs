using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
	/// ダイアログやメニューなどのポップアップを表示しているかどうかを判定します。ツールチップは含めません。
	/// </summary>
	/// <param name="xamlRoot">キー入力を受け取る画面の <see cref="XamlRoot"/>。</param>
	/// <param name="hostPopup">キー入力を受け取る画面自身を表示しているポップアップ（全画面表示）。判定から除きます。</param>
	/// <returns>ポップアップを表示している場合は <c>true</c>。</returns>
	public static bool HasOpenPopup(XamlRoot? xamlRoot, Popup? hostPopup = null) {
		return xamlRoot is not null
			&& VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot).Any(x => x.Child is not ToolTip && !Equals(x, hostPopup));
	}

	/// <summary>
	/// 押されたキーが評価を付けるキー（1～5、未評価に戻す 0。テンキーも可）のとき、付ける評価を取得します。
	/// 処理済みの入力、押しっぱなしの繰り返し、修飾キーとの組み合わせ、文字の入力中、ダイアログやメニューの表示中は対象外です。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <param name="xamlRoot">キー入力を受け取る画面の <see cref="XamlRoot"/>。</param>
	/// <param name="hostPopup">キー入力を受け取る画面自身を表示しているポップアップ（全画面表示）。ない場合は <c>null</c>。</param>
	/// <returns>付ける評価。対象外の場合は <c>null</c>。</returns>
	public static int? GetPressedRate(KeyRoutedEventArgs e, XamlRoot? xamlRoot, Popup? hostPopup = null) {
		if (e.Handled
			|| e.KeyStatus.WasKeyDown
			|| RateShortcutViewModel.GetRate((int)e.Key) is not { } rate
			|| IsModifierKeyDown()
			|| IsTextInput(e.OriginalSource)
			|| HasOpenPopup(xamlRoot, hostPopup)) {
			return null;
		}
		return rate;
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