using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ShrinkableRowLayout"/> の単体テスト。
/// </summary>
public sealed class ShrinkableRowLayoutTests {
	private const double Spacing = 10;
	private const double MinShrunkWidth = 50;

	/// <summary>
	/// 縮めてよい要素が 1 つのとき、幅が足りない分だけその要素が縮み、最小の幅でも入らなくなると後ろの要素から隠れることを検証します。
	/// </summary>
	/// <param name="availableWidth">使える幅</param>
	/// <param name="expected">要素ごとの幅</param>
	[Theory]
	// 全部収まる
	[InlineData(double.PositiveInfinity, new double[] { 200, 80, 40 })]
	[InlineData(340, new double[] { 200, 80, 40 })]
	// 足りない分だけ縮む
	[InlineData(339, new double[] { 199, 80, 40 })]
	[InlineData(190, new double[] { 50, 80, 40 })]
	// 後ろの要素から隠し、空いた分だけ戻す
	[InlineData(189, new double[] { 99, 80, 0 })]
	[InlineData(140, new double[] { 50, 80, 0 })]
	[InlineData(139, new double[] { 139, 0, 0 })]
	// 先頭の要素だけは、最小の幅より狭くても残す
	[InlineData(30, new double[] { 30, 0, 0 })]
	[InlineData(0, new double[] { 0, 0, 0 })]
	public void CalculateWidths_ShrinksThenHidesFromEnd(double availableWidth, double[] expected) {
		Calculate(availableWidth, new(200, true), new(80, false), new(40, false)).ShouldBe(expected);
	}

	/// <summary>
	/// 縮めてよい要素がいくつもあるとき、長いものから同じ幅にそろえて縮み、短いものはそのまま残ることを検証します。
	/// </summary>
	/// <param name="availableWidth">使える幅</param>
	/// <param name="expected">要素ごとの幅</param>
	[Theory]
	[InlineData(520, new double[] { 60, 100, 300, 30 })]
	[InlineData(400, new double[] { 60, 100, 180, 30 })]
	[InlineData(300, new double[] { 60, 90, 90, 30 })]
	// 最小の幅より短い要素は、縮めない
	[InlineData(210, new double[] { 50, 50, 50, 30 })]
	[InlineData(209, new double[] { 60, 64.5, 64.5, 0 })]
	public void CalculateWidths_ShrinksLongestFirst(double availableWidth, double[] expected) {
		Calculate(availableWidth, new(60, true), new(100, true), new(300, true), new(30, false)).ShouldBe(expected);
	}

	/// <summary>
	/// 縮めてよい要素がないときは後ろから隠し、先頭の要素だけでも入らなければ使える幅に切り詰めることを検証します。
	/// </summary>
	/// <param name="availableWidth">使える幅</param>
	/// <param name="expected">要素ごとの幅</param>
	[Theory]
	[InlineData(150, new double[] { 100, 40 })]
	[InlineData(149, new double[] { 100, 0 })]
	[InlineData(70, new double[] { 70, 0 })]
	public void CalculateWidths_WithoutShrinkableItem_HidesFromEnd(double availableWidth, double[] expected) {
		Calculate(availableWidth, new(100, false), new(40, false)).ShouldBe(expected);
	}

	/// <summary>
	/// 要素がないときは空になることを検証します。
	/// </summary>
	[Fact]
	public void CalculateWidths_WithoutItems_ReturnsEmpty() {
		Calculate(100).ShouldBeEmpty();
	}

	/// <summary>
	/// 決まった間隔と最小の幅で計算します。
	/// </summary>
	/// <param name="availableWidth">使える幅</param>
	/// <param name="items">要素</param>
	/// <returns>要素ごとの幅</returns>
	private static double[] Calculate(double availableWidth, params ShrinkableRowItem[] items) {
		return ShrinkableRowLayout.CalculateWidths(availableWidth, Spacing, MinShrunkWidth, items);
	}
}