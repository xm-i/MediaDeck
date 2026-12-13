using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="ListViewerViewModel.ToRowHeight"/> の単体テスト。
/// </summary>
public sealed class ListViewerRowHeightTests {
	/// <summary>
	/// サムネイルサイズの 1/4 を 4px 単位に丸め、最小 32px・最大 128px に収めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(50, 32)]
	[InlineData(150, 36)]
	[InlineData(200, 52)]
	[InlineData(300, 76)]
	[InlineData(500, 124)]
	[InlineData(1000, 128)]
	public void ToRowHeight_ScalesAndClamps(int itemSize, double expected) {
		ListViewerViewModel.ToRowHeight(itemSize).ShouldBe(expected);
	}
}