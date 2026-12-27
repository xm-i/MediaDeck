using ImageMagick;
using ImageMagick.Drawing;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ImageFileReader"/> の単体テスト。
/// </summary>
public sealed class ImageFileReaderTests {
	/// <summary>
	/// 透明度の情報を持つ画像だけを見分けられることを検証します。
	/// </summary>
	/// <param name="fileName">画像ファイルの名前。</param>
	/// <param name="format">画像の形式。</param>
	/// <param name="isTransparent">透明な部分があるかどうか。</param>
	/// <param name="expected">期待する結果。</param>
	[Theory]
	[InlineData("page.png", MagickFormat.Png32, true, true)]
	[InlineData("page.png", MagickFormat.Png8, true, true)]
	[InlineData("page.png", MagickFormat.Png24, false, false)]
	[InlineData("page.gif", MagickFormat.Gif, true, true)]
	[InlineData("page.gif", MagickFormat.Gif, false, false)]
	[InlineData("page.webp", MagickFormat.WebP, true, true)]
	[InlineData("page.webp", MagickFormat.WebP, false, false)]
	[InlineData("page.ico", MagickFormat.Ico, true, true)]
	[InlineData("page.jpg", MagickFormat.Jpg, false, false)]
	// Windows が読めない形式のページは、名前はそのままで、中身だけ JPEG に変換してある
	[InlineData("page.tga", MagickFormat.Jpg, false, false)]
	public void HasAlphaChannel_DetectsTransparency(string fileName, MagickFormat format, bool isTransparent, bool expected) {
		using var image = new MagickImage(isTransparent ? MagickColors.Transparent : MagickColors.White, 200, 100);
		image.Draw(new Drawables().FillColor(MagickColors.Black).Rectangle(100, 0, 199, 99));

		ImageFileReader.HasAlphaChannel(image.ToByteArray(format), fileName).ShouldBe(expected);
	}

	/// <summary>
	/// 画像として読めない内容でも、例外にならないことを検証します。
	/// </summary>
	/// <param name="length">内容の長さ。</param>
	[Theory]
	[InlineData(1)]
	[InlineData(100)]
	public void HasAlphaChannel_UnreadableContent_ReturnsFalse(int length) {
		ImageFileReader.HasAlphaChannel(new byte[length], "page.png").ShouldBeFalse();
	}
}