using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Group;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Group;

/// <summary>
/// <see cref="GroupSelector"/> の単体テスト。
/// </summary>
public sealed class GroupSelectorTests {
	[Fact]
	public void Constructor_InitializesFromTabState() {
		var tabState = CreateTabState();
		tabState.SearchState.GroupKey.Value = GroupKey.Folder;
		tabState.SearchState.GroupDirection.Value = ListSortDirection.Ascending;

		var searchDefinitions = CreateSearchDefinitions();
		var dispatcher = CreateDispatcherMock(out _);
		using var selector = new GroupSelector(tabState, searchDefinitions, dispatcher.Object);

		selector.CurrentGroupKey.Value.ShouldBe(GroupKey.Folder);
		selector.Direction.Value.ShouldBe(ListSortDirection.Ascending);
		selector.IsGroupingEnabled.ShouldBeTrue();
		selector.GroupKeyOrder.ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);
	}

	[Fact]
	public void CurrentGroupKey_WhenChanged_NotifiesDispatcherAndUpdatesTabState() {
		var tabState = CreateTabState();
		var searchDefinitions = CreateSearchDefinitions();
		var dispatcher = CreateDispatcherMock(out var groupChanged);
		using var selector = new GroupSelector(tabState, searchDefinitions, dispatcher.Object);

		var groupChangedCount = 0;
		var selectorChangedCount = 0;
		using var sub1 = groupChanged.Subscribe(_ => groupChangedCount++);
		using var sub2 = selector.OnGroupConditionChanged.Subscribe(_ => selectorChangedCount++);

		selector.CurrentGroupKey.Value = GroupKey.CreationTime;

		tabState.SearchState.GroupKey.Value.ShouldBe(GroupKey.CreationTime);
		selector.IsGroupingEnabled.ShouldBeTrue();
		groupChangedCount.ShouldBe(1);
		selectorChangedCount.ShouldBe(1);
	}

	[Fact]
	public void Direction_WhenGroupingDisabled_DoesNotNotifyDispatcher() {
		var tabState = CreateTabState();
		tabState.SearchState.GroupKey.Value = GroupKey.None;
		var searchDefinitions = CreateSearchDefinitions();
		var dispatcher = CreateDispatcherMock(out var groupChanged);
		using var selector = new GroupSelector(tabState, searchDefinitions, dispatcher.Object);

		var groupChangedCount = 0;
		using var sub = groupChanged.Subscribe(_ => groupChangedCount++);

		selector.Direction.Value = ListSortDirection.Ascending;

		tabState.SearchState.GroupDirection.Value.ShouldBe(ListSortDirection.Ascending);
		groupChangedCount.ShouldBe(0);
	}

	[Fact]
	public void Direction_WhenGroupingEnabled_NotifiesDispatcher() {
		var tabState = CreateTabState();
		tabState.SearchState.GroupKey.Value = GroupKey.Rate;
		var searchDefinitions = CreateSearchDefinitions();
		var dispatcher = CreateDispatcherMock(out var groupChanged);
		using var selector = new GroupSelector(tabState, searchDefinitions, dispatcher.Object);

		var groupChangedCount = 0;
		using var sub = groupChanged.Subscribe(_ => groupChangedCount++);

		selector.Direction.Value = ListSortDirection.Ascending;

		groupChangedCount.ShouldBe(1);
	}

	private static TabStateModel CreateTabState() {
		var spMock = new Mock<IServiceProvider>();
		return new TabStateModel(spMock.Object, new SearchStateModel(), new ViewerStateModel());
	}

	private static SearchDefinitionsConfigModel CreateSearchDefinitions() {
		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		return new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
	}

	private static Mock<ISearchConditionNotificationDispatcher> CreateDispatcherMock(out Subject<Unit> groupChanged) {
		groupChanged = new Subject<Unit>();
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcher.Setup(x => x.GroupChanged).Returns(groupChanged);
		return dispatcher;
	}
}