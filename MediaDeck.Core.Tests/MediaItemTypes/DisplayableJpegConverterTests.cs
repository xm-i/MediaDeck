using ImageMagick;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="DisplayableJpegConverter"/> の動作を検証する単体テスト。
/// </summary>
public sealed class DisplayableJpegConverterTests {
	/// <summary>
	/// 中身から形式を判定できない TGA を拡張子で読み、Windows が標準で読めない PSD とあわせて JPEG に変換できることを検証します。
	/// </summary>
	/// <param name="format">元の画像の形式。</param>
	/// <param name="fileName">元の画像のファイル名。</param>
	[Theory]
	[InlineData(MagickFormat.Tga, "folder/page.tga")]
	[InlineData(MagickFormat.Psd, "page.psd")]
	[InlineData(MagickFormat.Tiff, "page.tif")]
	public void Convert_ReturnsJpegOfSameSize(MagickFormat format, string fileName) {
		using var source = new MagickImage(MagickColors.Blue, 32, 20);

		var result = DisplayableJpegConverter.Convert(source.ToByteArray(format), fileName);

		var info = new MagickImageInfo(result);
		info.Format.ShouldBe(MagickFormat.Jpeg);
		info.Width.ShouldBe(32u);
		info.Height.ShouldBe(20u);
	}

	/// <summary>
	/// 長辺が上限を超える画像は、縦横比を保って上限まで縮めることを検証します。
	/// </summary>
	[Fact]
	public void Convert_ShrinksImageLargerThanLimit() {
		using var source = new MagickImage(MagickColors.Green, DisplayableJpegConverter.MaxLongEdge * 2, 100);

		var result = DisplayableJpegConverter.Convert(source.ToByteArray(MagickFormat.Bmp), "page.bmp");

		var info = new MagickImageInfo(result);
		info.Width.ShouldBe(DisplayableJpegConverter.MaxLongEdge);
		info.Height.ShouldBe(50u);
	}

	/// <summary>
	/// 画像として読めない内容では、例外になることを検証します。
	/// </summary>
	[Fact]
	public void Convert_ThrowsForBrokenImage() {
		Should.Throw<MagickException>(() => DisplayableJpegConverter.Convert("broken"u8.ToArray(), "page.png"));
	}
}