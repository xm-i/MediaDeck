using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="MapViewerViewModel"/> のテスト。
/// </summary>
public class MapViewerViewModelTests {
	/// <summary>
	/// 地図の範囲の条件を OR のすべての行に加えることを検証します。
	/// </summary>
	[Fact]
	public void AddToAllRows_AddsBoundsToEveryRow() {
		var word1 = new WordSearchCondition { Word = "a" };
		var word2 = new WordSearchCondition { Word = "b" };
		var list = new List<ISearchCondition> { word1, new OrSeparatorSearchCondition(), word2 };
		var bounds = new GeoBoundsSearchCondition { North = 1, South = 0, West = 0, East = 1 };

		MapViewerViewModel.AddToAllRows(list, bounds);

		var rows = SearchConditionRows.Split(list);
		rows.Count.ShouldBe(2);
		rows[0].ShouldContain(bounds);
		rows[0].ShouldContain(word1);
		rows[1].ShouldContain(bounds);
		rows[1].ShouldContain(word2);
	}

	/// <summary>
	/// 既にある地図の範囲の条件は新しい条件に置き換えることを検証します。
	/// </summary>
	[Fact]
	public void AddToAllRows_ReplacesExistingBounds() {
		var old = new GeoBoundsSearchCondition { North = 50, South = 40, West = 0, East = 10 };
		var list = new List<ISearchCondition> { old };
		var bounds = new GeoBoundsSearchCondition { North = 1, South = 0, West = 0, East = 1 };

		MapViewerViewModel.AddToAllRows(list, bounds);

		list.ShouldHaveSingleItem().ShouldBe(bounds);
	}
}