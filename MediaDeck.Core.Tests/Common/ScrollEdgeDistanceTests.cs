using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ScrollEdgeDistance"/> の単体テスト。
/// </summary>
public sealed class ScrollEdgeDistanceTests {
	/// <summary>
	/// 位置がピクセルの一覧で、スクロールできる方向だけ距離が出て、範囲外の位置や計算誤差では 0 になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0, 0, 0)]
	[InlineData(0, 100, 0, 100)]
	[InlineData(30, 100, 30, 70)]
	[InlineData(100, 100, 100, 0)]
	// 一覧が縮んだ・ウィンドウが広がった直後で、位置だけ古い値のまま
	[InlineData(80, 0, 0, 0)]
	[InlineData(80, 50, 50, 0)]
	// 引っ張って端を越えている
	[InlineData(-20, 100, 0, 100)]
	// 小数の計算誤差
	[InlineData(0.01, 0.01, 0, 0)]
	[InlineData(99.99, 100, 99.99, 0)]
	public void FromPixels_ReturnsDistanceOnlyForScrollableDirection(double offset, double scrollableLength, double leading, double trailing) {
		var distance = ScrollEdgeDistance.FromPixels(offset, scrollableLength);

		distance.Leading.ShouldBe(leading, 0.0001);
		distance.Trailing.ShouldBe(trailing, 0.0001);
	}

	/// <summary>
	/// 位置が項目の数の一覧で、すべての項目が収まっているときは、位置が 2 でもどちらの方向も 0 になることを検証します。
	/// </summary>
	[Fact]
	public void FromItems_WhenAllItemsFit_ReturnsZero() {
		ScrollEdgeDistance.FromItems(offset: 2, scrollableLength: 2, viewportItemCount: 6, viewportLength: 460)
			.ShouldBe(default(ScrollEdgeDistance));
	}

	/// <summary>
	/// 位置が項目の数の一覧で、隠れている項目の数がピクセルの距離に換算されることを検証します。
	/// </summary>
	[Theory]
	// 10 項目のうち 6 項目が見えている (1 項目 64px)
	[InlineData(2, 0, 256)]
	[InlineData(3, 64, 192)]
	[InlineData(5.5, 224, 32)]
	[InlineData(6, 256, 0)]
	public void FromItems_WhenScrollable_ConvertsHiddenItemsToPixels(double offset, double leading, double trailing) {
		var distance = ScrollEdgeDistance.FromItems(offset, scrollableLength: 6, viewportItemCount: 6, viewportLength: 384);

		distance.Leading.ShouldBe(leading, 0.0001);
		distance.Trailing.ShouldBe(trailing, 0.0001);
	}

	/// <summary>
	/// 位置が項目の数の一覧で、最初の表示の前や表示領域がつぶれているときは、どちらの方向も 0 になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0, 0, 0)]
	[InlineData(2, 12, 0, 384)]
	[InlineData(2, 12, double.NaN, 384)]
	[InlineData(2, 12, 6, 0)]
	public void FromItems_WhenNothingIsVisible_ReturnsZero(double offset, double scrollableLength, double viewportItemCount, double viewportLength) {
		ScrollEdgeDistance.FromItems(offset, scrollableLength, viewportItemCount, viewportLength)
			.ShouldBe(default(ScrollEdgeDistance));
	}
}