using System.Text;
using ImageMagick;
using MediaDeck.Composition.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="ThumbnailFileName"/> の単体テスト。
/// </summary>
public class ThumbnailFileNameTests {
	/// <summary>
	/// 透明な部分のある WebP だけに印が付くことを検証します。カラープロファイルだけを持つ WebP には付けません。
	/// </summary>
	/// <param name="isTransparent">透明な部分があるかどうか</param>
	/// <param name="hasProfile">カラープロファイルを持つかどうか</param>
	/// <param name="expected">期待する末尾</param>
	[Theory]
	[InlineData(false, false, ".webp")]
	[InlineData(false, true, ".webp")]
	[InlineData(true, false, "-alpha.webp")]
	[InlineData(true, true, "-alpha.webp")]
	public void GetSuffix_WebP_MarksOnlyTransparentImage(bool isTransparent, bool hasProfile, string expected) {
		using var image = new MagickImage(isTransparent ? MagickColors.Transparent : MagickColors.Teal, 16, 16) { Format = MagickFormat.WebP };
		if (hasProfile) {
			image.SetProfile(ColorProfiles.SRGB);
		}

		ThumbnailFileName.GetSuffix(image.ToByteArray()).ShouldBe(expected);
	}

	/// <summary>
	/// WebP 以外の中身や、途中で切れた中身でも例外にならず、末尾が決まることを検証します。
	/// </summary>
	/// <param name="content">サムネイルの中身</param>
	/// <param name="expected">期待する末尾</param>
	[Theory]
	[InlineData("", ".jpg")]
	[InlineData("RIFF", ".jpg")]
	[InlineData("RIFF0000WAVEfmt 0000", ".jpg")]
	[InlineData("RIFF0000WEBP", ".webp")]
	[InlineData("RIFF0000WEBPVP8X0000", ".webp")]
	public void GetSuffix_OtherContent_DoesNotThrow(string content, string expected) {
		ThumbnailFileName.GetSuffix(Encoding.ASCII.GetBytes(content)).ShouldBe(expected);
	}

	/// <summary>
	/// 作り直したサムネイルの中身に合わせて、末尾だけが付け替わることを検証します。
	/// </summary>
	/// <param name="current">今の相対パス</param>
	/// <param name="isTransparent">新しいサムネイルに透明な部分があるかどうか</param>
	/// <param name="expected">期待する相対パス</param>
	[Theory]
	[InlineData(@"ab\cdef.jpg", false, @"ab\cdef.webp")]
	[InlineData(@"ab\cdef.jpg", true, @"ab\cdef-alpha.webp")]
	[InlineData(@"ab\cdef.webp", true, @"ab\cdef-alpha.webp")]
	[InlineData(@"ab\cdef-alpha.webp", false, @"ab\cdef.webp")]
	[InlineData(@"ab\cdef-alpha.webp", true, @"ab\cdef-alpha.webp")]
	public void ReplaceSuffix_ChangesOnlySuffix(string current, bool isTransparent, string expected) {
		using var image = new MagickImage(isTransparent ? MagickColors.Transparent : MagickColors.Teal, 16, 16) { Format = MagickFormat.WebP };

		ThumbnailFileName.ReplaceSuffix(current, image.ToByteArray()).ShouldBe(expected);
	}

	/// <summary>
	/// 透明な部分があるかどうかを、ファイル名から判定できることを検証します。
	/// </summary>
	/// <param name="path">サムネイルのパスまたは URI</param>
	/// <param name="expected">期待する結果</param>
	[Theory]
	[InlineData(null, false)]
	[InlineData("", false)]
	[InlineData(@"C:\thumbs\300\ab\cdef.jpg", false)]
	[InlineData(@"C:\thumbs\300\ab\cdef.webp", false)]
	[InlineData(@"C:\thumbs\300\ab\cdef-alpha.webp", true)]
	[InlineData(@"C:\thumbs\300\ab\CDEF-ALPHA.WEBP", true)]
	[InlineData("file:///C:/thumbs/300/ab/cdef-alpha.webp?639029952000000000", true)]
	[InlineData("file:///C:/thumbs/300/ab/cdef.webp?639029952000000000", false)]
	public void IsTransparent_ReadsMarkInFileName(string? path, bool expected) {
		ThumbnailFileName.IsTransparent(path).ShouldBe(expected);
	}
}