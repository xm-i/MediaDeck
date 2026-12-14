using MediaDeck.Core.Services.DuplicateFileDetector;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.DuplicateFileDetector;

/// <summary>
/// <see cref="SimilarImageGrouper"/> のユニットテスト。
/// </summary>
public class SimilarImageGrouperTests {
	[Theory]
	[InlineData(0L, 0L, 0)]
	[InlineData(0b1011L, 0b0001L, 2)]
	[InlineData(0L, -1L, 64)]
	public void Distance_CountsDifferentBits(long a, long b, int expected) {
		SimilarImageGrouper.Distance(a, b).ShouldBe(expected);
	}

	[Fact]
	public void Group_JoinsChainsWithinThreshold() {
		// 1-2 と 2-3 は近いが 1-3 は遠い: つながっているので 1 グループになる
		var items = new (long Id, long Hash)[] {
			(1, 0b0000),
			(2, 0b0011),
			(3, 0b1111),
			(4, -1L),
		};

		var groups = SimilarImageGrouper.Group(items, 2);

		groups.ShouldHaveSingleItem().ShouldBe([1L, 2L, 3L], ignoreOrder: true);
	}

	[Fact]
	public void Group_WithZeroThreshold_GroupsOnlyIdenticalHashes() {
		var items = new (long Id, long Hash)[] {
			(1, 5),
			(2, 5),
			(3, 4),
		};

		SimilarImageGrouper.Group(items, 0).ShouldHaveSingleItem().ShouldBe([1L, 2L], ignoreOrder: true);
	}
}