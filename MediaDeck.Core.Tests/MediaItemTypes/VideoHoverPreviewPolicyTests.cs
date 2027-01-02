using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.MediaItemTypes.Video.Utils;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoHoverPreviewPolicy"/> の単体テスト。
/// </summary>
public sealed class VideoHoverPreviewPolicyTests {
	/// <summary>
	/// 実在し、中身が PC にあり、読み取りエラーのない動画だけがプレビューの対象になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Video, true, FileHealthStatus.Normal, "a.mp4", false, true)]
	[InlineData(MediaType.Image, true, FileHealthStatus.Normal, "a.jpg", false, false)]
	[InlineData(MediaType.Video, false, FileHealthStatus.Normal, "a.mp4", false, false)]
	[InlineData(MediaType.Video, true, FileHealthStatus.ReadError, "a.mp4", false, false)]
	[InlineData(MediaType.Video, true, FileHealthStatus.Normal, "", false, false)]
	// カーソルを合わせただけでダウンロードを始めない
	[InlineData(MediaType.Video, true, FileHealthStatus.Normal, "a.mp4", true, false)]
	public void CanPreview_AcceptsOnlyReadableVideos(MediaType mediaType, bool exists, FileHealthStatus healthStatus, string filePath, bool isCloudOnly, bool expected) {
		var file = new Mock<IMediaItemModel>();
		file.Setup(x => x.MediaType).Returns(mediaType);
		file.Setup(x => x.Exists).Returns(exists);
		file.Setup(x => x.HealthStatus).Returns(healthStatus);
		file.Setup(x => x.FilePath).Returns(filePath);
		file.Setup(x => x.IsCloudOnly).Returns(isCloudOnly);

		VideoHoverPreviewPolicy.CanPreview(file.Object).ShouldBe(expected);
	}

	/// <summary>
	/// サムネイルの位置から始め、位置が不明・不正・動画の長さ以上の場合は先頭から始めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(12.5, 60d, 12.5)]
	[InlineData(12.5, null, 12.5)]
	[InlineData(12.5, 0d, 12.5)]
	[InlineData(null, 60d, 0)]
	[InlineData(60d, 60d, 0)]
	[InlineData(-1d, 60d, 0)]
	[InlineData(double.NaN, 60d, 0)]
	[InlineData(double.PositiveInfinity, null, 0)]
	[InlineData(1e300, null, 0)]
	public void GetStartPosition_UsesValidThumbnailTime(double? thumbnailSeconds, double? durationSeconds, double expectedSeconds) {
		VideoHoverPreviewPolicy.GetStartPosition(thumbnailSeconds, durationSeconds).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
	}

	/// <summary>
	/// カーソルの左右の位置が再生位置に対応し、映像の外では端に、右端では末尾の少し手前になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 200, 100, 0d)]
	[InlineData(50, 200, 100, 25d)]
	[InlineData(-30, 200, 100, 0d)]
	[InlineData(200, 200, 100, 99d)]
	[InlineData(500, 200, 100, 99d)]
	// 短い動画では、残す長さも短くする
	[InlineData(200, 200, 2, 1.8)]
	// 長さや幅が分からない場合
	[InlineData(50, 200, 0, null)]
	[InlineData(50, 0, 100, null)]
	[InlineData(double.NaN, 200, 100, null)]
	public void GetScrubPosition_MapsPointerToPlaybackPosition(double pointerX, double width, double durationSeconds, double? expectedSeconds) {
		VideoHoverPreviewPolicy
			.GetScrubPosition(pointerX, width, TimeSpan.FromSeconds(durationSeconds))
			.ShouldBe(expectedSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : null);
	}

