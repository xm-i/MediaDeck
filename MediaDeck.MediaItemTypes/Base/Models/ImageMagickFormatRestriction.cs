using System.Collections.Generic;
using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// ImageMagick (Magick.NET) で、画像の読み込みに使わない危険な形式を無効にするクラス。
/// </summary>
/// <remarks>
/// <para>Magick.NET はファイルの中身から形式を判定して読み込むため、拡張子が .jpg などでも中身が SVG や MVG などであれば、
/// その形式として処理される。これらの形式は描画の命令を持ち、ほかのファイルや URL を読み込めるため、
/// 監視フォルダーに置かれたファイルのサムネイル作成をきっかけに意図しない処理が動くおそれがある。</para>
/// <para>MediaDeck の画像としては使わない、描画命令・スクリプト・外部の読み込み・PostScript 系（Ghostscript）の形式を、
/// 起動時にまとめて無効にする。無効にした形式のファイルは読み込み時に例外となり、呼び出し側でサムネイル生成の失敗として扱われる。</para>
/// </remarks>
public static class ImageMagickFormatRestriction {
	/// <summary>
	/// 無効にする形式の名前（<see cref="MagickFormat"/> の名前。大文字小文字は区別しない）
	/// </summary>
	public static readonly IReadOnlySet<string> DisabledFormatNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
		// 描画命令・スクリプト（ほかのファイルの読み込みや書き出しができる）
		"Msl", "Mvg", "Svg", "Svgz", "Msvg", "Rsvg",
		// テキストを画像にする形式（ファイルの中身を読み込める）
		"Text", "Label", "Caption", "Pango",
		// 外部・プロセス内の資源を読み込む形式
		"Url", "Http", "Https", "Ftp", "Ephemeral", "Inline", "Mpr", "Mpri", "Clipboard", "Screenshot", "Show", "Win", "X", "Vid", "Html", "Shtml",
		// PostScript / PDF 系（Ghostscript が入っていると外部プログラムで処理される）
		"Ps", "Ps2", "Ps3", "Eps", "Eps2", "Eps3", "Epsf", "Epsi", "Epi", "Ept", "Ept2", "Ept3", "Pdf", "Pdfa", "Epdf", "Ai", "Xps", "Pcl",
	};

	/// <summary>
	/// 危険な形式を無効にします。何度呼び出しても同じ結果になります。
	/// </summary>
	/// <returns>無効にした形式の名前</returns>
	public static IReadOnlyList<string> Apply() {
		var disabled = new List<string>();
		foreach (var formatInfo in MagickNET.SupportedFormats) {
			var name = formatInfo.Format.ToString();
			if (DisabledFormatNames.Contains(name) && formatInfo.Unregister()) {
				disabled.Add(name);
			}
		}
		return disabled;
	}
}
