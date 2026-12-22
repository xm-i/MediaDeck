using System.Text;
using ImageMagick;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ImageMagickFormatRestriction"/> の単体テスト。
/// </summary>
public sealed class ImageMagickFormatRestrictionTests {
	/// <summary>
	/// 適用後は、中身が SVG のデータ（拡張子を問わず中身から形式を判定される）を読み込めないことを検証します。
	/// </summary>
	[Fact]
	public void Apply_SvgContent_CannotBeRead() {
		ImageMagickFormatRestriction.Apply();
		var svg = """<?xml version="1.0"?><svg xmlns="http://www.w3.org/2000/svg" width="4" height="4"><rect width="4" height="4" fill="red"/></svg>""";
		using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svg));

		Should.Throw<MagickException>(() => {
			using var image = new MagickImage(stream);
		});
	}

	/// <summary>
	/// 適用後も、通常の画像形式（PNG・JPEG）は読み込めることを検証します。
	/// </summary>
	[Fact]
	public void Apply_RegularImageFormats_CanStillBeRead() {
		ImageMagickFormatRestriction.Apply();

		foreach (var format in new[] { MagickFormat.Png, MagickFormat.Jpg }) {
			byte[] bytes;
			using (var source = new MagickImage(MagickColors.Red, 8, 8)) {
				source.Format = format;
				bytes = source.ToByteArray();
			}
			using var image = new MagickImage(bytes);
			image.Width.ShouldBe(8u);
		}
	}

	/// <summary>
	/// 何度適用しても例外にならず、無効にする形式の一覧に通常の画像形式が含まれていないことを検証します。
	/// </summary>
	[Fact]
	public void Apply_IsIdempotentAndKeepsRegularFormats() {
		ImageMagickFormatRestriction.Apply();
		Should.NotThrow(() => ImageMagickFormatRestriction.Apply());

		foreach (var name in new[] { "Jpg", "Jpeg", "Png", "Gif", "Bmp", "Tiff", "Heic", "Webp", "Avif" }) {
			ImageMagickFormatRestriction.DisabledFormatNames.ShouldNotContain(name);
		}
	}
}
