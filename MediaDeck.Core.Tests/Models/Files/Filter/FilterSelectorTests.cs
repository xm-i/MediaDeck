using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

public sealed class FilterSelectorTests : IDisposable {
	private readonly Mock<ISearchConditionNotificationDispatcher> _dispatcherMock;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;
	private readonly FilterSelector _sut;

	public FilterSelectorTests() {
		this._dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		this._dispatcherMock.Setup(x => x.FilterChanged).Returns(new Subject<Unit>());
		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		spMock.Setup(x => x.GetService(typeof(FilterObject))).Returns(() => new FilterObject());
		this._searchDefinitions = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();

		this._sut = new FilterSelector(tabState, this._searchDefinitions, this._dispatcherMock.Object);
	}

	public void Dispose() {
		this._sut.Dispose();
	}

	[Fact]
	public void CurrentFilteringConditions_DefaultIsEmpty() {
		this._sut.CurrentFilteringConditions.Value.ShouldBeEmpty();
	}

	[Fact]
	public void FilteringConditions_DefaultIsEmpty() {
		this._sut.FilteringConditions.Count.ShouldBe(0);
	}

	[Fact]
	public void MoveFilteringCondition_ReordersWithoutRecreatingOrFiringFilterChanged() {
		var f1 = this._searchDefinitions.AddFilteringCondition();
		var f2 = this._searchDefinitions.AddFilteringCondition();
		var f3 = this._searchDefinitions.AddFilteringCondition();

		var c1 = this._sut.FilteringConditions[0];
		var c2 = this._sut.FilteringConditions[1];
		var c3 = this._sut.FilteringConditions[2];
		this._sut.CurrentFilteringConditions.Value = [c2];

		var filterChangedCount = 0;
		using var sub = this._dispatcherMock.Object.FilterChanged.Subscribe(_ => filterChangedCount++);

		// 並び替えを実行しても FilterChanged は不要発火せず、インスタンスと選択が維持されること
		this._searchDefinitions.MoveFilteringCondition(2, 0);

		this._sut.FilteringConditions.Select(x => x.FilterObject).ShouldBe([f3, f1, f2]);
		this._sut.FilteringConditions[0].ShouldBeSameAs(c3);
		this._sut.FilteringConditions[1].ShouldBeSameAs(c1);
		this._sut.FilteringConditions[2].ShouldBeSameAs(c2);
		this._sut.CurrentFilteringConditions.Value.ShouldBe([c2]);
		filterChangedCount.ShouldBe(0);
	}

	[Fact]
	public void AddAndRemoveFilteringConditions_UpdatesSelectionAndDisposesRemoved() {
		var f1 = this._searchDefinitions.AddFilteringCondition();
		var f2 = this._searchDefinitions.AddFilteringCondition();
		f2.FilterItemObjects.Add(new RateFilterItemObject { Rate = 4, SearchType = SearchTypeComparison.GreaterThanOrEqual });

		var c1 = this._sut.FilteringConditions[0];
		var c2 = this._sut.FilteringConditions[1];
		this._sut.CurrentFilteringConditions.Value = [c1];

		var filterChangedCount = 0;
		using var sub = this._dispatcherMock.Object.FilterChanged.Subscribe(_ => filterChangedCount++);

		// 非選択の条件を削除しても選択集合と FilterChanged は影響を受けず、削除要素は Dispose されること
		this._searchDefinitions.RemoveFilteringCondition(f2);
		this._sut.FilteringConditions.ShouldBe([c1]);
		this._sut.CurrentFilteringConditions.Value.ShouldBe([c1]);
		c2.DisposeState.ShouldBe(DisposeState.Disposed);
		filterChangedCount.ShouldBe(0);

		// 選択中の条件を削除すると選択から除外され FilterChanged が発火し、削除要素は Dispose されること
		this._searchDefinitions.RemoveFilteringCondition(f1);
		this._sut.FilteringConditions.ShouldBeEmpty();
		this._sut.CurrentFilteringConditions.Value.ShouldBeEmpty();
		c1.DisposeState.ShouldBe(DisposeState.Disposed);
		filterChangedCount.ShouldBe(1);
	}
}