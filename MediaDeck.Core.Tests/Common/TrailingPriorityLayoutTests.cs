using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="TrailingPriorityLayout"/> の単体テスト。
/// </summary>
public sealed class TrailingPriorityLayoutTests {
	/// <summary>
	/// 後ろの要素の幅を確保した残りだけが、前の要素に割り当てられることを検証します。
	/// </summary>
	[Theory]
	// 全部収まる
	[InlineData(300, 60, 232)]
	// 前の要素を縮めて収める
	[InlineData(134, 60, 66)]
	// 後ろの要素だけで埋まる
	[InlineData(68, 60, 0)]
	[InlineData(34, 60, 0)]
	// 後ろの要素が無いときは、間隔も空けずに全部使う
	[InlineData(134, 0, 134)]
	// 幅の制限が無い
	[InlineData(double.PositiveInfinity, 60, double.PositiveInfinity)]
	public void GetLeadingWidth_ReservesTrailingWidthFirst(double availableWidth, double trailingWidth, double expected) {
		TrailingPriorityLayout.GetLeadingWidth(availableWidth, trailingWidth, 8).ShouldBe(expected);
	}

	/// <summary>
	/// 後ろの要素が前の要素のすぐ後ろに並び、前の要素が無いときは左端に来ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(110, 118)]
	[InlineData(0, 0)]
	public void GetTrailingOffset_FollowsLeadingElement(double leadingWidth, double expected) {
		TrailingPriorityLayout.GetTrailingOffset(leadingWidth, 8).ShouldBe(expected);
	}
}