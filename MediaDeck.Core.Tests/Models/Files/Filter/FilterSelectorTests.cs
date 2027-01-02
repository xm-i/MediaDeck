using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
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

	/// <summary>
	/// 同じフィルター定義を共有する、別のタブの <see cref="FilterSelector"/> を作成します。
	/// </summary>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>作成した <see cref="FilterSelector"/>。</returns>
	private FilterSelector CreateSelectorForAnotherTab(CustomPropertiesManager? customProperties = null) {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();
		return new FilterSelector(tabState, this._searchDefinitions, this._dispatcherMock.Object, customProperties: customProperties);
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

	/// <summary>
	/// タブを閉じて <see cref="FilterSelector"/> を破棄しても、全タブで共有するフィルター名は破棄されず、
	/// 開いているタブとあとから開くタブの両方で名前を購読・変更できること（#370）
	/// </summary>
	[Fact]
	public void Dispose_KeepsSharedDisplayNameUsableFromOtherTabs() {
		var filter = this._searchDefinitions.AddFilteringCondition();
		filter.DisplayName.Value = "変更前";

		this.CreateSelectorForAnotherTab().Dispose();

		using var openedAfterClose = this.CreateSelectorForAnotherTab();
		var namesInOpenTab = new List<string>();
		var namesInNewTab = new List<string>();
		using var openTabSubscription = this._sut.FilteringConditions[0].DisplayName.Subscribe(namesInOpenTab.Add);
		using var newTabSubscription = openedAfterClose.FilteringConditions[0].DisplayName.Subscribe(namesInNewTab.Add);
		filter.DisplayName.Value = "変更後";

		namesInOpenTab.ShouldBe(["変更前", "変更後"]);
		namesInNewTab.ShouldBe(["変更前", "変更後"]);
	}

	/// <summary>
	/// 最初からあるフィルターと後から追加したフィルターのどちらでも、カスタムプロパティの条件が使えることを検証します。
	/// </summary>
	/// <returns>完了を表すタスク。</returns>
	[Fact]
	public async Task SetFilterConditions_AppliesCustomPropertyFilters() {
		using var dbFactory = new SqliteTestDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var manager = TestCustomProperties.CreateManager(dbFactory);
		var author = await TestCustomProperties.AddPropertyAsync(manager, "作者", CustomPropertyValueType.Text);
		await TestCustomProperties.CreateEditor(dbFactory).SetAsync([2], author.Id, CustomPropertyValue.FromText("mika"));
		AddFilter();
		using var selector = this.CreateSelectorForAnotherTab(manager);
		AddFilter();
		await using var db = await dbFactory.CreateDbContextAsync();

		foreach (var condition in selector.FilteringConditions) {
			selector.CurrentFilteringConditions.Value = [condition];

			selector.SetFilterConditions(db.MediaItems).Select(x => x.MediaItemId).ToArray().ShouldBe([2]);
		}
		selector.FilteringConditions.Count.ShouldBe(2);

		void AddFilter() {
			this._searchDefinitions.AddFilteringCondition().FilterItemObjects
				.Add(new CustomPropertyFilterItemObject { CustomPropertyId = author.Id, Operator = CustomPropertySearchOperator.Contains, Value = "MIK" });
		}
	}
}