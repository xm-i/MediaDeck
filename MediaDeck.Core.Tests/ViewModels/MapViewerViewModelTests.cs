using System.Drawing;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="MapViewerViewModel"/> のテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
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

	/// <summary>
	/// 地図を開いたまま起動したときも、読み込みが終わると、すべてのファイルが入るように合わせることを検証します。
	/// </summary>
	[Fact]
	public void FitToItemsIfPending_FitsAfterFilesAreLoaded() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 10, 20), (2, 20, 40));
		var map = env.ViewerSelector.MapViewerViewModel;
		map.FitToItemsIfPending(800, 600);
		(map.Center.Value.Latitude, map.Center.Value.Longitude).ShouldBe((35, 135));

		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 2);
		map.FitToItemsIfPending(0, 0);
		(map.Center.Value.Latitude, map.Center.Value.Longitude).ShouldBe((35, 135), "大きさが決まるまでは合わせない");
		map.FitToItemsIfPending(800, 600);

		(map.Center.Value.Latitude, map.Center.Value.Longitude).ShouldBe((15, 30));
	}

	/// <summary>
	/// ほかのビューアから戻ったときは見ていた場所のままにし、ほかのビューアで検索し直したときだけ合わせ直すことを検証します。
	/// </summary>
	[Fact]
	public void FitToItemsIfPending_KeepsPositionUntilSearchedInAnotherViewer() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 10, 20), (2, 20, 40));
		var map = env.ViewerSelector.MapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 2);
		map.FitToItemsIfPending(800, 600);
		var moved = new Mock<ILocation>().Object;
		map.Center.Value = moved;

		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.DetailViewerViewModel;
		env.ViewerSelector.SelectedViewerPane.Value = map;
		map.FitToItemsIfPending(800, 600);
		map.Center.Value.ShouldBeSameAs(moved);

		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.WrapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => map.MediaContentLibraryViewModel.IsSearching.Value);
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 2);
		env.ViewerSelector.SelectedViewerPane.Value = map;
		map.FitToItemsIfPending(800, 600);
		map.Center.Value.Latitude.ShouldBe(15);
	}

	/// <summary>
	/// 別のファイルを選んだあとにピンを選ぶと、詳細表示に切り替えたときに、ピンに含まれるファイルが表示されることを検証します。
	/// </summary>
	/// <param name="pinnedIds">ピンに含まれるファイルの ID。</param>
	[Theory]
	[InlineData(2L)]
	[InlineData(2L, 3L)]
	public void SelectPin_DetailViewerShowsFileInPin(params long[] pinnedIds) {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 10, 20), (2, 20, 40), (3, 20, 41));
		var map = env.ViewerSelector.MapViewerViewModel;
		var library = map.MediaContentLibraryViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !library.IsSearching.Value && library.Files.Count == 3);
		var previous = library.Files.Single(x => x.FileModel.Id == 1);
		library.SelectedFiles.Value = [previous];
		library.SelectedFile.Value = previous;
		var pinned = library.Files.Where(x => pinnedIds.Contains(x.FileModel.Id)).ToArray();
		using var pin = new MapPinViewModel(pinned[0], new MediaDeck.Core.Models.Maps.Rectangle(new Point(0, 0), new Size(100, 100)));
		foreach (var file in pinned.Skip(1)) {
			pin.AddItem(file);
		}

		map.SelectPin(pin);

		library.SelectedFiles.Value.ShouldBe(pinned);
		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.DetailViewerViewModel;
		env.ViewerSelector.DetailViewerViewModel.SelectedFile.Value.ShouldNotBeNull().FileModel.Id.ShouldBe(pinnedIds[0]);
	}
}