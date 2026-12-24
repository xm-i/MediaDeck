using MediaDeck.Core.Models.Tags;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tags;

/// <summary>
/// <see cref="TagHierarchy"/> の単体テスト。
/// </summary>
public class TagHierarchyTests {
	// 1 ─┬ 2 ── 4
	//    └ 3
	// 5
	private static readonly (int TagId, int? ParentTagId)[] Sample = [(1, null), (2, 1), (3, 1), (4, 2), (5, null)];

	private static readonly int[] OrphanCandidates = [4, 3];

	private static int? ParentOf(int id) {
		return Sample.FirstOrDefault(x => x.TagId == id).ParentTagId;
	}

	[Fact]
	public void GetSelfAndDescendantIds_ReturnsWholeSubtree() {
		TagHierarchy.GetSelfAndDescendantIds(Sample, 1).ShouldBe([1, 2, 3, 4], ignoreOrder: true);
		TagHierarchy.GetSelfAndDescendantIds(Sample, 2).ShouldBe([2, 4], ignoreOrder: true);
		TagHierarchy.GetSelfAndDescendantIds(Sample, 5).ShouldBe([5]);
	}

	[Fact]
	public void GetSelfAndDescendantIds_StopsOnCycle() {
		(int, int?)[] cyclic = [(1, 2), (2, 1)];
		TagHierarchy.GetSelfAndDescendantIds(cyclic, 1).ShouldBe([1, 2], ignoreOrder: true);
	}

	[Theory]
	[InlineData(4, 5, true)]
	[InlineData(4, null, true)]
	[InlineData(1, 4, false)]
	[InlineData(1, 1, false)]
	[InlineData(2, 4, false)]
	[InlineData(3, 4, true)]
	public void CanSetParent_RejectsSelfAndDescendants(int tagId, int? newParentId, bool expected) {
		TagHierarchy.CanSetParent(ParentOf, tagId, newParentId).ShouldBe(expected);
	}

	[Fact]
	public void GetAncestorIds_ReturnsNearestFirst() {
		TagHierarchy.GetAncestorIds(ParentOf, 4).ShouldBe([2, 1]);
		TagHierarchy.GetAncestorIds(ParentOf, 5).ShouldBeEmpty();
	}

	[Fact]
	public void OrderAsTree_PlacesChildrenAfterParentWithDepth() {
		// 兄弟の順序は元の並び（ここでは 5, 3, 4, 1, 2）を保つ
		var items = new[] { 5, 3, 4, 1, 2 };

		var result = TagHierarchy.OrderAsTree(items, x => x, ParentOf);

		result.Select(x => (x.Item, x.Depth)).ShouldBe([(5, 0), (1, 0), (3, 1), (2, 1), (4, 2)]);
	}

	[Fact]
	public void OrderAsTree_TreatsItemsWhoseParentIsMissingAsRoots() {
		var result = TagHierarchy.OrderAsTree(OrphanCandidates, x => x, ParentOf);

		result.Select(x => (x.Item, x.Depth)).ShouldBe([(4, 0), (3, 0)]);
	}

	[Fact]
	public void OrderAsTree_KeepsItemsInCycle() {
		(int Id, int? Parent)[] cyclic = [(1, 2), (2, 1)];

		var result = TagHierarchy.OrderAsTree(cyclic, x => x.Id, x => x.Parent);

		result.Count.ShouldBe(2);
	}
}