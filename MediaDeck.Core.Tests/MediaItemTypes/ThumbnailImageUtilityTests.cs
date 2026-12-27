using ImageMagick;
using ImageMagick.Drawing;
using MediaDeck.Composition.Utils;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ThumbnailImageUtility"/> の各種サムネイル生成処理を検証する単体テスト。
/// </summary>
public sealed class ThumbnailImageUtilityTests : IDisposable {
	private readonly string _tempDir;

	/// <summary>
	/// テスト用の一時ディレクトリを初期化します。
	/// </summary>
	public ThumbnailImageUtilityTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ThumbUtilTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);
	}

	/// <summary>
	/// テストで使用した一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._tempDir)) {
			Directory.Delete(this._tempDir, recursive: true);
		}
	}

	private static byte[] CreatePngBytes(uint width, uint height) {
		using var img = new MagickImage(MagickColors.Coral, width, height);
		img.Format = MagickFormat.Png;
		return img.ToByteArray();
	}

	private static (uint Width, uint Height, MagickFormat Format) InspectBytes(byte[] bytes) {
		using var img = new MagickImage(bytes);
		return (img.Width, img.Height, img.Format);
	}

	/// <summary>
	/// <c>CanSeek == false</c> のストリームを再現するテスト用ラッパー。
	/// </summary>
	private sealed class NonSeekableReadStream(byte[] data) : MemoryStream(data) {
		public override bool CanSeek {
			get {
				return false;
			}
		}
	}

	/// <summary>
	/// 透明な部分が、塗られずに透明なまま残ることを検証します。
	/// </summary>
	/// <param name="format">元の画像の形式。</param>
	[Theory]
	[InlineData(MagickFormat.Png)]
	[InlineData(MagickFormat.WebP)]
	[InlineData(MagickFormat.Gif)]
	public void CreateThumbnailsFromBytes_KeepsTransparentArea(MagickFormat format) {
		using var source = new MagickImage(MagickColors.Transparent, 400, 200) { Format = format };
		source.Draw(new Drawables().FillColor(MagickColors.Black).Rectangle(200, 0, 399, 199));

		var result = ThumbnailImageUtility.CreateThumbnailsFromBytes(source.ToByteArray(), 100, 300);

		foreach (var bytes in new[] { result.Small, result.Large.ShouldNotBeNull() }) {
			ThumbnailFileName.GetSuffix(bytes).ShouldBe(ThumbnailFileName.TransparentSuffix);
			using var thumbnail = new MagickImage(bytes);
			using var pixels = thumbnail.GetPixels();
			pixels.GetPixel(10, 10).ToColor().ShouldNotBeNull().A.ShouldBe((ushort)0);
			pixels.GetPixel((int)thumbnail.Width - 10, 10).ToColor().ShouldNotBeNull().FuzzyEquals(MagickColors.Black, new Percentage(1)).ShouldBeTrue();
		}
	}

	/// <summary>
	/// 透明度を持っていても透明な部分がない画像には、透明な部分があるという印が付かないことを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailsFromBytes_OpaqueImageWithAlphaChannel_IsNotMarkedAsTransparent() {
		using var source = new MagickImage(MagickColors.Coral, 400, 200) { Format = MagickFormat.Png32 };
		source.Alpha(AlphaAction.Set);
		var bytes = source.ToByteArray();
		using (var reloaded = new MagickImage(bytes)) {
			reloaded.HasAlpha.ShouldBeTrue();
		}

		var result = ThumbnailImageUtility.CreateThumbnailsFromBytes(bytes, 100, 300);

		ThumbnailFileName.GetSuffix(result.Small).ShouldBe(ThumbnailFileName.OpaqueSuffix);
		ThumbnailFileName.GetSuffix(result.Large).ShouldBe(ThumbnailFileName.OpaqueSuffix);
	}

	/// <summary>
	/// 印刷用の CMYK の画像が sRGB に変換され、大きなカラープロファイルが付かないことを検証します。
	/// </summary>
	/// <param name="hasProfile">元の画像にカラープロファイルが付いているかどうか。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void CreateThumbnail_ConvertsCmykToSrgb(bool hasProfile) {
		using var source = new MagickImage(MagickColors.Red, 400, 200);
		if (hasProfile) {
			source.TransformColorSpace(ColorProfiles.SRGB, ColorProfiles.USWebCoatedSWOP).ShouldBeTrue();
		} else {
			source.ColorSpace = ColorSpace.CMYK;
		}
		source.ColorSpace.ShouldBe(ColorSpace.CMYK);

		var bytes = ThumbnailImageUtility.CreateThumbnail(source, 100, 100);

		bytes.Length.ShouldBeLessThan(20_000);
		using var thumbnail = new MagickImage(bytes);
		thumbnail.ColorSpace.ShouldBe(ColorSpace.sRGB);
		using var pixels = thumbnail.GetPixels();
		pixels.GetPixel(10, 10).ToColor().ShouldNotBeNull().FuzzyEquals(MagickColors.Red, new Percentage(15)).ShouldBeTrue();
	}

	/// <summary>
	/// <c>CreateThumbnailsFromBytes</c> で <c>largeMaxSize</c> の指定（null / small 以上 / small 未満）に応じて
	/// 小・大サムネイルが適切なサイズとフォーマットで生成され、アップスケールされないことを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailsFromBytes_HandlesLargeSizeVariantsWithoutUpscaling() {
		var sourceBytes = CreatePngBytes(1600, 800);

		// largeMaxSize == null のときは Small のみ生成
		var smallOnly = ThumbnailImageUtility.CreateThumbnailsFromBytes(sourceBytes, 300, null);
		smallOnly.Large.ShouldBeNull();
		var smallInfo = InspectBytes(smallOnly.Small);
		smallInfo.Format.ShouldBe(MagickFormat.WebP);
		smallInfo.Width.ShouldBe(300u);
		smallInfo.Height.ShouldBe(150u);

		// largeMaxSize >= smallSize のときは上限サイズに縮小して両方生成
		var bothNormal = ThumbnailImageUtility.CreateThumbnailsFromBytes(sourceBytes, 300, 1000);
		bothNormal.Large.ShouldNotBeNull();
		var largeNormalInfo = InspectBytes(bothNormal.Large);
		largeNormalInfo.Format.ShouldBe(MagickFormat.WebP);
		largeNormalInfo.Width.ShouldBe(1000u);
		largeNormalInfo.Height.ShouldBe(500u);
		InspectBytes(bothNormal.Small).Width.ShouldBe(300u);

		// largeMaxSize < smallSize のときも Clone 分岐により両方生成されること
		var inverted = ThumbnailImageUtility.CreateThumbnailsFromBytes(sourceBytes, 400, 200);
		inverted.Large.ShouldNotBeNull();
		InspectBytes(inverted.Large).Width.ShouldBe(200u);
		InspectBytes(inverted.Small).Width.ShouldBe(400u);

		// 元画像より largeMaxSize が大きい場合はアップスケールしない
		var smallOriginal = CreatePngBytes(600, 400);
		var noUpscale = ThumbnailImageUtility.CreateThumbnailsFromBytes(smallOriginal, 300, 1920);
		noUpscale.Large.ShouldNotBeNull();
		var noUpscaleInfo = InspectBytes(noUpscale.Large);
		noUpscaleInfo.Width.ShouldBe(600u);
		noUpscaleInfo.Height.ShouldBe(400u);
	}

	/// <summary>
	/// <c>CreateThumbnailsFromStream</c> と <c>CreateThumbnailFromStream</c> が
	/// シーク可能・非シーク両方のストリームで WebP サムネイルを生成できることを検証します。
	/// </summary>
	[Fact]
	public void StreamMethods_SupportSeekableAndNonSeekableStreams() {
		var sourceBytes = CreatePngBytes(800, 600);

		using (var nonSeekable = new NonSeekableReadStream(sourceBytes)) {
			var result = ThumbnailImageUtility.CreateThumbnailsFromStream(nonSeekable, "page.png", 200, 500);
			result.Large.ShouldNotBeNull();
			InspectBytes(result.Small).Width.ShouldBe(200u);
			InspectBytes(result.Large).Width.ShouldBe(500u);
		}

		using (var seekable = new MemoryStream(sourceBytes)) {
			var thumb = ThumbnailImageUtility.CreateThumbnailFromStream(seekable, 250, 250);
			var info = InspectBytes(thumb);
			info.Format.ShouldBe(MagickFormat.WebP);
			info.Width.ShouldBe(250u);
		}

		using (var nonSeekableSingle = new NonSeekableReadStream(sourceBytes)) {
			var thumb = ThumbnailImageUtility.CreateThumbnailFromStream(nonSeekableSingle, 250, 250);
			var info = InspectBytes(thumb);
			info.Format.ShouldBe(MagickFormat.WebP);
			info.Width.ShouldBe(250u);
		}
	}

	/// <summary>
	/// <c>CreateThumbnailsFromFile</c> がファイルから小・大サムネイルを生成し、拡大しないことを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailsFromFile_CreatesSmallAndLargeWithoutUpscaling() {
		var filePath = Path.Combine(this._tempDir, "large.png");
		File.WriteAllBytes(filePath, CreatePngBytes(2000, 1000));

		var both = ThumbnailImageUtility.CreateThumbnailsFromFile(filePath, 300, 1000);
		InspectBytes(both.Small).ShouldBe((300u, 150u, MagickFormat.WebP));
		InspectBytes(both.Large.ShouldNotBeNull()).ShouldBe((1000u, 500u, MagickFormat.WebP));

		var noUpscale = ThumbnailImageUtility.CreateThumbnailsFromFile(filePath, 300, 4000);
		InspectBytes(noUpscale.Large.ShouldNotBeNull()).Width.ShouldBe(2000u);

		ThumbnailImageUtility.CreateThumbnailsFromFile(filePath, 300, null).Large.ShouldBeNull();
	}

	/// <summary>
	/// <c>CreateThumbnailFromBytes</c> が上限までの大きさに縮小し、上限より小さい画像を拡大しないことを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailFromBytes_ResizesDownOrKeepsOriginalSize() {
		var bytes = CreatePngBytes(2000, 1000);

		InspectBytes(ThumbnailImageUtility.CreateThumbnailFromBytes(bytes, 800)).ShouldBe((800u, 400u, MagickFormat.WebP));
		InspectBytes(ThumbnailImageUtility.CreateThumbnailFromBytes(bytes, 4000)).ShouldBe((2000u, 1000u, MagickFormat.WebP));
	}
}