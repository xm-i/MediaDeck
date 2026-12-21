using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="PagedPreviewNavigation"/> のテスト。
/// </summary>
public sealed class PagedPreviewNavigationTests {
	/// <summary>
	/// ページ移動が先頭・末尾で止まることを検証します。
	/// </summary>
	/// <param name="current">今のページ位置。</param>
	/// <param name="delta">進める数。</param>
	/// <param name="count">ページ数。</param>
	/// <param name="expected">期待するページ位置。</param>
	[Theory]
	[InlineData(0, 1, 3, 1)]
	[InlineData(2, 1, 3, 2)]
	[InlineData(0, -1, 3, 0)]
	[InlineData(1, -5, 3, 0)]
	[InlineData(0, 1, 0, 0)]
	public void MovePage_ClampsToRange(int current, int delta, int count, int expected) {
		PagedPreviewNavigation.MovePage(current, delta, count).ShouldBe(expected);
	}

	/// <summary>
	/// 1 始まりのページ番号を 0 始まりの位置に直し、範囲外の番号は先頭・末尾に寄せることを検証します。
	/// </summary>
	/// <param name="pageNumber">ページ番号（1 始まり）。</param>
	/// <param name="count">ページ数。</param>
	/// <param name="expected">期待するページ位置（0 始まり）。</param>
	[Theory]
	[InlineData(1, 10, 0)]
	[InlineData(5, 10, 4)]
	[InlineData(10, 10, 9)]
	[InlineData(11, 10, 9)]
	[InlineData(0, 10, 0)]
	[InlineData(-3, 10, 0)]
	[InlineData(3, 0, 0)]
	public void ToPageIndex_ConvertsAndClamps(int pageNumber, int count, int expected) {
		PagedPreviewNavigation.ToPageIndex(pageNumber, count).ShouldBe(expected);
	}

	/// <summary>
	/// 先読み対象が進行方向を優先し、先頭・末尾を超えないことを検証します。
	/// </summary>
	/// <param name="current">今のページ位置。</param>
	/// <param name="lastDelta">直近の移動方向。</param>
	/// <param name="count">ページ数。</param>
	/// <param name="expected">期待する先読み対象。</param>
	[Theory]
	[InlineData(0, 1, 5, new[] { 1 })]
	[InlineData(2, 1, 5, new[] { 3, 1 })]
	[InlineData(2, -1, 5, new[] { 1, 3 })]
	[InlineData(4, 1, 5, new[] { 3 })]
	[InlineData(0, 1, 1, new int[0])]
	[InlineData(5, 1, 5, new int[0])]
	public void GetPrefetchPageIndices_PrioritizesTravelDirection(int current, int lastDelta, int count, int[] expected) {
		PagedPreviewNavigation.GetPrefetchPageIndices(current, lastDelta, count).ShouldBe(expected);
	}
}