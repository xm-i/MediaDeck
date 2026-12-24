using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="DetailImageLoadPlanner"/> の 3 段階デコード計画および等倍拡大率算出を検証する単体テスト。
/// </summary>
public sealed class DetailImageLoadPlannerTests {
	private const string SmallThumbUri = "file:///thumbs/300/ab/cdef.jpg";
	private const string SourceUri = "file:///photos/2026/sample.jpg";

	/// <summary>
	/// Stage 1 のサムネイル計画が、横長・縦長・解像度不明のそれぞれで適切なデコード指定を生成することを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailPlan_SelectsSmallThumbnailWithExpectedDecodeSize() {
		var landscape = DetailImageLoadPlanner.CreateThumbnailPlan(SmallThumbUri, 300, 4000, 3000);
		landscape.Uri.ShouldBe(SmallThumbUri);
		landscape.Stage.ShouldBe(DetailImageLoadStage.Thumbnail);
		landscape.DecodePixelWidth.ShouldBe(300);
		landscape.DecodePixelHeight.ShouldBe(0);
		landscape.IsFullResolution.ShouldBeFalse();

		var portrait = DetailImageLoadPlanner.CreateThumbnailPlan(SmallThumbUri, 300, 3000, 4000);
		portrait.Stage.ShouldBe(DetailImageLoadStage.Thumbnail);
		portrait.DecodePixelWidth.ShouldBe(0);
		portrait.DecodePixelHeight.ShouldBe(300);
		portrait.IsFullResolution.ShouldBeFalse();

