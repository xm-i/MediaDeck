using MediaDeck.MediaItemTypes.Pdf.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="PdfRenderSize"/> のテスト。
/// </summary>
public sealed class PdfRenderSizeTests {
	/// <summary>
	/// 縦長・横長・正方形のページが、縦横比を保ったまま枠に収まることを検証します。
	/// </summary>
	/// <param name="pageWidth">ページの幅。</param>
	/// <param name="pageHeight">ページの高さ。</param>
	/// <param name="expectedWidth">期待する幅。</param>
	/// <param name="expectedHeight">期待する高さ。</param>
	[Theory]
	[InlineData(595.0, 842.0, 212, 300)] // A4 縦
	[InlineData(842.0, 595.0, 300, 212)] // A4 横
	[InlineData(500.0, 500.0, 300, 300)] // 正方形
	[InlineData(100.0, 50.0, 300, 150)] // 枠より小さいページは拡大する
	public void FitWithin_KeepsAspectRatio(double pageWidth, double pageHeight, uint expectedWidth, uint expectedHeight) {
		var (width, height) = PdfRenderSize.FitWithin(pageWidth, pageHeight, 300, 300);

		width.ShouldBe(expectedWidth);
		height.ShouldBe(expectedHeight);
	}

	/// <summary>
	/// 極端に細長いページでも、幅・高さが 1 以上かつ枠以内になることを検証します。
	/// </summary>
	[Fact]
	public void FitWithin_ExtremelyThinPage_ReturnsAtLeastOnePixel() {
		var (width, height) = PdfRenderSize.FitWithin(100000.0, 1.0, 300, 300);

		width.ShouldBe(300u);
		height.ShouldBe(1u);
	}

	/// <summary>
	/// ページサイズが不正な場合は枠の大きさを返すことを検証します。
	/// </summary>
	/// <param name="pageWidth">ページの幅。</param>
	/// <param name="pageHeight">ページの高さ。</param>
	[Theory]
	[InlineData(0.0, 100.0)]
	[InlineData(100.0, -1.0)]
	[InlineData(double.NaN, 100.0)]
	[InlineData(100.0, double.PositiveInfinity)]
	public void FitWithin_InvalidPageSize_ReturnsFrameSize(double pageWidth, double pageHeight) {
		var (width, height) = PdfRenderSize.FitWithin(pageWidth, pageHeight, 300, 200);

		width.ShouldBe(300u);
		height.ShouldBe(200u);
	}

	/// <summary>
	/// 表示領域の大きさが分かる場合は、ページの縦横比を保ったまま表示領域に収まる大きさで描画することを検証します。
	/// 表示領域がページより大きければ拡大して描き、くっきり表示します。
	/// </summary>
	/// <param name="viewportWidth">表示領域の幅（物理ピクセル）。</param>
	/// <param name="viewportHeight">表示領域の高さ（物理ピクセル）。</param>
	/// <param name="expectedWidth">期待する幅。</param>
	/// <param name="expectedHeight">期待する高さ。</param>
	[Theory]
	[InlineData(1000.0, 1000.0, 707, 1000)] // A4 縦を正方形の領域へ
	[InlineData(3000.0, 1500.0, 1060, 1500)] // 横長の領域では高さに合わせる
	[InlineData(1199.6, 2000.0, 1200, 1698)] // 端数は四捨五入する
	public void FitViewport_FitsPageIntoViewport(double viewportWidth, double viewportHeight, uint expectedWidth, uint expectedHeight) {
		var (width, height) = PdfRenderSize.FitViewport(595.0, 842.0, viewportWidth, viewportHeight);

		width.ShouldBe(expectedWidth);
		height.ShouldBe(expectedHeight);
	}

	/// <summary>
	/// 大きな表示領域でも、1 辺が上限を超えないことを検証します。
	/// </summary>
	[Fact]
	public void FitViewport_LargeViewport_IsCappedAtMaxSide() {
		var (width, height) = PdfRenderSize.FitViewport(595.0, 842.0, 10000.0, 10000.0);

		height.ShouldBe((uint)PdfRenderSize.MaxViewportRenderSide);
		width.ShouldBe(2894u);
	}

	/// <summary>
	/// 表示領域の大きさが分からない場合（レイアウト前）は、ページの大きさで描画し、上限を超える場合だけ縮めることを検証します。
	/// </summary>
	/// <param name="viewportWidth">表示領域の幅。</param>
	/// <param name="viewportHeight">表示領域の高さ。</param>
	[Theory]
	[InlineData(0.0, 0.0)]
	[InlineData(0.5, 800.0)]
	[InlineData(double.NaN, 800.0)]
	public void FitViewport_UnknownViewport_UsesPageSize(double viewportWidth, double viewportHeight) {
		var (width, height) = PdfRenderSize.FitViewport(595.0, 842.0, viewportWidth, viewportHeight);
		width.ShouldBe(595u);
		height.ShouldBe(842u);

		var (largeWidth, largeHeight) = PdfRenderSize.FitViewport(10000.0, 5000.0, viewportWidth, viewportHeight, maxSide: 2000);
		largeWidth.ShouldBe(2000u);
		largeHeight.ShouldBe(1000u);
	}

	/// <summary>
	/// 表示領域もページサイズも分からない場合は、上限の大きさの正方形を返すことを検証します。
	/// </summary>
	[Fact]
	public void FitViewport_UnknownViewportAndInvalidPage_ReturnsMaxSquare() {
		var (width, height) = PdfRenderSize.FitViewport(0.0, 0.0, 0.0, 0.0, maxSide: 1024);

		width.ShouldBe(1024u);
		height.ShouldBe(1024u);
	}

	/// <summary>
	/// 描画が 1 割を超えて大きくなる場合だけ描き直し、小さくなる場合やわずかな差では描き直さないことを検証します。
	/// </summary>
	/// <param name="candidateWidth">表示領域に合わせた描画の幅。</param>
	/// <param name="candidateHeight">表示領域に合わせた描画の高さ。</param>
	/// <param name="expected">描き直すべきかどうか。</param>
	[Theory]
	[InlineData(1000u, 1414u, false)] // 同じ大きさ
	[InlineData(1100u, 1555u, false)] // ちょうど 1 割大きい
	[InlineData(1101u, 1414u, true)] // 幅が 1 割を超えて大きい
	[InlineData(1000u, 1556u, true)] // 高さが 1 割を超えて大きい
	[InlineData(500u, 707u, false)] // 小さくなる
	public void ShouldRerender_OnlyWhenNoticeablyLarger(uint candidateWidth, uint candidateHeight, bool expected) {
		PdfRenderSize.ShouldRerender(1000u, 1414u, candidateWidth, candidateHeight).ShouldBe(expected);
	}
}