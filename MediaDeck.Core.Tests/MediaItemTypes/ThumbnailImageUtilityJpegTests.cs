using ImageMagick;
using ImageMagick.Drawing;
using MediaDeck.Composition.Utils;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// WebP を表示できない PC で、<see cref="ThumbnailImageUtility"/> が JPEG のサムネイルを作ることを検証する単体テスト。
/// </summary>
/// <remarks>
/// アプリ全体で 1 つの設定を切り替えるため、サムネイルを作るほかのテストとは同時に動かさない。
/// </remarks>
[Collection(nameof(ThumbnailImageUtilityJpegTests))]
[CollectionDefinition(nameof(ThumbnailImageUtilityJpegTests), DisableParallelization = true)]
public sealed class ThumbnailImageUtilityJpegTests : IDisposable {
	/// <summary>
	/// JPEG で作る設定に切り替えます。
	/// </summary>
	public ThumbnailImageUtilityJpegTests() {
		ThumbnailImageUtility.UseJpeg = true;
	}

	/// <summary>
	/// 設定を元に戻します。
	/// </summary>
	public void Dispose() {
		ThumbnailImageUtility.UseJpeg = false;
	}

	/// <summary>
	/// 大小のどちらも JPEG になり、透明な部分が白で塗られることを検証します。
	/// </summary>
	/// <param name="smallSize">小さいサムネイルのサイズ。</param>
	/// <param name="largeSize">大きいサムネイルのサイズ。</param>
	[Theory]
	[InlineData(100, 300)]
	[InlineData(300, 100)]
	public void CreateThumbnailsFromBytes_FillsTransparentAreaWithWhite(uint smallSize, uint largeSize) {
		var result = ThumbnailImageUtility.CreateThumbnailsFromBytes(CreateHalfTransparentPng(), smallSize, largeSize);

		ShouldBeJpegOnWhite(result.Small, smallSize);
		ShouldBeJpegOnWhite(result.Large.ShouldNotBeNull(), largeSize);
	}

	/// <summary>
	/// 1 枚だけ作る場合も JPEG になることを検証します。
	/// </summary>
	[Fact]
	public void SingleThumbnailMethods_CreateJpeg() {
		var bytes = CreateHalfTransparentPng();
		using var source = new MagickImage(bytes);

		ShouldBeJpegOnWhite(ThumbnailImageUtility.CreateThumbnail(source, 100, 100), 100);
		ShouldBeJpegOnWhite(ThumbnailImageUtility.CreateThumbnailFromBytes(bytes, 100), 100);
	}

	/// <summary>
	/// 左半分が透明で、右半分が黒い 400x200 の PNG を作ります。
	/// </summary>
	/// <returns>PNG のバイト配列。</returns>
	private static byte[] CreateHalfTransparentPng() {
		using var image = new MagickImage(MagickColors.Transparent, 400, 200);
		image.Draw(new Drawables().FillColor(MagickColors.Black).Rectangle(200, 0, 399, 199));
		return image.ToByteArray(MagickFormat.Png);
	}

	/// <summary>
	/// 透明な部分が白く塗られた JPEG であることを確かめます。
	/// </summary>
	/// <param name="bytes">サムネイル。</param>
	/// <param name="width">期待する幅。</param>
	private static void ShouldBeJpegOnWhite(byte[] bytes, uint width) {
		ThumbnailFileName.GetSuffix(bytes).ShouldBe(ThumbnailFileName.JpegSuffix);
		using var thumbnail = new MagickImage(bytes);
		thumbnail.Format.ShouldBe(MagickFormat.Jpeg);
		thumbnail.Width.ShouldBe(width);
		using var pixels = thumbnail.GetPixels();
		pixels.GetPixel(10, 10).ToColor().ShouldNotBeNull().FuzzyEquals(MagickColors.White, new Percentage(2)).ShouldBeTrue();
		pixels.GetPixel((int)width - 10, 10).ToColor().ShouldNotBeNull().FuzzyEquals(MagickColors.Black, new Percentage(2)).ShouldBeTrue();
	}
}