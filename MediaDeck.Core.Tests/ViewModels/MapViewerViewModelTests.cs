using System.Drawing;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.DependencyInjection;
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

	/// <summary>
	/// 2 回目のピン更新で、代表アイテムと位置が同じピンは破棄されず同じインスタンスが再利用されることを検証します。
	/// </summary>
	[Fact]
	public void UpdateItemsForMapView_ReusesExistingPinInstanceWhenCoreMatches() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 35.0, 135.0), (2, 35.001, 135.001));
		var map = env.ViewerSelector.MapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 2);

		map.BoundsNorthWest.Value = CreateLocation(40, 130);
		map.BoundsSouthEast.Value = CreateLocation(30, 140);

		// 1 回目は離れているため 2 本のピンになる
		map.UpdateItemsForMapView(loc => loc.Latitude < 35.0005 ? new Point(100, 100) : new Point(300, 300), 64, 72);
		map.MapPins.Select(x => x.Core.FileModel.Id).ShouldBe([1, 2], ignoreOrder: true);
		var firstPin = map.MapPins.Single(x => x.Core.FileModel.Id == 1);
		firstPin.IsCluster.Value.ShouldBeFalse();

		// 2 回目は重なって 1 本のクラスターになるが、代表 ID=1 のピンインスタンスは再利用される
		map.UpdateItemsForMapView(_ => new Point(100, 100), 64, 72);
		map.MapPins.ShouldHaveSingleItem().ShouldBeSameAs(firstPin);
		firstPin.Count.Value.ShouldBe(2);
		firstPin.IsCluster.Value.ShouldBeTrue();
		firstPin.DisposeState.ShouldBe(MediaDeck.Common.Base.DisposeState.NotDisposed);
	}

	/// <summary>
	/// 通常境界の外側でも拡張境界の内側にあるアイテムはピンとして生成されることを検証します。
	/// </summary>
	[Fact]
	public void UpdateItemsForMapView_IncludesItemsInsideExtendedBounds() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 35.0, 135.0), (2, 36.2, 135.0));
		var map = env.ViewerSelector.MapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 2);

		map.BoundsNorthWest.Value = CreateLocation(36.0, 130.0);
		map.BoundsSouthEast.Value = CreateLocation(34.0, 140.0);

		// 通常境界だけでは ID=2 は含まれない
		map.UpdateItemsForMapView(loc => new Point(100, (int)((36.0 - loc.Latitude) * 100)), 64, 72);
		map.MapPins.Select(x => x.Core.FileModel.Id).ShouldBe([1L]);

		// 拡張境界を渡すと ID=2 も生成される
		map.UpdateItemsForMapView(
			loc => new Point(100, (int)((36.0 - loc.Latitude) * 100)),
			64,
			72,
			CreateLocation(37.0, 129.0),
			CreateLocation(33.0, 141.0));
		map.MapPins.Select(x => x.Core.FileModel.Id).Order().ShouldBe([1L, 2L]);
	}

	/// <summary>
	/// クラスターの範囲取得が、同一座標と広がりのある座標を正しく判定することを検証します。
	/// </summary>
	[Fact]
	public void GetLocationBounds_DetectsSpreadCorrectly() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations((1, 35.0, 135.0), (2, 35.0, 135.0), (3, 35.5, 135.2));
		var map = env.ViewerSelector.MapViewerViewModel;
		var library = map.MediaContentLibraryViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !library.IsSearching.Value && library.Files.Count == 3);

		var items = library.Files.ToDictionary(x => x.FileModel.Id);
		using var samePin = new MapPinViewModel(items[1], [items[1], items[2]], new MediaDeck.Core.Models.Maps.Rectangle(new Point(0, 0), new Size(64, 72)));
		samePin.GetLocationBounds().HasSpread.ShouldBeFalse();

		using var spreadPin = new MapPinViewModel(items[1], [items[1], items[3]], new MediaDeck.Core.Models.Maps.Rectangle(new Point(0, 0), new Size(64, 72)));
		var bounds = spreadPin.GetLocationBounds();
		bounds.HasSpread.ShouldBeTrue();
		bounds.MinLat.ShouldBe(35.0, 1e-9);
		bounds.MaxLat.ShouldBe(35.5, 1e-9);
		bounds.MinLon.ShouldBe(135.0, 1e-9);
		bounds.MaxLon.ShouldBe(135.2, 1e-9);
	}

	/// <summary>
	/// 検索結果があるのに位置情報付きファイルが 0 件の場合に案内表示フラグが立つことを検証します。
	/// </summary>
	[Fact]
	public void ShowNoLocatedItemsNotice_ReflectsLocatedItemCount() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.Seed((1, new DateTime(2026, 1, 1)));
		var map = env.ViewerSelector.MapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == 1);

		map.LocatedItemCount.Value.ShouldBe(0);
		map.HasLocatedItems.Value.ShouldBeFalse();
		map.ShowNoLocatedItemsNotice.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 同一座標に大量のアイテムが集まっても重複なく 1 つのクラスターにまとまることを検証します。
	/// </summary>
	[Fact]
	public void UpdateItemsForMapView_ClustersManyItemsAtSameLocation() {
		const int totalItems = 500;
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		env.SeedLocations(Enumerable.Range(1, totalItems).Select(i => ((long)i, 35.68, 139.76)).ToArray());
		var map = env.ViewerSelector.MapViewerViewModel;
		map.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !map.MediaContentLibraryViewModel.IsSearching.Value && map.MediaContentLibraryViewModel.Files.Count == totalItems);

		map.BoundsNorthWest.Value = CreateLocation(40, 130);
		map.BoundsSouthEast.Value = CreateLocation(30, 145);
		map.UpdateItemsForMapView(_ => new Point(200, 200), 64, 72);

		var pin = map.MapPins.ShouldHaveSingleItem();
		pin.Count.Value.ShouldBe(totalItems);
		pin.Items.Count.ShouldBe(totalItems);
		pin.IsCluster.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 複数の <see cref="MapViewerViewModel"/> が同じ <see cref="UiConfigModel.MapStyle"/> の変更に即時追従することを検証します。
	/// </summary>
	[Fact]
	public void MapStyle_ReflectsAndTracksUiConfigAcrossInstances() {
		using var env = new ViewerTestEnvironment(ViewerType.Map);
		using var secondScope = env.RootProvider.CreateScope();
		var secondSelector = secondScope.ServiceProvider.GetRequiredService<ViewerSelectorViewModel>();
		var uiConfig = env.RootProvider.GetRequiredService<UiConfigModel>();

		var map1 = env.ViewerSelector.MapViewerViewModel;
		var map2 = secondSelector.MapViewerViewModel;
		map1.MapStyle.CurrentValue.ShouldBe(MapStyle.OsmStandard);
		map2.MapStyle.CurrentValue.ShouldBe(MapStyle.OsmStandard);

		uiConfig.MapStyle.Value = MapStyle.GsiPale;
		map1.MapStyle.CurrentValue.ShouldBe(MapStyle.GsiPale);
		map2.MapStyle.CurrentValue.ShouldBe(MapStyle.GsiPale);

		uiConfig.MapStyle.Value = MapStyle.OpenTopoMap;
		map1.MapStyle.CurrentValue.ShouldBe(MapStyle.OpenTopoMap);
		map2.MapStyle.CurrentValue.ShouldBe(MapStyle.OpenTopoMap);
	}

	/// <summary>
	/// テスト用の位置情報モックを生成します。
	/// </summary>
	private static ILocation CreateLocation(double latitude, double longitude) {
		var mock = new Mock<ILocation>();
		mock.SetupGet(x => x.Latitude).Returns(latitude);
		mock.SetupGet(x => x.Longitude).Returns(longitude);
		return mock.Object;
	}
}