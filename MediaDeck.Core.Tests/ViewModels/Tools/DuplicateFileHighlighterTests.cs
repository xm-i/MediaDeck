using MediaDeck.ViewModels.Tools;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="DuplicateFileHighlighter"/> のユニットテスト。
/// </summary>
public class DuplicateFileHighlighterTests {
	/// <summary>
	/// 最大値を持つ要素だけに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_MarksOnlyMaximum() {
		DuplicateFileHighlighter.MarkLargest(new[] { 1, 5, 3 }).ShouldBe(new[] { false, true, false });
	}

	/// <summary>
	/// 最大値が複数ある場合はすべてに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_TiedMaximum_MarksAllTied() {
		DuplicateFileHighlighter.MarkLargest(new[] { 4, 0, 4 }).ShouldBe(new[] { true, false, true });
	}

	/// <summary>
	/// すべて同じ値の場合はどれにも印が付かないことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_AllSame_MarksNothing() {
		DuplicateFileHighlighter.MarkLargest(new[] { 2, 2, 2 }).ShouldBe(new[] { false, false, false });
	}

	/// <summary>
	/// 要素が 1 つ以下の場合はどれにも印が付かないことを検証します。
	/// </summary>
	[Fact]
	public void MarkLargest_SingleOrEmpty_MarksNothing() {
		DuplicateFileHighlighter.MarkLargest(new[] { 7 }).ShouldBe(new[] { false });
		DuplicateFileHighlighter.MarkLargest(Array.Empty<int>()).ShouldBeEmpty();
	}

	/// <summary>
	/// 最小値を持つ要素だけに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void MarkSmallest_MarksOnlyMinimum() {
		var values = new[] { new DateTime(2024, 5, 10), new DateTime(2024, 5, 3), new DateTime(2024, 6, 1) };
		DuplicateFileHighlighter.MarkSmallest(values).ShouldBe(new[] { false, true, false });
	}
}