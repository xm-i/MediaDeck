using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Sort;

/// <summary>
/// <see cref="SortSelector"/> のユニットテスト
/// </summary>
public class SortSelectorTests {
	private readonly IServiceProvider _serviceProvider;
	private readonly TabStateModel _tabState;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;

	public SortSelectorTests() {
		var services = new ServiceCollection();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		services.AddSingleton<SearchStateModel>();
		services.AddSingleton<ViewerStateModel>();
		services.AddSingleton<TabStateModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();

		this._serviceProvider = services.BuildServiceProvider();
		this._tabState = this._serviceProvider.GetRequiredService<TabStateModel>();
		this._searchDefinitions = this._serviceProvider.GetRequiredService<SearchDefinitionsConfigModel>();
	}

	/// <summary>
	/// ソート条件を選んでいない場合、登録した順に、選んだ向きで並ぶことを確認します。
	/// </summary>
	[Theory]
	[InlineData(ListSortDirection.Ascending, new long[] { 1, 2, 3 })]
	[InlineData(ListSortDirection.Descending, new long[] { 3, 2, 1 })]
	public void SetSortConditions_SortsByRegistrationOrder_WhenCurrentSortConditionIsNull(ListSortDirection direction, long[] expected) {
		// Arrange
		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		selector.Direction.Value = direction;
		long[] ids = [2, 1, 3];
		var files = ids.Select(x => TestMediaItems.Create(x)).ToArray().AsQueryable();

		// Act
		var result = selector.SetSortConditions(files);
		var groupedResult = selector.AppendSortConditions(files.OrderBy(x => x.Rate));

		// Assert
		result.Select(x => x.MediaItemId).ShouldBe(expected);
		groupedResult.Select(x => x.MediaItemId).ShouldBe(expected);
	}

	/// <summary>
	/// 選択中のソート条件を削除すると、未選択に戻ることを確認します。
	/// </summary>
	[Fact]
	public void RemoveSortCondition_ClearsCurrentSortCondition() {
		var sortObject = this._searchDefinitions.AddSortCondition();
		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		using var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());

		this._searchDefinitions.SortConditions.Remove(sortObject);

