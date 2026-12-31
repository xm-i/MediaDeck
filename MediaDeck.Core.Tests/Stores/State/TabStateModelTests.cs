using System.ComponentModel;
using System.Text.Json;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Store.SerializerContext;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.State;

public class TabStateModelTests {
	[Fact]
	public void ViewerStateModel_HasDefaultColumnsOnInitialization() {
		var viewerState = new ViewerStateModel();

		viewerState.IsGroupJumpPaneOpen.Value.ShouldBeTrue();
		viewerState.GroupJumpPaneWidth.Value.ShouldBe(200);
		viewerState.ListColumns.Count.ShouldBe(5);
		viewerState.ListColumns.Any(x => x.ColumnId == ListViewerColumnIds.FileName).ShouldBeTrue();
		viewerState.ListColumns.Any(x => x.ColumnId == ListViewerColumnIds.Resolution).ShouldBeTrue();
		viewerState.ListColumns.Any(x => x.ColumnId == ListViewerColumnIds.FileSize).ShouldBeTrue();
		viewerState.ListColumns.Any(x => x.ColumnId == ListViewerColumnIds.CreationTime).ShouldBeTrue();
		viewerState.ListColumns.Any(x => x.ColumnId == ListViewerColumnIds.Rate).ShouldBeTrue();
		viewerState.GetOrCreateColumnState(ListViewerColumnIds.Rate).Width.Value.ShouldBe(100);
	}

	[Fact]
	public void ViewerStateModel_GetOrCreateColumnState_ReturnsExistingOrCreatesNew() {
		var viewerState = new ViewerStateModel();
		var fileNameCol = viewerState.GetOrCreateColumnState(ListViewerColumnIds.FileName);
		fileNameCol.ShouldNotBeNull();
		fileNameCol.Width.Value.ShouldBe(400);

		var customCol = viewerState.GetOrCreateColumnState("CustomCol", 200, false);
		customCol.ShouldNotBeNull();
		customCol.Width.Value.ShouldBe(200);
		customCol.IsVisible.Value.ShouldBeFalse();
		viewerState.ListColumns.Count.ShouldBe(6);
	}

	[Fact]
	public void ViewerStateModel_CopyFrom_CopiesAllSettingsAndColumns() {
		var source = new ViewerStateModel();
		source.ItemSize.Value = 300;
		source.ActiveViewer.Value = ViewerType.List;
		source.ShowOverlay.Value = false;
		source.ShowInfo.Value = false;
		source.IsGroupJumpPaneOpen.Value = false;
		source.GroupJumpPaneWidth.Value = 260;
		var fn = source.GetOrCreateColumnState(ListViewerColumnIds.FileName);
		fn.Width.Value = 550;
		fn.IsVisible.Value = false;

		var target = new ViewerStateModel();
		target.CopyFrom(source);

		target.ItemSize.Value.ShouldBe(300);
		target.ActiveViewer.Value.ShouldBe(ViewerType.List);
		target.ShowOverlay.Value.ShouldBeFalse();
		target.ShowInfo.Value.ShouldBeFalse();
		target.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		target.GroupJumpPaneWidth.Value.ShouldBe(260);

		var targetFn = target.GetOrCreateColumnState(ListViewerColumnIds.FileName);
		targetFn.Width.Value.ShouldBe(550);
		targetFn.IsVisible.Value.ShouldBeFalse();
	}

	[Fact]
	public void SearchStateModel_CopyFrom_CopiesAllSettings() {
		var sortId = Guid.NewGuid();
		var filterId = Guid.NewGuid();

		var source = new SearchStateModel();
		source.CurrentSortCondition.Value = sortId;
		source.SortDirection.Value = ListSortDirection.Descending;
		source.GroupKey.Value = GroupKey.CreationTime;
		source.GroupDirection.Value = ListSortDirection.Ascending;
		source.CurrentFilteringConditions.Value = [filterId];

		var target = new SearchStateModel();
		target.CopyFrom(source);

		target.CurrentSortCondition.Value.ShouldBe(sortId);
		target.SortDirection.Value.ShouldBe(ListSortDirection.Descending);
		target.GroupKey.Value.ShouldBe(GroupKey.CreationTime);
		target.GroupDirection.Value.ShouldBe(ListSortDirection.Ascending);
		target.CurrentFilteringConditions.Value.ShouldBe([filterId]);
	}

