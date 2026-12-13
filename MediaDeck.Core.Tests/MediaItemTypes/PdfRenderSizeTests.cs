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
}