		var unknown = DetailImageLoadPlanner.CreateThumbnailPlan(SmallThumbUri, 300, null, null);
		unknown.Stage.ShouldBe(DetailImageLoadStage.Thumbnail);
		unknown.DecodePixelWidth.ShouldBe(0);
		unknown.DecodePixelHeight.ShouldBe(0);
		unknown.IsFullResolution.ShouldBeFalse();
	}

	/// <summary>
	/// 横長の高解像度画像を表示領域に収めて表示する場合、128px バケットの幅指定で Stage 2 計画が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenLandscapeExceedsViewport_ReturnsViewportFittedWidth() {
		var samplePath = Path.Combine("photos", "2026", "sample.jpg");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 1200,
			viewportHeight: 900,
			rasterizationScale: 1.0,
			sourceWidth: 6000,
			sourceHeight: 4000,
			requireFullResolution: false,
			out var plan);

		created.ShouldBeTrue();
		plan.Uri.ShouldBe(SourceUri);
		plan.Stage.ShouldBe(DetailImageLoadStage.ViewportFitted);
		plan.DecodePixelWidth.ShouldBe(1280);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBeFalse();
	}

	/// <summary>
	/// 縦長の高解像度画像で DPI スケールがある場合、物理ピクセル基準の 128px バケット高さ指定が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenPortraitWithDpiScale_ReturnsBucketedHeight() {
		var samplePath = Path.Combine("photos", "2026", "portrait.jpg");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 1200,
			viewportHeight: 900,
			rasterizationScale: 1.5,
			sourceWidth: 4000,
			sourceHeight: 6000,
			requireFullResolution: false,
			out var plan);

		created.ShouldBeTrue();
		plan.Stage.ShouldBe(DetailImageLoadStage.ViewportFitted);
		plan.DecodePixelWidth.ShouldBe(0);
		plan.DecodePixelHeight.ShouldBe(1920);
		plan.IsFullResolution.ShouldBeFalse();
	}

	/// <summary>
	/// 元画像が表示バケット以下の場合、アップスケールを避けて Stage 3（縮小なし）が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenSourceSmallerThanBucket_ReturnsFullResolution() {
		var samplePath = Path.Combine("photos", "2026", "small.png");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 1200,
			viewportHeight: 900,
			rasterizationScale: 1.0,
			sourceWidth: 1000,
			sourceHeight: 800,
			requireFullResolution: false,
			out var plan);

		created.ShouldBeTrue();
		plan.Stage.ShouldBe(DetailImageLoadStage.FullResolution);
		plan.DecodePixelWidth.ShouldBe(0);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBeTrue();
	}

	/// <summary>
	/// ズーム等でフルサイズ表示が要求された場合、表示領域サイズに関わらず Stage 3 が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenRequireFullResolution_ReturnsFullResolution() {
		var samplePath = Path.Combine("photos", "2026", "large.jpg");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 0,
			viewportHeight: 0,
			rasterizationScale: 1.0,
			sourceWidth: 8000,
			sourceHeight: 6000,
			requireFullResolution: true,
			out var plan);

		created.ShouldBeTrue();
		plan.Stage.ShouldBe(DetailImageLoadStage.FullResolution);
		plan.DecodePixelWidth.ShouldBe(0);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBeTrue();
	}

	/// <summary>
	/// アニメーション候補拡張子（.gif / .webp / .apng）は縮小デコードによる再生停止を防ぐため Stage 3 になることを検証します。
	/// </summary>
	[Theory]
	[InlineData("anim.gif")]
	[InlineData("anim.GIF")]
	[InlineData("anim.webp")]
	[InlineData("anim.apng")]
	public void TryCreateHighResPlan_WhenAnimatedExtension_ReturnsFullResolution(string fileName) {
		var filePath = Path.Combine("photos", fileName);

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			filePath,
			viewportWidth: 800,
			viewportHeight: 600,
			rasterizationScale: 1.0,
			sourceWidth: 4000,
			sourceHeight: 3000,
			requireFullResolution: false,
			out var plan);

		created.ShouldBeTrue();
		plan.Stage.ShouldBe(DetailImageLoadStage.FullResolution);
		plan.DecodePixelWidth.ShouldBe(0);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBeTrue();
	}

	/// <summary>
	/// 表示領域が未確定（幅または高さが 0 以下）でフルサイズ要求でもない場合は false を返すことを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenViewportNotMeasured_ReturnsFalse() {
		var samplePath = Path.Combine("photos", "sample.jpg");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 0,
			viewportHeight: 800,
			rasterizationScale: 1.0,
			sourceWidth: 4000,
			sourceHeight: 3000,
			requireFullResolution: false,
			out _);

		created.ShouldBeFalse();
	}

	/// <summary>
	/// 元解像度が不明な場合は誤った縮小・拡大を防ぐため Stage 3（縮小なし）になることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateHighResPlan_WhenSourceResolutionUnknown_ReturnsFullResolution() {
		var samplePath = Path.Combine("photos", "unknown.jpg");

		var created = DetailImageLoadPlanner.TryCreateHighResPlan(
			SourceUri,
			samplePath,
			viewportWidth: 1000,
			viewportHeight: 800,
			rasterizationScale: 1.0,
			sourceWidth: 0,
			sourceHeight: 0,
			requireFullResolution: false,
			out var plan);

		created.ShouldBeTrue();
		plan.Stage.ShouldBe(DetailImageLoadStage.FullResolution);
		plan.DecodePixelWidth.ShouldBe(0);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="DetailImageLoadPlanner.ShouldUpgradeDecodeSize"/> が拡大時のみ再デコードを許可し、縮小時・フルサイズ済み時は false を返すことを検証します。
	/// </summary>
	[Fact]
	public void ShouldUpgradeDecodeSize_AllowsUpgradeOnlyWhenNeeded() {
		var current = new DetailImageDecodePlan(SourceUri, DetailImageLoadStage.ViewportFitted, 1280, 0, IsFullResolution: false);
		var larger = new DetailImageDecodePlan(SourceUri, DetailImageLoadStage.ViewportFitted, 1920, 0, IsFullResolution: false);
		var smaller = new DetailImageDecodePlan(SourceUri, DetailImageLoadStage.ViewportFitted, 1024, 0, IsFullResolution: false);
		var full = new DetailImageDecodePlan(SourceUri, DetailImageLoadStage.FullResolution, 0, 0, IsFullResolution: true);

		DetailImageLoadPlanner.ShouldUpgradeDecodeSize(current, larger).ShouldBeTrue();
		DetailImageLoadPlanner.ShouldUpgradeDecodeSize(current, smaller).ShouldBeFalse();
		DetailImageLoadPlanner.ShouldUpgradeDecodeSize(current, current).ShouldBeFalse();
		DetailImageLoadPlanner.ShouldUpgradeDecodeSize(current, full).ShouldBeTrue();
		DetailImageLoadPlanner.ShouldUpgradeDecodeSize(full, larger).ShouldBeFalse();
	}

	/// <summary>
	/// Stage 2 縮小デコード中でも元解像度を優先して等倍ズーム率が正確に算出され、不明時はビットマップ解像度へフォールバックすることを検証します。
	/// </summary>
	[Fact]
	public void CalculateActualPixelZoomFactor_UsesSourceResolutionWhenAvailableAndFallsBackToBitmap() {
		// 元画像 6000x4000 を Stage 2（1920x1280）でデコードし、画面上 1200x800（scale 1.0）に表示中 → 6000 / 1200 = 5.0
		var zoomWithSource = DetailImageLoadPlanner.CalculateActualPixelZoomFactor(
			sourceWidth: 6000,
			sourceHeight: 4000,
			bitmapPixelWidth: 1920,
			bitmapPixelHeight: 1280,
			displayedWidth: 1200,
			displayedHeight: 800,
			rasterizationScale: 1.0);
		zoomWithSource.ShouldBe(5.0, 0.001);

		// EXIF で縦横が入れ替わっても長辺どうし（6000 vs 800*1.5=1200）で 5.0 になる
		var zoomExifRotated = DetailImageLoadPlanner.CalculateActualPixelZoomFactor(
			sourceWidth: 6000,
			sourceHeight: 4000,
			bitmapPixelWidth: 1280,
			bitmapPixelHeight: 1920,
			displayedWidth: 533.333,
			displayedHeight: 800,
			rasterizationScale: 1.5);
		zoomExifRotated.ShouldBe(5.0, 0.01);

		// 元解像度不明時はビットマップ解像度（3000x2000）から算出 → 3000 / 1000 = 3.0
		var zoomFallback = DetailImageLoadPlanner.CalculateActualPixelZoomFactor(
			sourceWidth: null,
			sourceHeight: null,
			bitmapPixelWidth: 3000,
			bitmapPixelHeight: 2000,
			displayedWidth: 1000,
			displayedHeight: 666.7,
			rasterizationScale: 1.0);
		zoomFallback.ShouldBe(3.0, 0.001);
	}

	/// <summary>
	/// 動画等の大きいサムネイルがある場合に、表示領域に応じて 128px バケットまたは上限サイズ無指定で Stage 2 計画が選ばれることを検証します。
	/// </summary>
	[Fact]
	public void TryCreateLargeThumbnailPlan_WhenEligible_ReturnsBucketedOrFullLargePlan() {
		const string largeThumbUri = "file:///thumbs/large/1920/ab/cdef.jpg";

		// 横長・表示 1200x800 (scale 1.0) → 1280px 幅指定の ViewportFitted
		var createdLandscape = DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri,
			largeThumbUri,
			smallThumbnailSize: 300,
			largeThumbnailSize: 1920,
			viewportWidth: 1200,
			viewportHeight: 800,
			rasterizationScale: 1.0,
			sourceWidth: 3840,
			sourceHeight: 2160,
			out var landscapePlan);
		createdLandscape.ShouldBeTrue();
		landscapePlan.Uri.ShouldBe(largeThumbUri);
		landscapePlan.Stage.ShouldBe(DetailImageLoadStage.ViewportFitted);
		landscapePlan.DecodePixelWidth.ShouldBe(1280);
		landscapePlan.DecodePixelHeight.ShouldBe(0);
		landscapePlan.IsFullResolution.ShouldBeFalse();

		// 縦長・DPI 1.5 (800*1.5=1200 → 1280) → 1280px 高さ指定
		var createdPortrait = DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri,
			largeThumbUri,
			smallThumbnailSize: 300,
			largeThumbnailSize: 1920,
			viewportWidth: 600,
			viewportHeight: 800,
			rasterizationScale: 1.5,
			sourceWidth: 1080,
			sourceHeight: 1920,
			out var portraitPlan);
		createdPortrait.ShouldBeTrue();
		portraitPlan.Stage.ShouldBe(DetailImageLoadStage.ViewportFitted);
		portraitPlan.DecodePixelWidth.ShouldBe(0);
		portraitPlan.DecodePixelHeight.ShouldBe(1280);
		portraitPlan.IsFullResolution.ShouldBeFalse();

		// 表示領域が大きいサムネイル上限（1920）以上ならアップスケールせず縮小指定なし (0, 0)
		var createdFullLarge = DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri,
			largeThumbUri,
			smallThumbnailSize: 300,
			largeThumbnailSize: 1920,
			viewportWidth: 2000,
			viewportHeight: 1200,
			rasterizationScale: 1.0,
			sourceWidth: 3840,
			sourceHeight: 2160,
			out var fullLargePlan);
		createdFullLarge.ShouldBeTrue();
		fullLargePlan.Stage.ShouldBe(DetailImageLoadStage.FullResolution);
		fullLargePlan.DecodePixelWidth.ShouldBe(0);
		fullLargePlan.DecodePixelHeight.ShouldBe(0);
		fullLargePlan.IsFullResolution.ShouldBeTrue();
	}

	/// <summary>
	/// 表示サイズが小さいサムネイル以下・大きいサムネイル未生成・レイアウト未確定時は false を返すことを検証します。
	/// </summary>
	[Fact]
	public void TryCreateLargeThumbnailPlan_WhenNotEligible_ReturnsFalse() {
		const string largeThumbUri = "file:///thumbs/large/1920/ab/cdef.jpg";

		// 小サムネイル以下
		DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri, largeThumbUri, 300, 1920, 300, 200, 1.0, 1920, 1080, out _).ShouldBeFalse();

		// 大きいサムネイルなし
		DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri, null, 300, null, 1200, 800, 1.0, 1920, 1080, out _).ShouldBeFalse();

		// 同一 URI
		DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri, SmallThumbUri, 300, 1920, 1200, 800, 1.0, 1920, 1080, out _).ShouldBeFalse();

		// レイアウト未確定
		DetailImageLoadPlanner.TryCreateLargeThumbnailPlan(
			SmallThumbUri, largeThumbUri, 300, 1920, 0, 800, 1.0, 1920, 1080, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 倍率に合わせた読み込み計画が、全体表示では表示領域に合う大きさになり、拡大すると必要な分だけ大きくなり、
	/// 元画像の大きさに達したら縮小なしになることを検証します。
	/// </summary>
	/// <param name="zoomFactor">全体表示に対する倍率</param>
	/// <param name="expectedWidth">期待するデコード幅</param>
	/// <param name="expectedIsFullResolution">縮小なしになるかどうか</param>
	[Theory]
	[InlineData(1, 1280, false)]
	[InlineData(2, 2432, false)]
	[InlineData(6, 0, true)]
	public void TryCreateZoomedPlan_ScalesDecodeSizeWithZoom(double zoomFactor, int expectedWidth, bool expectedIsFullResolution) {
		DetailImageLoadPlanner.TryCreateZoomedPlan(
			SourceUri, "photo.jpg", viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0, zoomFactor: zoomFactor,
			sourceWidth: 6000, sourceHeight: 4000, out var plan).ShouldBeTrue();

		plan.DecodePixelWidth.ShouldBe(expectedWidth);
		plan.DecodePixelHeight.ShouldBe(0);
		plan.IsFullResolution.ShouldBe(expectedIsFullResolution);
	}

	/// <summary>
	/// 表示領域が決まっていないときや読み込む画像がないときは、計画を作らないことを検証します。
	/// </summary>
	[Fact]
	public void TryCreateZoomedPlan_WhenLayoutOrSourceIsMissing_ReturnsFalse() {
		DetailImageLoadPlanner.TryCreateZoomedPlan(SourceUri, "photo.jpg", 0, 900, 1.0, 1, 6000, 4000, out _).ShouldBeFalse();
		DetailImageLoadPlanner.TryCreateZoomedPlan("", "photo.jpg", 1200, 900, 1.0, 1, 6000, 4000, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 拡大中は大きくするときだけ読み込み直し、全体表示に戻ったときは小さく読み込み直して原寸を手放すことを検証します。
	/// </summary>
	[Fact]
	public void ShouldReloadForZoom_ShrinksOnlyWhenReturnedToFit() {
		var fit = CreateZoomedPlan(1);
		var zoomed = CreateZoomedPlan(2);
		var full = CreateZoomedPlan(6);

		DetailImageLoadPlanner.ShouldReloadForZoom(fit, zoomed, isFit: false).ShouldBeTrue();
		DetailImageLoadPlanner.ShouldReloadForZoom(zoomed, full, isFit: false).ShouldBeTrue();
		DetailImageLoadPlanner.ShouldReloadForZoom(full, zoomed, isFit: false).ShouldBeFalse();
		DetailImageLoadPlanner.ShouldReloadForZoom(zoomed, zoomed, isFit: false).ShouldBeFalse();
		DetailImageLoadPlanner.ShouldReloadForZoom(full, fit, isFit: true).ShouldBeTrue();
		DetailImageLoadPlanner.ShouldReloadForZoom(fit, fit, isFit: true).ShouldBeFalse();

		static DetailImageDecodePlan CreateZoomedPlan(double zoomFactor) {
			DetailImageLoadPlanner.TryCreateZoomedPlan(SourceUri, "photo.jpg", 1200, 900, 1.0, zoomFactor, 6000, 4000, out var plan).ShouldBeTrue();
			return plan;
		}
	}

	/// <summary>
	/// <see cref="DetailImageLoadPlanner.CalculateViewportFitDecodeSize"/> が横長画像・縦長漫画ページ・DPI スケール・
	/// 元画像以下・アニメーション形式・無効寸法のそれぞれで期待どおりのデコードサイズを返すことを検証します。
	/// </summary>
	[Fact]
	public void CalculateViewportFitDecodeSize_ComputesExpectedDimensions() {
		// 横長画像 (4000x2000) を 1200x900 (1x) に収めると幅 1200 -> 128px バケット切上で 1280px
		var landscape = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"page1.jpg", sourceWidth: 4000, sourceHeight: 2000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0);
		landscape.ShouldBe((1280, 0, false));

		// 縦長漫画ページ (2000x3000) を横長ビューポート 1200x900 (1x) に収めると高さ 900 -> バケット切上で 1024px
		var portrait = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"page2.png", sourceWidth: 2000, sourceHeight: 3000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0);
		portrait.ShouldBe((0, 1024, false));

		// DPI スケール 1.5x の縦長ページ: 高さ 900 * 1.5 = 1350 -> バケット切上で 1408px
		var scaledPortrait = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"page3.png", sourceWidth: 2000, sourceHeight: 3000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.5);
		scaledPortrait.ShouldBe((0, 1408, false));

		// 元画像が表示領域より小さい場合はアップスケールせずフルサイズ
		var smaller = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"small.jpg", sourceWidth: 800, sourceHeight: 600, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0);
		smaller.ShouldBe((0, 0, true));

		// アニメーション拡張子は縮小指定なし
		DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"anim.gif", sourceWidth: 4000, sourceHeight: 3000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0)
			.ShouldBe((0, 0, true));
		DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"anim.webp", sourceWidth: 4000, sourceHeight: 3000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0)
			.ShouldBe((0, 0, true));
		DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"anim.apng", sourceWidth: 4000, sourceHeight: 3000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0)
			.ShouldBe((0, 0, true));

		// 無効寸法はフォールバック（フルサイズ）
		DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"invalid.jpg", sourceWidth: 0, sourceHeight: 1000, viewportWidth: 1200, viewportHeight: 900, rasterizationScale: 1.0)
			.ShouldBe((0, 0, true));
		DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			"invalid.jpg", sourceWidth: 2000, sourceHeight: 1000, viewportWidth: 0, viewportHeight: 900, rasterizationScale: 1.0)
			.ShouldBe((0, 0, true));
	}
}