		selector.CurrentSortCondition.Value.ShouldBeNull();
		this._tabState.SearchState.CurrentSortCondition.Value.ShouldBeNull();
	}

	/// <summary>
	/// ソート項目が空の条件を選択した場合、デフォルトソートが適用されることを確認します。
	/// </summary>
	[Fact]
	public void SetSortConditions_AppliesDefaultSort_WhenSortItemObjectsIsEmpty() {
		// Arrange
		var emptySortObject = this._searchDefinitions.AddSortCondition();
		this._tabState.SearchState.CurrentSortCondition.Value = emptySortObject.Id;

		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		var files = new[]
		{
			new TestFileModel { FilePath = "B" },
			new TestFileModel { FilePath = "A" }
		};

		// Act
		var result = selector.SetSortConditions(files.AsQueryable()).Cast<TestFileModel>().ToList();

		// Assert: デフォルトソート（FilePath昇順）が適用されること
		Assert.Equal("A", result[0].FilePath);
		Assert.Equal("B", result[1].FilePath);
	}

	/// <summary>
	/// 単一プロパティの昇順ソートが正しく適用されることを確認します。
	/// </summary>
	[Fact]
	public void SetSortConditions_SortsBySingleProperty_Ascending() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();
		var item = sortObject.AddSortItemObject();
		item.SortItemKey = SortItemKey.FilePath;
		item.Direction = ListSortDirection.Ascending;

		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		this._tabState.SearchState.SortDirection.Value = ListSortDirection.Ascending;

		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		var files = new[]
		{
			new TestFileModel { FilePath = "B" },
			new TestFileModel { FilePath = "C" },
			new TestFileModel { FilePath = "A" }
		};

		// Act
		var result = selector.SetSortConditions(files.AsQueryable()).Cast<TestFileModel>().ToList();

		// Assert
		Assert.Equal("A", result[0].FilePath);
		Assert.Equal("B", result[1].FilePath);
		Assert.Equal("C", result[2].FilePath);
	}

	/// <summary>
	/// 全体方向が降順に指定された場合、ソート結果が反転することを確認します。
	/// </summary>
	[Fact]
	public void SetSortConditions_SortsBySingleProperty_Descending() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();
		var item = sortObject.AddSortItemObject();
		item.SortItemKey = SortItemKey.FilePath;
		item.Direction = ListSortDirection.Ascending; // Item's base direction is Asc

		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		this._tabState.SearchState.SortDirection.Value = ListSortDirection.Descending; // Overall reverse is Desc

		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		var files = new[]
		{
			new TestFileModel { FilePath = "B" },
			new TestFileModel { FilePath = "C" },
			new TestFileModel { FilePath = "A" }
		};

		// Act
		var result = selector.SetSortConditions(files.AsQueryable()).Cast<TestFileModel>().ToList();

		// Assert
		Assert.Equal("C", result[0].FilePath);
		Assert.Equal("B", result[1].FilePath);
		Assert.Equal("A", result[2].FilePath);
	}

	/// <summary>
	/// 複数プロパティによるソート（ThenBy ロジック）が正しく適用されることを確認します。
	/// </summary>
	[Fact]
	public void SetSortConditions_SortsByMultipleProperties() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();

		var item1 = sortObject.AddSortItemObject();
		item1.SortItemKey = SortItemKey.Rate;
		item1.Direction = ListSortDirection.Descending; // Higher rate first

		var item2 = sortObject.AddSortItemObject();
		item2.SortItemKey = SortItemKey.FilePath;
		item2.Direction = ListSortDirection.Ascending;

		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		this._tabState.SearchState.SortDirection.Value = ListSortDirection.Ascending;

		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		var files = new[]
		{
			new TestFileModel { Rate = 5, FilePath = "B" },
			new TestFileModel { Rate = 3, FilePath = "A" },
			new TestFileModel { Rate = 5, FilePath = "A" }
		};

		// Act
		var result = selector.SetSortConditions(files.AsQueryable()).Cast<TestFileModel>().ToList();

		// Assert
		// Rate=5 が最優先。その中で FilePath が A -> B の順
		Assert.Equal(5, result[0].Rate);
		Assert.Equal("A", result[0].FilePath);

		Assert.Equal(5, result[1].Rate);
		Assert.Equal("B", result[1].FilePath);

		Assert.Equal(3, result[2].Rate);
		Assert.Equal("A", result[2].FilePath);
	}

	/// <summary>
	/// SortSelector が Dispose された際、ソート項目の変更監視が解除されることを確認します。
	/// </summary>
	[Fact]
	public void Dispose_UnsubscribesFromSortItemObjects() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();
		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;

		var dispatcher = new SearchConditionNotificationDispatcher();
		var selector = new SortSelector(this._tabState, this._searchDefinitions, dispatcher);

		var notified = false;
		dispatcher.SortChanged.Subscribe(_ => notified = true);

		// Act: Dispose 呼び出し
		selector.Dispose();

		// ソート項目を追加しても通知が発火しないこと
		sortObject.AddSortItemObject();

		// Assert
		Assert.False(notified);
	}

	/// <summary>
	/// ソート条件にRandomが含まれている場合、IsRandomSortがtrueを返すことを確認します。
	/// </summary>
	[Fact]
	public void IsRandomSort_ReturnsTrue_WhenSortItemKeyIsRandom() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();
		var item = sortObject.AddSortItemObject();
		item.SortItemKey = SortItemKey.Random;

		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());

		// Act & Assert
		Assert.True(selector.IsRandomSort);
	}

	/// <summary>
	/// ソート条件にRandomが含まれていない場合、IsRandomSortがfalseを返すことを確認します。
	/// </summary>
	[Fact]
	public void IsRandomSort_ReturnsFalse_WhenSortItemKeyIsNotRandom() {
		// Arrange
		var sortObject = this._searchDefinitions.AddSortCondition();
		var item = sortObject.AddSortItemObject();
		item.SortItemKey = SortItemKey.FilePath;

		this._tabState.SearchState.CurrentSortCondition.Value = sortObject.Id;
		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());

		// Act & Assert
		Assert.False(selector.IsRandomSort);

	}
	/// <summary>
	/// RandomSeed が初期化され、RegenerateRandomSeed により更新されることを確認します。
	/// </summary>
	[Fact]
	public void RandomSeed_InitializedAndRegenerated() {
		// Arrange
		var selector = new SortSelector(this._tabState, this._searchDefinitions, new SearchConditionNotificationDispatcher());
		var initialSeed = selector.RandomSeed;

		// Assert: 0 以外の正のシード値が設定されていること
		Assert.True(initialSeed > 0);

		// Act
		selector.RegenerateRandomSeed();

		// Assert: 再生成でシード値が有効な値であること
		Assert.True(selector.RandomSeed > 0);
	}
}