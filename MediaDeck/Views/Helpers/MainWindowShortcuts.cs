using MediaDeck.ViewModels;
using Microsoft.UI.Xaml;
using Windows.System;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// メインウィンドウのどこからでも使えるショートカットキーを登録します。
/// </summary>
internal static class MainWindowShortcuts {
	/// <summary>
	/// ショートカットキーを登録します。
	/// </summary>
	/// <param name="element">登録する要素。</param>
	/// <param name="viewModel">メインウィンドウの ViewModel。</param>
	/// <param name="navigationMenu">各ウィンドウを開くメニュー。</param>
	public static void Register(UIElement element, MainWindowViewModel viewModel, NavigationMenu navigationMenu) {
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.None, VirtualKey.F1, () => navigationMenu.OpenWindow("Shortcuts"));
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, KeyboardInputHelper.CommaKey, () => navigationMenu.OpenWindow("Config"));
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, VirtualKey.R, () => viewModel.SelectedTab.Value?.Content.Value?.Reload());

		for (var i = 1; i <= 9; i++) {
			var number = i;
			KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, VirtualKey.Number0 + number, () => viewModel.SelectTabByNumber(number));
			KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, VirtualKey.NumberPad0 + number, () => viewModel.SelectTabByNumber(number));
		}

		void ZoomIn() {
			viewModel.SelectedTab.Value?.Content.Value?.StatusBarViewModel.ZoomInCommand.Execute(Unit.Default);
		}
		void ZoomOut() {
			viewModel.SelectedTab.Value?.Content.Value?.StatusBarViewModel.ZoomOutCommand.Execute(Unit.Default);
		}
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, KeyboardInputHelper.PlusKey, ZoomIn);
		// 「+」を入力するのに Shift が要るキーボードで、そのまま Ctrl と「+」を押した場合
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, KeyboardInputHelper.PlusKey, ZoomIn);
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, VirtualKey.Add, ZoomIn);
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, KeyboardInputHelper.MinusKey, ZoomOut);
		KeyboardInputHelper.AddAccelerator(element, VirtualKeyModifiers.Control, VirtualKey.Subtract, ZoomOut);
	}
}