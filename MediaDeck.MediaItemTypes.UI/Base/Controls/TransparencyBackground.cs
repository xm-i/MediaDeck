using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using MediaDeck.Composition.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 透明な部分のある画像の下に、灰色の市松模様を敷くための添付プロパティ。
/// </summary>
/// <remarks>
/// 画像を囲む <see cref="Border"/> に付けて使います。模様は <see cref="Border"/> の範囲に敷くため、
/// 画像の余白に模様が出ないよう、<see cref="Border"/> の大きさは画像に合わせてください（配置を中央にするなど）。
/// 色は、黒い線も白い線も見えるように、ライトテーマでもダークテーマでも同じにします。
/// </remarks>
public static class TransparencyBackground {
	/// <summary>
	/// 模様の画像の一辺の大きさ（px）。
	/// </summary>
	private const int PatternSize = 1024;

	/// <summary>
	/// 模様のマスの一辺の大きさ（px）。
	/// </summary>
	private const int CellSize = 8;

	/// <summary>
	/// 明るいマスの色（灰色の濃さ）。
	/// </summary>
	private const byte LightCellColor = 0xD6;

	/// <summary>
	/// 暗いマスの色（灰色の濃さ）。
	/// </summary>
	private const byte DarkCellColor = 0xBC;

	/// <summary>
	/// 模様の画像。透明な画像を初めて表示するときに作り、以降はすべての画面で共用する。
	/// </summary>
	private static WriteableBitmap? _pattern;

	/// <summary>
	/// 模様をそのままの大きさで敷くブラシ。
	/// </summary>
	private static ImageBrush? _patternBrush;

	/// <summary>
	/// 模様の画像より広い範囲に、模様を引き伸ばして敷くブラシ。
	/// </summary>
	private static ImageBrush? _stretchedPatternBrush;

	/// <summary>
	/// 囲んでいる画像のサムネイルのパスまたは URI の添付プロパティ。透明な部分があるかどうかを、ファイル名から判定します。
	/// </summary>
	public static readonly DependencyProperty ThumbnailPathProperty =
		DependencyProperty.RegisterAttached(
			"ThumbnailPath",
			typeof(string),
			typeof(TransparencyBackground),
			new PropertyMetadata(null, (d, e) => SetIsTransparent(d, ThumbnailFileName.IsTransparent(e.NewValue as string))));

	/// <summary>
	/// 囲んでいる画像に透明な部分があるかどうかの添付プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsTransparentProperty =
		DependencyProperty.RegisterAttached(
			"IsTransparent",
			typeof(bool),
			typeof(TransparencyBackground),
			new PropertyMetadata(false, OnIsTransparentChanged));

	/// <summary>
	/// 囲んでいる画像のサムネイルのパスまたは URI を取得します。
	/// </summary>
	/// <param name="element">画像を囲む要素。</param>
	/// <returns>サムネイルのパスまたは URI。</returns>
	public static string? GetThumbnailPath(DependencyObject element) {
		return (string?)element.GetValue(ThumbnailPathProperty);
	}

	/// <summary>
	/// 囲んでいる画像のサムネイルのパスまたは URI を設定します。
	/// </summary>
	/// <param name="element">画像を囲む要素。</param>
	/// <param name="value">サムネイルのパスまたは URI。</param>
	public static void SetThumbnailPath(DependencyObject element, string? value) {
		element.SetValue(ThumbnailPathProperty, value);
	}

	/// <summary>
	/// 囲んでいる画像に透明な部分があるかどうかを取得します。
	/// </summary>
	/// <param name="element">画像を囲む要素。</param>
	/// <returns>透明な部分がある場合は true。</returns>
	public static bool GetIsTransparent(DependencyObject element) {
		return (bool)element.GetValue(IsTransparentProperty);
	}

	/// <summary>
	/// 囲んでいる画像に透明な部分があるかどうかを設定します。
	/// </summary>
	/// <param name="element">画像を囲む要素。</param>
	/// <param name="value">透明な部分がある場合は true。</param>
	public static void SetIsTransparent(DependencyObject element, bool value) {
		element.SetValue(IsTransparentProperty, value);
	}

	/// <summary>
	/// 透明な部分があるかどうかに合わせて、模様を敷くか取り除きます。
	/// </summary>
	/// <param name="d">画像を囲む要素。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnIsTransparentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not Border border) {
			return;
		}
		border.SizeChanged -= OnSizeChanged;
		if (e.NewValue is not true) {
			border.ClearValue(Border.BackgroundProperty);
			return;
		}
		border.SizeChanged += OnSizeChanged;
		ApplyPattern(border);
	}

	private static void OnSizeChanged(object sender, SizeChangedEventArgs e) {
		ApplyPattern((Border)sender);
	}

	/// <summary>
	/// 要素の大きさに合うブラシで模様を敷きます。
	/// ブラシは画像を繰り返し並べられないため、模様の画像より広い範囲には引き伸ばして敷きます。
	/// </summary>
	/// <param name="border">画像を囲む要素。</param>
	private static void ApplyPattern(Border border) {
		_pattern ??= CreatePattern();
		var brush = Math.Max(border.ActualWidth, border.ActualHeight) > PatternSize
			? _stretchedPatternBrush ??= CreateBrush(_pattern, Stretch.UniformToFill)
			: _patternBrush ??= CreateBrush(_pattern, Stretch.None);
		if (!ReferenceEquals(border.Background, brush)) {
			border.Background = brush;
		}
	}

	private static ImageBrush CreateBrush(ImageSource pattern, Stretch stretch) {
		return new ImageBrush {
			ImageSource = pattern,
			Stretch = stretch,
			AlignmentX = AlignmentX.Left,
			AlignmentY = AlignmentY.Top
		};
	}

	private static WriteableBitmap CreatePattern() {
		var pixels = new byte[PatternSize * PatternSize * 4];
		for (var i = 0; i < pixels.Length; i += 4) {
			var x = i / 4 % PatternSize;
			var y = i / 4 / PatternSize;
			var color = ((x / CellSize) + (y / CellSize)) % 2 == 0 ? LightCellColor : DarkCellColor;
			pixels[i] = pixels[i + 1] = pixels[i + 2] = color;
			pixels[i + 3] = byte.MaxValue;
		}
		var bitmap = new WriteableBitmap(PatternSize, PatternSize);
		using (var stream = bitmap.PixelBuffer.AsStream()) {
			stream.Write(pixels);
		}
		bitmap.Invalidate();
		return bitmap;
	}
}