	[Fact]
	public void TabStateModel_ApplyDefaultState_CopiesAllSettingsFromDefaultTab() {
		var mockSp = new Mock<IServiceProvider>();

		var defaultTab = new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel());
		defaultTab.ActiveRepository.Value = RepositoryType.Album;
		defaultTab.LeftPaneWidth.Value = 320;
		defaultTab.RightPaneWidth.Value = 380;
		defaultTab.RepositoryPaneHeight.Value = 400;
		defaultTab.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.Count;
		defaultTab.TagRepositorySortOrder.Value = TagRepositorySortOrder.Name;
		defaultTab.IsTagRepositoryGrouped.Value = false;
		defaultTab.ShowViewHistoryDuplicates.Value = true;
		defaultTab.ViewerState.ItemSize.Value = 220;
		defaultTab.ViewerState.IsGroupJumpPaneOpen.Value = false;
		defaultTab.ViewerState.GroupJumpPaneWidth.Value = 280;
		defaultTab.SearchState.SortDirection.Value = ListSortDirection.Descending;
		defaultTab.SearchState.GroupKey.Value = GroupKey.Extension;
		defaultTab.SearchState.GroupDirection.Value = ListSortDirection.Ascending;

		var newTab = new TabStateModel(mockSp.Object, new SearchStateModel(), new ViewerStateModel());
		newTab.ApplyDefaultState(defaultTab);

