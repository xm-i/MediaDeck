using System.Collections.Generic;
using MediaDeck.Composition.Enum;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// アプリのアクセント色 (<see cref="AppAccentColor"/>) をリソースへ反映するヘルパークラス。
/// </summary>
/// <remarks>
/// Fluent のアクセント系ブラシ (AccentFillColorDefaultBrush など) は SystemAccentColor 系の色から作られるが、
/// アプリ側の色リソースを上書きするだけでは、起動時のテーマ以外で XamlControlsResources のブラシに反映されないことがある (実機確認)。
/// そのため色リソースの上書きに加えて、XamlControlsResources のダーク / ライト用ブラシの色を直接書き換える。
/// ハイコントラストはシステム色に任せる。
/// </remarks>
public static class AccentColorHelper {
	private static readonly string[] _colorKeys = [
		"SystemAccentColor",
		"SystemAccentColorLight1",
		"SystemAccentColorLight2",
		"SystemAccentColorLight3",
		"SystemAccentColorDark1",
		"SystemAccentColorDark2",
		"SystemAccentColorDark3",
	];

	/// <summary>
	/// 各アクセント色の色ランプ。<see cref="_colorKeys"/> と同じ順 (Base, Light1-3, Dark1-3) で並べる。
	/// </summary>
	private static readonly Dictionary<AppAccentColor, Color[]> _palettes = new() {
		[AppAccentColor.MutedBlue] = [Rgb(0x2F5E91), Rgb(0x4A78AD), Rgb(0x7FA3CF), Rgb(0xA9C3E3), Rgb(0x264D78), Rgb(0x1D3C5E), Rgb(0x142B44)],
		[AppAccentColor.Slate] = [Rgb(0x4A5568), Rgb(0x657186), Rgb(0x9AA6B8), Rgb(0xC3CBD6), Rgb(0x3D4656), Rgb(0x303745), Rgb(0x232833)],
		[AppAccentColor.SageTeal] = [Rgb(0x2E6E6A), Rgb(0x44867F), Rgb(0x7DB5AD), Rgb(0xA8D2CB), Rgb(0x255A57), Rgb(0x1C4744), Rgb(0x133331)],
		[AppAccentColor.SoftIndigo] = [Rgb(0x4B4F9C), Rgb(0x6368B5), Rgb(0x9A9EDB), Rgb(0xBEC1EC), Rgb(0x3E4182), Rgb(0x313367), Rgb(0x24254C)],
	};

	/// <summary>
	/// 直接書き換える XamlControlsResources と App.xaml のブラシと、ダーク / ライトそれぞれで使う色ランプの位置 (<see cref="_colorKeys"/> の添字)。
	/// Fluent の既定の割り当て (ダークは Light2 / Light3、ライトは Dark1 / Dark2 / Dark3) に合わせる。
	/// </summary>
	private static readonly (string Key, int DarkIndex, int LightIndex)[] _brushMap = [
		("AccentFillColorDefaultBrush", 2, 4),
		("AccentIndicatorBrush", 2, 4),
		("AccentFillColorSecondaryBrush", 2, 4),
		("AccentFillColorTertiaryBrush", 2, 4),
		("AccentFillColorSelectedTextBackgroundBrush", 0, 0),
		("AccentTextFillColorPrimaryBrush", 3, 5),
		("AccentTextFillColorSecondaryBrush", 3, 6),
		("AccentTextFillColorTertiaryBrush", 2, 4),
		("SystemControlHighlightAccentBrush", 0, 0),
	];

	/// <summary>
	/// 書き換え前のブラシの色。System に戻すときに使う。
	/// </summary>
	private static readonly Dictionary<SolidColorBrush, Color> _originalBrushColors = [];

	private static AppAccentColor? _appliedAccentColor;

	/// <summary>
	/// 指定したアクセント色をアプリリソースに反映します。既に同じ色が反映済みなら何もしません。
	/// </summary>
	/// <param name="accentColor">反映するアクセント色</param>
	/// <returns>リソースを書き換えた場合は true</returns>
	public static bool Apply(AppAccentColor accentColor) {
		if (_appliedAccentColor == accentColor) {
			return false;
		}

		_palettes.TryGetValue(accentColor, out var palette);
		var resources = Application.Current.Resources;
		var controlsResources = resources.MergedDictionaries.OfType<XamlControlsResources>().FirstOrDefault();
		foreach (var (themeKey, isDark) in new[] { ("Default", true), ("Light", false) }) {
			var appTheme = GetOrCreateThemeDictionary(resources, themeKey);
			ApplyColorResources(appTheme, palette);
			ApplyBrushes(appTheme, palette, isDark);
			if (controlsResources?.ThemeDictionaries.TryGetValue(themeKey, out var value) == true && value is ResourceDictionary controlsTheme) {
				ApplyBrushes(controlsTheme, palette, isDark);
			}
		}

		_appliedAccentColor = accentColor;
		return true;
	}

	private static ResourceDictionary GetOrCreateThemeDictionary(ResourceDictionary resources, string themeKey) {
		if (resources.ThemeDictionaries.TryGetValue(themeKey, out var value) && value is ResourceDictionary dictionary) {
			return dictionary;
		}

		var created = new ResourceDictionary();
		resources.ThemeDictionaries[themeKey] = created;
		return created;
	}

	private static void ApplyColorResources(ResourceDictionary dictionary, Color[]? palette) {
		for (var i = 0; i < _colorKeys.Length; i++) {
			if (palette is null) {
				// System: 上書きを外して Windows のアクセント色に戻す
				dictionary.Remove(_colorKeys[i]);
			} else {
				dictionary[_colorKeys[i]] = palette[i];
			}
		}
	}

	private static void ApplyBrushes(ResourceDictionary theme, Color[]? palette, bool isDark) {
		foreach (var (key, darkIndex, lightIndex) in _brushMap) {
			if (!theme.TryGetValue(key, out var value) || value is not SolidColorBrush brush) {
				continue;
			}

			if (palette is null) {
				if (_originalBrushColors.TryGetValue(brush, out var original)) {
					brush.Color = original;
				}
				continue;
			}

			_originalBrushColors.TryAdd(brush, brush.Color);
			brush.Color = palette[isDark ? darkIndex : lightIndex];
		}
	}

	/// <summary>
	/// 設定画面の選択肢に表示する見本色のブラシを返します。
	/// </summary>
	/// <param name="accentColor">対象のアクセント色</param>
	/// <returns>見本色のブラシ。System の場合は Windows のアクセント色</returns>
	public static Brush GetPreviewBrush(AppAccentColor accentColor) {
		if (_palettes.TryGetValue(accentColor, out var palette)) {
			return new SolidColorBrush(palette[2]);
		}

		return new SolidColorBrush(new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentLight2));
	}

	private static Color Rgb(int rgb) {
		return ColorHelper.FromArgb(0xFF, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
	}
}