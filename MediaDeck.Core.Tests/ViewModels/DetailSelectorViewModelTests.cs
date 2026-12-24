using MediaDeck.ViewModels.Panes.DetailPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="DetailSelectorViewModel"/> の単体テスト。
/// </summary>
public sealed class DetailSelectorViewModelTests {
	/// <summary>
	/// 下段の最大の高さが、上段の最小の高さと境目を除いた残りになり、下段の最小の高さは下回らないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(800, 8, 672)]
	[InlineData(248, 8, 120)]
	[InlineData(150, 8, 120)]
	public void CalculateTagsPaneMaxHeight_KeepsMinHeights(double containerHeight, double splitterHeight, double expected) {
		DetailSelectorViewModel.CalculateTagsPaneMaxHeight(containerHeight, splitterHeight).ShouldBe(expected);
	}

	/// <summary>
	/// 領域の高さがまだ決まっていないときは、下段の高さを制限しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(0)]
	[InlineData(double.NaN)]
	public void CalculateTagsPaneMaxHeight_ReturnsInfinity_WhenHeightIsUnknown(double containerHeight) {
		DetailSelectorViewModel.CalculateTagsPaneMaxHeight(containerHeight, 8).ShouldBe(double.PositiveInfinity);
	}
}