	/// <summary>
	/// 縦横比を保って中央に収め、動画の大きさが不明・不正な場合は範囲の全体を使うことを検証します。
	/// </summary>
	[Theory]
	[InlineData(1920d, 1080d, 0, 43.75, 200, 112.5)]
	[InlineData(1080d, 1920d, 43.75, 0, 112.5, 200)]
	[InlineData(100d, 100d, 0, 0, 200, 200)]
	[InlineData(null, 1080d, 0, 0, 200, 200)]
	[InlineData(0d, 0d, 0, 0, 200, 200)]
	[InlineData(double.NaN, 1080d, 0, 0, 200, 200)]
	public void GetDisplayBounds_FitsVideoIntoArea(double? videoWidth, double? videoHeight, double x, double y, double width, double height) {
		var bounds = VideoHoverPreviewPolicy.GetDisplayBounds(200, 200, videoWidth, videoHeight, ThumbnailFitMode.Contain);

		bounds.X.ShouldBe(x, 1e-9);
		bounds.Y.ShouldBe(y, 1e-9);
		bounds.Width.ShouldBe(width, 1e-9);
		bounds.Height.ShouldBe(height, 1e-9);
	}

	/// <summary>
	/// 枠いっぱいに表示する設定では、縦横比を保って範囲を覆い、はみ出す分を両側に均等に振り分けることを検証します。
	/// </summary>
	[Theory]
	[InlineData(1600d, 800d, -100, 0, 400, 200)]
	[InlineData(800d, 1600d, 0, -100, 200, 400)]
	[InlineData(100d, 100d, 0, 0, 200, 200)]
	[InlineData(null, 1080d, 0, 0, 200, 200)]
	[InlineData(0d, 0d, 0, 0, 200, 200)]
	public void GetDisplayBounds_Cover_FillsArea(double? videoWidth, double? videoHeight, double x, double y, double width, double height) {
		var bounds = VideoHoverPreviewPolicy.GetDisplayBounds(200, 200, videoWidth, videoHeight, ThumbnailFitMode.Cover);

		bounds.X.ShouldBe(x, 1e-9);
		bounds.Y.ShouldBe(y, 1e-9);
		bounds.Width.ShouldBe(width, 1e-9);
		bounds.Height.ShouldBe(height, 1e-9);
	}

	/// <summary>
	/// 引き伸ばす設定では、動画の縦横比によらず表示範囲の全体を使うことを検証します。
	/// </summary>
	/// <param name="videoWidth">動画の幅。</param>
	/// <param name="videoHeight">動画の高さ。</param>
	[Theory]
	[InlineData(1600d, 800d)]
	[InlineData(800d, 1600d)]
	[InlineData(null, null)]
	public void GetDisplayBounds_Fill_UsesWholeArea(double? videoWidth, double? videoHeight) {
		VideoHoverPreviewPolicy.GetDisplayBounds(210, 200, videoWidth, videoHeight, ThumbnailFitMode.Fill)
			.ShouldBe((0, 0, 210, 200));
	}

	/// <summary>
	/// 大きさの上限があるときは、どの合わせ方でも動画を元の大きさより拡大せず、表示範囲の中央に置くことを検証します。
	/// </summary>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	/// <param name="videoWidth">動画の幅。</param>
	/// <param name="videoHeight">動画の高さ。</param>
	/// <param name="x">期待される左端。</param>
	/// <param name="y">期待される上端。</param>
	/// <param name="width">期待される幅。</param>
	/// <param name="height">期待される高さ。</param>
	[Theory]
	[InlineData(ThumbnailFitMode.Contain, 100d, 50d, 50, 75, 100, 50)]
	[InlineData(ThumbnailFitMode.Cover, 100d, 50d, 50, 75, 100, 50)]
	[InlineData(ThumbnailFitMode.Fill, 100d, 50d, 50, 75, 100, 50)]
	[InlineData(ThumbnailFitMode.Contain, 400d, 100d, 0, 75, 200, 50)]
	[InlineData(ThumbnailFitMode.Cover, 400d, 100d, -100, 50, 400, 100)]
	[InlineData(ThumbnailFitMode.Fill, 400d, 100d, 0, 50, 200, 100)]
	[InlineData(ThumbnailFitMode.Cover, 1600d, 800d, -100, 0, 400, 200)]
	public void GetDisplayBounds_WithMaxScale_DoesNotEnlarge(ThumbnailFitMode fitMode, double? videoWidth, double? videoHeight, double x, double y, double width, double height) {
		VideoHoverPreviewPolicy.GetDisplayBounds(200, 200, videoWidth, videoHeight, fitMode, maxScale: 1)
			.ShouldBe((x, y, width, height));
	}
}