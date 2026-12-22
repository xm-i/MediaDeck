using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="WindowSizeCalculator"/> の単体テスト。
/// </summary>
public sealed class WindowSizeCalculatorTests {
	/// <summary>
	/// 拡大率 100% 基準の長さに拡大率が掛かり、使えない拡大率は 100% とみなすことを検証します。
	/// </summary>
	[Theory]
	[InlineData(500, 1.0, 500)]
	[InlineData(500, 1.5, 750)]
	[InlineData(500, 2.0, 1000)]
	[InlineData(501, 1.25, 626)]
	[InlineData(500, 0d, 500)]
	[InlineData(500, -1d, 500)]
	[InlineData(500, double.NaN, 500)]
	[InlineData(500, double.PositiveInfinity, 500)]
	public void ToPhysical_AppliesScale(int length, double scale, int expected) {
		WindowSizeCalculator.ToPhysical(length, scale).ShouldBe(expected);
	}

	/// <summary>
	/// 拡大率が同じなら長さは変わらず、違う場合は比率に応じて変わることを検証します。
	/// </summary>
	[Theory]
	[InlineData(1121, 1.5, 1.5, 1121)]
	[InlineData(1121, 1.75, 1.75, 1121)]
	[InlineData(1000, 1.0, 2.0, 2000)]
	[InlineData(1000, 2.0, 1.0, 500)]
	[InlineData(1500, 1.5, 1.25, 1250)]
	[InlineData(1000, 0d, 1.5, 1500)]
	public void ConvertScale_KeepsApparentSize(int length, double fromScale, double toScale, int expected) {
		WindowSizeCalculator.ConvertScale(length, fromScale, toScale).ShouldBe(expected);
	}

	/// <summary>
	/// 作業領域内の位置は変わらず、はみ出す位置は端にずれ、作業領域より大きい場合は始点にそろうことを検証します。
	/// </summary>
	[Theory]
	[InlineData(100, 500, 0, 1920, 100)]
	[InlineData(-50, 500, 0, 1920, 0)]
	[InlineData(1800, 500, 0, 1920, 1420)]
	[InlineData(-2000, 500, -1920, 1920, -1920)]
	[InlineData(300, 2000, 0, 1920, 0)]
	public void ClampPosition_KeepsWindowInArea(int position, int length, int areaStart, int areaLength, int expected) {
		WindowSizeCalculator.ClampPosition(position, length, areaStart, areaLength).ShouldBe(expected);
	}
}