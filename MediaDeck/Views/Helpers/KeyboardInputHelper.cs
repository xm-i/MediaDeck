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
	/// <summary>「,」のキー。</summary>
	public const VirtualKey CommaKey = (VirtualKey)188;

	/// <summary>「.」のキー。</summary>
	public const VirtualKey PeriodKey = (VirtualKey)190;

	/// <summary>文字キーの側にある「+」のキー（日本語キーボードでは「;」）。</summary>
	public const VirtualKey PlusKey = (VirtualKey)187;

	/// <summary>文字キーの側にある「-」のキー。</summary>
	public const VirtualKey MinusKey = (VirtualKey)189;

	/// <summary>入力欄（<see cref="AutoSuggestBox"/>）のテンプレートにある、候補の一覧のポップアップの名前。</summary>
	private const string SuggestionsPopupName = "SuggestionsPopup";

	/// <summary>
	/// Enter キーだけが新しく押されたかどうかを判定します。押しっぱなしによる繰り返しと、修飾キーとの組み合わせは含めません。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>Enter キーだけが新しく押された場合は <c>true</c>。</returns>
	public static bool IsPlainEnter(KeyRoutedEventArgs e) {
		return e.Key == VirtualKey.Enter && !e.KeyStatus.WasKeyDown && !IsModifierKeyDown();
	}

	/// <summary>
	/// 値を選んで検索する項目で押された Enter キー（Ctrl+Enter を含む）を処理済みにし、検索するかどうかを判定します。
	/// 押しっぱなしによる繰り返しでは検索しません。ほかの修飾キーとの組み合わせは対象外です。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>新しく押された Enter キーか Ctrl+Enter キーの場合は <c>true</c>。</returns>
	public static bool HandleValueSearchKey(KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Enter || GetModifiers() is not (VirtualKeyModifiers.None or VirtualKeyModifiers.Control)) {
			return false;
		}
		e.Handled = true;
		return !e.KeyStatus.WasKeyDown;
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
	/// 全画面表示・ダイアログ・メニューなど、後ろの画面を操作させないポップアップを表示しているかどうかを判定します。
	/// 入力欄の候補の一覧は、表示したまま別の操作へ移れるため含めません。
	/// </summary>
	/// <param name="xamlRoot">キー入力を受け取る画面の <see cref="XamlRoot"/>。</param>
	/// <returns>後ろの画面を操作させないポップアップを表示している場合は <c>true</c>。</returns>
	public static bool HasBlockingPopup(XamlRoot? xamlRoot) {
		return xamlRoot is not null
			&& VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot).Any(x => x.Child is not ToolTip && x.Name != SuggestionsPopupName);
	}

	/// <summary>
	/// ウィンドウのどこにフォーカスがあっても使えるショートカットキーを、要素に登録します。
	/// 全画面表示・ダイアログ・メニューの表示中は動作しません。
	/// </summary>
	/// <param name="element">登録する要素。この要素が画面にある間だけ有効です。</param>
	/// <param name="modifiers">同時に押す修飾キー。</param>
	/// <param name="key">キー。</param>
	/// <param name="action">実行する操作。</param>
	public static void AddAccelerator(UIElement element, VirtualKeyModifiers modifiers, VirtualKey key, Action action) {
		var accelerator = new KeyboardAccelerator { Modifiers = modifiers, Key = key };
		accelerator.Invoked += (_, args) => {
			if (HasBlockingPopup(element.XamlRoot)) {
				return;
			}
			args.Handled = true;
			action();
		};
		element.KeyboardAccelerators.Add(accelerator);
	}

	/// <summary>
	/// 今押されている修飾キー（Ctrl・Shift・Alt）を取得します。
	/// </summary>
	/// <returns>押されている修飾キー。</returns>
	public static VirtualKeyModifiers GetModifiers() {
		var result = VirtualKeyModifiers.None;
		if (IsKeyDown(VirtualKey.Control)) {
			result |= VirtualKeyModifiers.Control;
		}
		if (IsKeyDown(VirtualKey.Shift)) {
			result |= VirtualKeyModifiers.Shift;
		}
		if (IsKeyDown(VirtualKey.Menu)) {
			result |= VirtualKeyModifiers.Menu;
		}
		return result;
	}

	/// <summary>
	/// 押されたキーがお気に入りを切り替えるキー（F）かどうかを判定します。
	/// 処理済みの入力、押しっぱなしの繰り返し、修飾キーとの組み合わせ、文字の入力中、ダイアログやメニューの表示中は対象外です。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <param name="xamlRoot">キー入力を受け取る画面の <see cref="XamlRoot"/>。</param>
	/// <param name="hostPopup">キー入力を受け取る画面自身を表示しているポップアップ（全画面表示）。ない場合は <c>null</c>。</param>
	/// <returns>お気に入りを切り替えるキーの場合は <c>true</c>。</returns>
	public static bool IsFavoriteKey(KeyRoutedEventArgs e, XamlRoot? xamlRoot, Popup? hostPopup = null) {
		return e.Key == VirtualKey.F
			&& !e.Handled
			&& !e.KeyStatus.WasKeyDown
			&& !IsModifierKeyDown()
			&& !IsTextInput(e.OriginalSource)
			&& !HasOpenPopup(xamlRoot, hostPopup);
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
		return GetModifiers() != VirtualKeyModifiers.None;
	}

	/// <summary>
	/// 指定したキーが押されているかどうかを判定します。
	/// </summary>
	/// <param name="key">判定するキー。</param>
	/// <returns>押されている場合は <c>true</c>。</returns>
	private static bool IsKeyDown(VirtualKey key) {
		return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
	}
}