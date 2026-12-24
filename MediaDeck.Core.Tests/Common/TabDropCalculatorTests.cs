using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="TabDropCalculator"/> の単体テスト。
/// </summary>
public sealed class TabDropCalculatorTests {
	/// <summary>
	/// タブの左半分ではそのタブの前、右半分ではそのタブの後ろに挿入されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0)]
	[InlineData(40, 0)]
	[InlineData(89, 0)]
	[InlineData(90, 1)]
	[InlineData(139, 1)]
	[InlineData(189, 1)]
	[InlineData(190, 2)]
	[InlineData(1000, 2)]
	public void GetInsertIndex_UsesTabCenterAsBoundary(double pointerX, int expected) {
		(double Left, double Width)[] tabs = [(40, 100), (140, 100)];

		TabDropCalculator.GetInsertIndex(pointerX, tabs).ShouldBe(expected);
	}

	/// <summary>
	/// タブが 1 つもない場合は先頭に挿入されることを検証します。
	/// </summary>
	[Fact]
	public void GetInsertIndex_ReturnsZeroWhenNoTabs() {
		TabDropCalculator.GetInsertIndex(100, []).ShouldBe(0);
	}

	/// <summary>
	/// タブ行の範囲と、許容する距離の境界を検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0, 0, true)]
	[InlineData(799, 41, 0, true)]
	[InlineData(800, 20, 0, false)]
	[InlineData(400, 42, 0, false)]
	[InlineData(-1, 20, 0, false)]
	[InlineData(400, -1, 0, false)]
	[InlineData(400, 57, 16, true)]
	[InlineData(400, 58, 16, false)]
	[InlineData(-16, -16, 16, true)]
	[InlineData(816, 20, 16, false)]
	public void IsInTabRow_IncludesTolerance(double x, double y, double tolerance, bool expected) {
		TabDropCalculator.IsInTabRow(x, y, 800, 42, tolerance).ShouldBe(expected);
	}
}