		newTab.ActiveRepository.Value.ShouldBe(RepositoryType.Album);
		newTab.LeftPaneWidth.Value.ShouldBe(320);
		newTab.RightPaneWidth.Value.ShouldBe(380);
		newTab.RepositoryPaneHeight.Value.ShouldBe(400);
		newTab.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.Count);
		newTab.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Name);
		newTab.IsTagRepositoryGrouped.Value.ShouldBeFalse();
		newTab.ShowViewHistoryDuplicates.Value.ShouldBeTrue();
		newTab.ViewerState.ItemSize.Value.ShouldBe(220);
		newTab.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		newTab.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(280);
		newTab.SearchState.SortDirection.Value.ShouldBe(ListSortDirection.Descending);
		newTab.SearchState.GroupKey.Value.ShouldBe(GroupKey.Extension);
		newTab.SearchState.GroupDirection.Value.ShouldBe(ListSortDirection.Ascending);
	}

	/// <summary>
	/// タブの状態（表示名を除く）と既定タブの状態が同じプロパティを持つことを検証します。
	/// TabStateModel に状態を追加したのに DefaultTabStateModel への追加を忘れると失敗します。
	/// </summary>
	[Fact]
	public void DefaultTabStateModel_HasSameReactivePropertiesAsTabStateModel() {
		var tabProperties = ReactiveStateReflection.GetReactiveProperties(typeof(TabStateModel), nameof(TabStateModel.DisplayName)).Select(p => p.Name);
		var defaultProperties = ReactiveStateReflection.GetReactiveProperties(typeof(DefaultTabStateModel)).Select(p => p.Name);

		defaultProperties.ShouldBe(tabProperties);
	}

	/// <summary>
	/// <see cref="TabStateModel.ApplyDefaultState"/> が、既定タブのすべての状態（検索・ビューアーの状態を含む）を新しいタブへコピーすることを検証します。
	/// 状態を追加したのに ApplyDefaultState / CopyFrom の更新を忘れると失敗します。
	/// </summary>
	[Fact]
	public void TabStateModel_ApplyDefaultState_CopiesEveryReactiveProperty() {
		var defaultTab = new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel());
		var targets = new List<(string Name, object Source, Func<TabStateModel, object> GetTarget, System.Reflection.PropertyInfo Property)>();
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(DefaultTabStateModel))) {
			targets.Add(($"{property.Name}", defaultTab, tab => tab, property));
		}
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(SearchStateModel))) {
			targets.Add(($"SearchState.{property.Name}", defaultTab.SearchState, tab => tab.SearchState, property));
		}
		foreach (var property in ReactiveStateReflection.GetReactiveProperties(typeof(ViewerStateModel))) {
			targets.Add(($"ViewerState.{property.Name}", defaultTab.ViewerState, tab => tab.ViewerState, property));
		}

		foreach (var (_, source, _, property) in targets) {
			ReactiveStateReflection.SetValue(source, property, ReactiveStateReflection.CreateDifferentValue(property, ReactiveStateReflection.GetValue(source, property)));
		}

		var newTab = new TabStateModel(new Mock<IServiceProvider>().Object, new SearchStateModel(), new ViewerStateModel());
		newTab.ApplyDefaultState(defaultTab);

		foreach (var (name, source, getTarget, property) in targets) {
			var targetProperty = getTarget(newTab).GetType().GetProperty(property.Name)!;
			var expected = ReactiveStateReflection.GetValue(source, property);
			var actual = ReactiveStateReflection.GetValue(getTarget(newTab), targetProperty);
			ReactiveStateReflection.ValueEquals(expected, actual).ShouldBeTrue($"{name} が ApplyDefaultState でコピーされていません");
		}
	}

	[Fact]
	public void DefaultTabStateModel_JsonRoundTrip_PreservesAllSettingsAndColumns() {
		var services = new ServiceCollection();
		services.AddTransient<DefaultTabStateModel>();
		services.AddTransient<SearchStateModel>();
		services.AddTransient<ViewerStateModel>();
		services.AddTransient<ListViewerColumnStateModel>();
		var sp = services.BuildServiceProvider();

		var original = new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel());
		original.ActiveRepository.Value = RepositoryType.Album;
		original.LeftPaneWidth.Value = 350;
		original.IsRepositoryPaneOpen.Value = false;
		original.IsFilterPaneOpen.Value = true;
		original.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.Name;
		original.TagRepositorySortOrder.Value = TagRepositorySortOrder.Name;
		original.IsTagRepositoryGrouped.Value = false;
		original.ShowViewHistoryDuplicates.Value = true;
		original.SearchState.GroupKey.Value = GroupKey.MediaType;
		original.SearchState.GroupDirection.Value = ListSortDirection.Ascending;
		original.ViewerState.ItemSize.Value = 180;
		original.ViewerState.IsGroupJumpPaneOpen.Value = false;
		original.ViewerState.GroupJumpPaneWidth.Value = 310;
		var fnCol = original.ViewerState.GetOrCreateColumnState(ListViewerColumnIds.FileName);
		fnCol.Width.Value = 480;
		fnCol.IsVisible.Value = false;

		var jsonDto = DefaultTabStateModelForJson.CreateJson(original);
		var json = JsonSerializer.Serialize(jsonDto, StateJsonSerializerContext.Default.DefaultTabStateModelForJson);

		var deserializedDto = JsonSerializer.Deserialize(json, StateJsonSerializerContext.Default.DefaultTabStateModelForJson);
		deserializedDto.ShouldNotBeNull();

		var restored = DefaultTabStateModelForJson.CreateModel(deserializedDto, sp);
		restored.ShouldNotBeNull();

		restored.ActiveRepository.Value.ShouldBe(RepositoryType.Album);
		restored.LeftPaneWidth.Value.ShouldBe(350);
		restored.IsRepositoryPaneOpen.Value.ShouldBeFalse();
		restored.IsFilterPaneOpen.Value.ShouldBeTrue();
		restored.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.Name);
		restored.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Name);
		restored.IsTagRepositoryGrouped.Value.ShouldBeFalse();
		restored.ShowViewHistoryDuplicates.Value.ShouldBeTrue();
		restored.SearchState.GroupKey.Value.ShouldBe(GroupKey.MediaType);
		restored.SearchState.GroupDirection.Value.ShouldBe(ListSortDirection.Ascending);
		restored.ViewerState.ItemSize.Value.ShouldBe(180);
		restored.ViewerState.IsGroupJumpPaneOpen.Value.ShouldBeFalse();
		restored.ViewerState.GroupJumpPaneWidth.Value.ShouldBe(310);
		var restoredFn = restored.ViewerState.ListColumns.FirstOrDefault(x => x.ColumnId == ListViewerColumnIds.FileName);
		restoredFn.ShouldNotBeNull();
		restoredFn.Width.Value.ShouldBe(480);
		restoredFn.IsVisible.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 左ペインの段ごとの開閉がタブごとに保存され、項目のない前の版のファイルでは、上の段だけを開いているものとして読むことを検証します。
	/// </summary>
	[Fact]
	public void TabStateModel_LeftPaneTiers_RestoreSavedValuesAndDefaultToRepositoryOnly() {
		var services = new ServiceCollection();
		services.AddTransient<TabStateModel>();
		services.AddTransient<SearchStateModel>();
		services.AddTransient<ViewerStateModel>();
		services.AddTransient<ListViewerColumnStateModel>();
		using var sp = services.BuildServiceProvider();
		var original = sp.GetRequiredService<TabStateModel>();
		original.LeftPaneWidth.Value = 350;
		original.IsRepositoryPaneOpen.Value = false;
		original.IsSortPaneOpen.Value = true;
		original.IsGroupPaneOpen.Value = true;
		original.IsFilterPaneOpen.Value = true;
		var json = JsonSerializer.SerializeToNode(TabStateModelForJson.CreateJson(original), StateJsonSerializerContext.Default.TabStateModelForJson).ShouldNotBeNull().AsObject();

		GetOpenPanes(Restore()).ShouldBe([false, true, true, true]);

		foreach (var name in new[] {
			nameof(TabStateModel.IsRepositoryPaneOpen),
			nameof(TabStateModel.IsSortPaneOpen),
			nameof(TabStateModel.IsGroupPaneOpen),
			nameof(TabStateModel.IsFilterPaneOpen)
		}) {
			json.Remove(json.Select(x => x.Key).Single(x => x.Equals(name, StringComparison.OrdinalIgnoreCase))).ShouldBeTrue();
		}
		var restored = Restore();
		GetOpenPanes(restored).ShouldBe([true, false, false, false]);
		restored.LeftPaneWidth.Value.ShouldBe(350);

		static bool[] GetOpenPanes(TabStateModel state) {
			return [state.IsRepositoryPaneOpen.Value, state.IsSortPaneOpen.Value, state.IsGroupPaneOpen.Value, state.IsFilterPaneOpen.Value];
		}

		TabStateModel Restore() {
			return TabStateModelForJson.CreateModel(json.Deserialize(StateJsonSerializerContext.Default.TabStateModelForJson).ShouldNotBeNull(), sp);
		}
	}

	/// <summary>
	/// <see cref="RepositoryType.Address"/>、<see cref="TabStateModel.ExpandedAddressPaths"/>、
	/// および <see cref="TabStateModel.AddressRepositorySortOrder"/> が JSON で往復できること、
	/// 項目がない古い JSON では既定値（<see cref="AddressRepositorySortOrder.NorthToSouth"/>）になることを検証します。
	/// </summary>
	[Fact]
	public void TabStateModel_AddressRepositoryAndExpandedPaths_RoundTrip() {
		var services = new ServiceCollection();
		services.AddTransient<TabStateModel>();
		services.AddTransient<SearchStateModel>();
		services.AddTransient<ViewerStateModel>();
		services.AddTransient<ListViewerColumnStateModel>();
		using var sp = services.BuildServiceProvider();

		var original = sp.GetRequiredService<TabStateModel>();
		original.ActiveRepository.Value = RepositoryType.Address;
		original.AddressRepositorySortOrder.Value = AddressRepositorySortOrder.Count;
		original.ExpandedAddressPaths.AddRange(["country:日本", "country:日本/region:東京"]);

		var json = JsonSerializer.Serialize(TabStateModelForJson.CreateJson(original), StateJsonSerializerContext.Default.TabStateModelForJson);
		var restoredDto = JsonSerializer.Deserialize(json, StateJsonSerializerContext.Default.TabStateModelForJson).ShouldNotBeNull();
		var restored = TabStateModelForJson.CreateModel(restoredDto, sp);

		restored.ActiveRepository.Value.ShouldBe(RepositoryType.Address);
		restored.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.Count);
		restored.ExpandedAddressPaths.ShouldBe(["country:日本", "country:日本/region:東京"]);

		var legacyJson = JsonSerializer.SerializeToNode(TabStateModelForJson.CreateJson(original), StateJsonSerializerContext.Default.TabStateModelForJson).ShouldNotBeNull().AsObject();
		var sortOrderKey = legacyJson.Select(x => x.Key).Single(x => x.Equals(nameof(TabStateModel.AddressRepositorySortOrder), StringComparison.OrdinalIgnoreCase));
		legacyJson.Remove(sortOrderKey).ShouldBeTrue();
		var legacyRestored = TabStateModelForJson.CreateModel(
			legacyJson.Deserialize(StateJsonSerializerContext.Default.TabStateModelForJson).ShouldNotBeNull(),
			sp);
		legacyRestored.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.NorthToSouth);
	}
}