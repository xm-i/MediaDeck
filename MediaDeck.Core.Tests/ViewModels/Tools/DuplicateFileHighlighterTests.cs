using MediaDeck.ViewModels.Tools;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="DuplicateFileHighlighter"/> のユニットテスト。
/// </summary>
public class DuplicateFileHighlighterTests {
	private static readonly int[] DistinctValues = [1, 5, 3];
	private static readonly int[] TiedValues = [4, 0, 4];
	private static readonly int[] SameValues = [2, 2, 2];
	private static readonly int[] SingleValue = [7];
	private static readonly bool[] MiddleOnly = [false, true, false];
	private static readonly bool[] BothEnds = [true, false, true];
	private static readonly bool[] NoneOfThree = [false, false, false];
	private static readonly bool[] NoneOfOne = [false];

	/// <summary>
	/// 最大値を持つ要素だけに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_MarksOnlyMaximum() {
		DuplicateFileHighlighter.MarkLargest(DistinctValues).ShouldBe(MiddleOnly);
	}

	/// <summary>
	/// 最大値が複数ある場合はすべてに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_TiedMaximum_MarksAllTied() {
		DuplicateFileHighlighter.MarkLargest(TiedValues).ShouldBe(BothEnds);
	}

	/// <summary>
	/// すべて同じ値の場合はどれにも印が付かないことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_AllSame_MarksNothing() {
		DuplicateFileHighlighter.MarkLargest(SameValues).ShouldBe(NoneOfThree);
	}

	/// <summary>
	/// 要素が 1 つ以下の場合はどれにも印が付かないことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_SingleOrEmpty_MarksNothing() {
		DuplicateFileHighlighter.MarkLargest(SingleValue).ShouldBe(NoneOfOne);
		DuplicateFileHighlighter.MarkLargest(Array.Empty<int>()).ShouldBeEmpty();
	}

	/// <summary>
	/// 最小値を持つ要素だけに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkSmallest_MarksOnlyMinimum() {
		var values = new[] { new DateTime(2024, 5, 10), new DateTime(2024, 5, 3), new DateTime(2024, 6, 1) };
		DuplicateFileHighlighter.MarkSmallest(values).ShouldBe(MiddleOnly);
	}
}