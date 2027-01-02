using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Video.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ThumbnailDisplaySelector"/> の選択およびデコード解像度算出ロジックを検証する単体テスト。
/// </summary>
public sealed class ThumbnailDisplaySelectorTests {
	private const string SmallUri = "file:///thumbs/300/ab/cdef.jpg";
	private const string LargeUri = "file:///thumbs/large/1920/ab/cdef.jpg";

	/// <summary>
	/// 表示サイズが小さいサムネイルサイズ以下なら小さいサムネイルが選ばれることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenDisplaySizeWithinSmallSize_SelectsSmallThumbnail() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 300, 1920, 1080);

		result.Uri.ShouldBe(SmallUri);
		result.IsLarge.ShouldBeFalse();
		result.DecodePixelWidth.ShouldBe(300);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 表示サイズが小さいサムネイルサイズを超えた場合、大きいサムネイルと 128px 刻みのデコード幅が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenDisplaySizeExceedsSmallSize_SelectsLargeThumbnailWithBucketedDecodeWidth() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 350, 4000, 3000);

		result.Uri.ShouldBe(LargeUri);
		result.IsLarge.ShouldBeTrue();
		result.DecodePixelWidth.ShouldBe(384);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 縦長メディアで大きいサムネイルが選ばれた場合、高さ基準でデコードサイズが指定されることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenPortraitMediaUsesLargeThumbnail_SetsDecodePixelHeight() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 450, 1500, 3000);

		result.Uri.ShouldBe(LargeUri);
		result.IsLarge.ShouldBeTrue();
		result.DecodePixelWidth.ShouldBe(0);
		result.DecodePixelHeight.ShouldBe(512);
	}

	/// <summary>
	/// 元メディアがバケットサイズ以下の場合はアップスケールを避けるためデコードサイズ指定を 0 にすることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenSourceSmallerThanBucket_DisablesDecodePixelScaling() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 600, 600, 400);

		result.Uri.ShouldBe(LargeUri);
		result.IsLarge.ShouldBeTrue();
		result.DecodePixelWidth.ShouldBe(0);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 大きいサムネイル URI が存在しない場合、表示サイズが大きくても小さいサムネイルへフォールバックすることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenLargeUriIsNull_FallsBackToSmallThumbnail() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, null, 300, 500, 1920, 1080);

		result.Uri.ShouldBe(SmallUri);
		result.IsLarge.ShouldBeFalse();
		result.DecodePixelWidth.ShouldBe(300);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// <c>forceSmall = true</c> の場合は大きいサムネイルが利用可能でも小さいサムネイルへ強制フォールバックすることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenForceSmallIsTrue_FallsBackToSmallThumbnail() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 500, 1920, 1080, forceSmall: true);

		result.Uri.ShouldBe(SmallUri);
		result.IsLarge.ShouldBeFalse();
		result.DecodePixelWidth.ShouldBe(300);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 解像度不明（0x0）のアイテムでは、大きいサムネイル不使用時は 0,0、使用時は幅バケット指定になることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenResolutionUnknown_HandlesBothSmallAndLargeSafely() {
		var smallResult = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 200, 0, 0);
		smallResult.IsLarge.ShouldBeFalse();
		smallResult.DecodePixelWidth.ShouldBe(0);
		smallResult.DecodePixelHeight.ShouldBe(0);

		var largeResult = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 400, 0, 0);
		largeResult.IsLarge.ShouldBeTrue();
		largeResult.DecodePixelWidth.ShouldBe(512);
		largeResult.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 生成された大きいサムネイルサイズがバケットサイズ以下の場合、元解像度が大きくてもデコード時アップスケールを防ぐため 0,0 が返されることを検証します。
	/// </summary>
	[Fact]
	public void Select_WhenLargeThumbnailSizeSmallerThanBucket_DisablesDecodePixelScaling() {
		var result = ThumbnailDisplaySelector.Select(SmallUri, LargeUri, 300, 700, 1920, 1080, largeThumbnailSize: 512);

		result.Uri.ShouldBe(LargeUri);
		result.IsLarge.ShouldBeTrue();
		result.DecodePixelWidth.ShouldBe(0);
		result.DecodePixelHeight.ShouldBe(0);
	}

	/// <summary>
	/// 拡大しない設定の上限が、画像と動画では画面の 1 ピクセルに合わせた元の大きさ、それ以外では上限なしになることを検証します。
	/// </summary>
	/// <param name="mediaType">メディアの種類。</param>
	/// <param name="sourceWidth">元メディアの幅。</param>
	/// <param name="sourceHeight">元メディアの高さ。</param>
	/// <param name="rasterizationScale">ディスプレイの拡大率。</param>
	/// <param name="expectedWidth">期待される幅の上限。</param>
	/// <param name="expectedHeight">期待される高さの上限。</param>
	[Theory]
	[InlineData(MediaType.Image, 64d, 48d, 1.0, 64d, 48d)]
	[InlineData(MediaType.Image, 64d, 48d, 2.0, 32d, 24d)]
	[InlineData(MediaType.Video, 150d, 300d, 1.5, 100d, 200d)]
	[InlineData(MediaType.Image, 64d, 48d, 0.0, 64d, 48d)]
	[InlineData(MediaType.Image, 64d, 48d, double.NaN, 64d, 48d)]
	[InlineData(MediaType.Image, 0d, 0d, 1.0, double.PositiveInfinity, double.PositiveInfinity)]
	[InlineData(MediaType.Image, null, 48d, 1.0, double.PositiveInfinity, double.PositiveInfinity)]
	[InlineData(MediaType.Pdf, 64d, 48d, 1.0, double.PositiveInfinity, double.PositiveInfinity)]
	[InlineData(MediaType.Archive, 64d, 48d, 1.0, double.PositiveInfinity, double.PositiveInfinity)]
	[InlineData(MediaType.FolderGroup, 64d, 48d, 1.0, double.PositiveInfinity, double.PositiveInfinity)]
	public void GetOriginalDisplaySize_LimitsOnlyImagesAndVideos(MediaType mediaType, double? sourceWidth, double? sourceHeight, double rasterizationScale, double expectedWidth, double expectedHeight) {
		ThumbnailDisplaySelector.GetOriginalDisplaySize(mediaType, sourceWidth, sourceHeight, rasterizationScale)
			.ShouldBe((expectedWidth, expectedHeight));
	}

	/// <summary>
	/// 一覧で見える範囲の縦横比が、枠の縦横比になることと、拡大しない設定では画像と動画の元の大きさまで枠を縮めた縦横比になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image, 4000d, 3000d, 1.0, false, 1.2)]
	[InlineData(MediaType.Image, 4000d, 3000d, 1.0, true, 1.2)]
	[InlineData(MediaType.Image, 120d, 50d, 1.0, false, 1.2)]
	[InlineData(MediaType.Image, 120d, 50d, 1.0, true, 2.4)]
	[InlineData(MediaType.Video, 120d, 800d, 1.0, true, 0.6)]
	[InlineData(MediaType.Video, 120d, 800d, 2.0, true, 0.3)]
	[InlineData(MediaType.Pdf, 120d, 50d, 1.0, true, 1.2)]
	[InlineData(MediaType.Image, null, null, 1.0, true, 1.2)]
	public void GetVisibleAspectRatio_FollowsFrameLimitedByOriginalSize(MediaType mediaType, double? sourceWidth, double? sourceHeight, double rasterizationScale, bool disableEnlargement, double expected) {
		ThumbnailDisplaySelector.GetVisibleAspectRatio(new ThumbnailDisplayArea(240, 200, rasterizationScale), mediaType, sourceWidth, sourceHeight, disableEnlargement)
			.ShouldBe(expected, 1e-9);
	}

	/// <summary>
	/// 枠の大きさが不明な場合は、見える範囲の縦横比も不明とすることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0d, 200d)]
	[InlineData(240d, 0d)]
	[InlineData(double.NaN, 200d)]
	public void GetVisibleAspectRatio_WithoutFrameSize_ReturnsNaN(double width, double height) {
		ThumbnailDisplaySelector.GetVisibleAspectRatio(new ThumbnailDisplayArea(width, height, 1), MediaType.Image, 4000, 3000, true).ShouldBe(double.NaN);
	}

	/// <summary>
	/// 見える範囲が、画像からはみ出さず、画像の幅か高さのどちらかいっぱいになることを検証します。大きさか縦横比が不明な場合は 0 になります。
	/// </summary>
	[Theory]
	[InlineData(400d, 200d, 1d, 200d, 200d)]
	[InlineData(200d, 400d, 1d, 200d, 200d)]
	[InlineData(200d, 400d, 1.25, 200d, 160d)]
	[InlineData(300d, 200d, 1.5, 300d, 200d)]
	[InlineData(400d, 200d, double.NaN, 0d, 0d)]
	[InlineData(0d, 200d, 1d, 0d, 0d)]
	[InlineData(400d, double.NaN, 1d, 0d, 0d)]
	public void GetVisibleSize_FitsInsideImage(double imageWidth, double imageHeight, double visibleAspectRatio, double expectedWidth, double expectedHeight) {
		ThumbnailDisplaySelector.GetVisibleSize(imageWidth, imageHeight, visibleAspectRatio).ShouldBe((expectedWidth, expectedHeight));
	}

	/// <summary>
	/// 見える範囲の割合が、一覧の枠いっぱいに表示したときに枠の中に収まる割合と同じになることを検証します。
	/// </summary>
	[Theory]
	[InlineData(1920, 1080, false)]
	[InlineData(1080, 1920, true)]
	[InlineData(120, 800, true)]
	[InlineData(1600, 100, true)]
	[InlineData(100, 50, true)]
	[InlineData(100, 50, false)]
	public void GetVisibleSize_MatchesPartShownInCoverFrame(double sourceWidth, double sourceHeight, bool disableEnlargement) {
		var area = new ThumbnailDisplayArea(240, 200, 1);
		var maxScale = disableEnlargement ? 1 : double.PositiveInfinity;
		var (_, _, width, height) = VideoHoverPreviewPolicy.GetDisplayBounds(area.Width, area.Height, sourceWidth, sourceHeight, ThumbnailFitMode.Cover, maxScale);

		var ratio = ThumbnailDisplaySelector.GetVisibleAspectRatio(area, MediaType.Video, sourceWidth, sourceHeight, disableEnlargement);
		var visible = ThumbnailDisplaySelector.GetVisibleSize(sourceWidth, sourceHeight, ratio);

		(visible.Width / sourceWidth).ShouldBe(Math.Min(1, area.Width / width), 1e-9);
		(visible.Height / sourceHeight).ShouldBe(Math.Min(1, area.Height / height), 1e-9);
	}
}