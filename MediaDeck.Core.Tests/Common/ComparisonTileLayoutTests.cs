using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ComparisonTileLayout"/> の単体テスト。
/// </summary>
public sealed class ComparisonTileLayoutTests {
	private const double Landscape = 3.0 / 2;
	private const double Portrait = 2.0 / 3;

	/// <summary>
	/// 枚数・縦横比・領域の形に応じて、画像がいちばん大きく映る列数になることを検証します。
	/// </summary>
	/// <param name="count">画像の枚数</param>
	/// <param name="aspectRatio">画像の縦横比</param>
	/// <param name="width">領域の幅</param>
	/// <param name="height">領域の高さ</param>
	/// <param name="expected">期待する列数</param>
	[Theory]
	// 横長の画面では、縦長の画像は横に並べ、横長の画像 4 枚は 2×2 にする
	[InlineData(1, Portrait, 1600, 900, 1)]
	[InlineData(2, Portrait, 1600, 900, 2)]
	[InlineData(3, Portrait, 1600, 900, 3)]
	[InlineData(4, Portrait, 1600, 900, 4)]
	[InlineData(2, Landscape, 1600, 900, 2)]
	[InlineData(4, Landscape, 1600, 900, 2)]
	// 縦長の領域では、横長の画像は縦に並べる
	[InlineData(2, Landscape, 700, 1400, 1)]
	[InlineData(3, Landscape, 700, 1400, 1)]
	// 縦に積むと説明だけで高さが足りなくなるときは、横に並べる
	[InlineData(2, Landscape, 700, 150, 2)]
	// どう並べても画像が映らないほど狭い
	[InlineData(3, Landscape, 700, 50, 3)]
	[InlineData(0, Landscape, 700, 900, 0)]
	public void SelectColumnCount_ShowsImagesAsLargeAsPossible(int count, double aspectRatio, double width, double height, int expected) {
		var aspectRatios = Enumerable.Repeat(aspectRatio, count).ToArray();

		ComparisonTileLayout.SelectColumnCount(aspectRatios, width, height, captionHeight: 80, spacing: 8).ShouldBe(expected);
	}

	/// <summary>
	/// 縦横比が正しくない画像があっても、残りの画像で列数を決めることを検証します。
	/// </summary>
	/// <param name="aspectRatio">正しくない縦横比</param>
	[Theory]
	[InlineData(0)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void SelectColumnCount_IgnoresInvalidAspectRatio(double aspectRatio) {
		ComparisonTileLayout.SelectColumnCount([aspectRatio, Landscape], 700, 1400, captionHeight: 80, spacing: 8).ShouldBe(1);
	}

	/// <summary>
	/// 間隔を除いた領域を、行と列で等分することを検証します。
	/// </summary>
	[Fact]
	public void GetTileSize_DividesAreaEqually() {
		ComparisonTileLayout.GetTileSize(3, 2, 1008, 608, 8).ShouldBe((500d, 300d));
		ComparisonTileLayout.GetTileSize(4, 4, 10, 100, 8).ShouldBe((0d, 100d));
		ComparisonTileLayout.GetTileSize(0, 0, 1008, 608, 8).ShouldBe((0d, 0d));
	}
}