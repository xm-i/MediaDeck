using MediaDeck.Common.Extensions;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="RandomEx"/> の単体テスト。
/// </summary>
public class RandomExTests {
	/// <summary>
	/// 今の位置以外のすべてから選び、今の位置がない場合や範囲外の場合はすべてから選ぶことを検証します。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <param name="currentIndex">今の位置。</param>
	/// <param name="expected">選ばれるはずの位置。</param>
	[Theory]
	[InlineData(4, 0, new[] { 1, 2, 3 })]
	[InlineData(4, 2, new[] { 0, 1, 3 })]
	[InlineData(4, 3, new[] { 0, 1, 2 })]
	[InlineData(4, -1, new[] { 0, 1, 2, 3 })]
	[InlineData(4, 4, new[] { 0, 1, 2, 3 })]
	[InlineData(2, 1, new[] { 0 })]
	[InlineData(1, 0, new[] { 0 })]
	[InlineData(1, -1, new[] { 0 })]
	[InlineData(0, -1, new[] { -1 })]
	public void NextOtherIndex_PicksEveryIndexExceptCurrent(int count, int currentIndex, int[] expected) {
		var random = new Random(1);

		Enumerable.Range(0, 200).Select(_ => random.NextOtherIndex(count, currentIndex)).Distinct().ShouldBe(expected, ignoreOrder: true);
	}

	/// <summary>
	/// 今のもの以外を選び、1 件だけの場合はそれを、空の場合は null を返すことを検証します。
	/// </summary>
	[Fact]
	public void NextOther_PicksOtherItem() {
		var random = new Random(1);

		Enumerable.Range(0, 100).Select(_ => random.NextOther(["a", "b", "c"], x => x == "b")).Distinct().ShouldBe(["a", "c"], ignoreOrder: true);
		Enumerable.Range(0, 100).Select(_ => random.NextOther(["a", "b", "c"], _ => false)).Distinct().ShouldBe(["a", "b", "c"], ignoreOrder: true);
		random.NextOther(["a"], x => x == "a").ShouldBe("a");
		random.NextOther<string>([], _ => true).ShouldBeNull();
	}
}