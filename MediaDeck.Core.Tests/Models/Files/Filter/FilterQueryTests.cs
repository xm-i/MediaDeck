using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// フィルター条件を実際の SQLite に対して実行し、残るファイルを検証するテスト。
/// </summary>
public sealed class FilterQueryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 複数のフィルター項目がすべて満たされるファイルだけが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task MultipleItems_AreCombinedWithAnd() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			this.CreateTagged(1, "/m/keep.mp4", MediaType.Video, 4, "travel"),
			this.CreateTagged(2, "/m/low.mp4", MediaType.Video, 3, "travel"),
			this.CreateTagged(3, "/m/image.jpg", MediaType.Image, 4, "travel"),
			this.CreateTagged(4, "/m/draft.mp4", MediaType.Video, 4, "travel"),
			this.CreateTagged(5, "/m/other.mp4", MediaType.Video, 4, "work"));

		var ids = await this.FilterAsync(
			new MediaTypeFilterItemObject { MediaType = MediaType.Video },
			new RateFilterItemObject { Rate = 4, SearchType = SearchTypeComparison.GreaterThanOrEqual },
			new FilePathFilterItemObject { Text = "draft", SearchType = SearchTypeInclude.Exclude },
			new TagFilterItemObject { TagName = "travel", SearchType = SearchTypeInclude.Include });

		ids.ShouldBe([1]);
	}

	/// <summary>
	/// 両立しない条件を重ねたときに、例外にならず 0 件になることを検証します。
	/// </summary>
	[Fact]
	public async Task ContradictingItems_ReturnNothing() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2, configure: x => x.IsExists = false));

		var ids = await this.FilterAsync(new ExistsFilterItemObject { Exists = true }, new ExistsFilterItemObject { Exists = false });

		ids.ShouldBeEmpty();
	}

	/// <summary>
	/// 評価のフィルターで 0（未評価）と比べたとき、-1（未評価の既定値）と 0 のファイルがどちらも 0 として扱われることを検証します（#376）。
	/// </summary>
	/// <param name="searchType">比較方法</param>
	/// <param name="expectedIds">残るファイルの ID</param>
	[Theory]
	[InlineData(SearchTypeComparison.Equal, new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.LessThan, new long[] { })]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, new long[] { 1, 2, 3 })]
	[InlineData(SearchTypeComparison.GreaterThan, new long[] { 3 })]
	public async Task RateZero_TreatsStoredMinusOneAsUnrated(SearchTypeComparison searchType, long[] expectedIds) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Rate = -1),
			TestMediaItems.Create(2, configure: x => x.Rate = 0),
			TestMediaItems.Create(3, configure: x => x.Rate = 1));

		var ids = await this.FilterAsync(new RateFilterItemObject { Rate = 0, SearchType = searchType });

		ids.ShouldBe(expectedIds);
	}

	/// <summary>
	/// タグの除外フィルターで、タグが 1 つもないファイルが残り、複数のタグの 1 つでも一致すれば除かれることを検証します。
	/// </summary>
	[Fact]
	public async Task TagExclude_KeepsUntaggedItems() {
		var travel = CreateTag("travel");
		var work = CreateTag("work");
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1),
			TestMediaItems.Create(2, configure: x => x.MediaItemTags = [new MediaItemTag { Tag = work }]),
			TestMediaItems.Create(3, configure: x => x.MediaItemTags = [new MediaItemTag { Tag = work }, new MediaItemTag { Tag = travel }]));

		var ids = await this.FilterAsync(new TagFilterItemObject { TagId = travel.TagId, TagName = "travel", SearchType = SearchTypeInclude.Exclude });

		ids.ShouldBe([1, 2]);
	}

	/// <summary>
	/// 幅・高さ・面積の条件が境界の値で正しく判定され、面積が int の範囲を超えても比較できることを検証します。
	/// </summary>
	[Fact]
	public async Task Resolution_ComparesEachDimensionAndLargeArea() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => (x.Width, x.Height) = (1920, 1080)),
			TestMediaItems.Create(2, configure: x => (x.Width, x.Height) = (1080, 1920)),
			TestMediaItems.Create(3, configure: x => (x.Width, x.Height) = (1919, 1080)),
			TestMediaItems.Create(4, configure: x => (x.Width, x.Height) = (60000, 60000)));

		(await this.FilterAsync(new ResolutionFilterItemObject { Width = 1920, SearchType = SearchTypeComparison.GreaterThanOrEqual })).ShouldBe([1, 4]);
		(await this.FilterAsync(new ResolutionFilterItemObject { Height = 1080, SearchType = SearchTypeComparison.GreaterThan })).ShouldBe([2, 4]);
		(await this.FilterAsync(new ResolutionFilterItemObject { Resolution = new ComparableSize(1920, 1080), SearchType = SearchTypeComparison.Equal })).ShouldBe([1, 2]);
		(await this.FilterAsync(new ResolutionFilterItemObject { Resolution = new ComparableSize(1920, 1080), SearchType = SearchTypeComparison.GreaterThan })).ShouldBe([4]);
		(await this.FilterAsync(new ResolutionFilterItemObject { Resolution = new ComparableSize(1920, 1080), SearchType = SearchTypeComparison.LessThan })).ShouldBe([3]);
	}

	/// <summary>
	/// 幅・高さ・面積のどれも指定されていない解像度フィルターは作れないことを検証します。
	/// </summary>
	[Fact]
	public void Resolution_WithoutValue_Throws() {
		Should.Throw<InvalidOperationException>(() => FilterItemFactory.Create(new ResolutionFilterItemObject()));
	}

	/// <summary>
	/// 場所のフィルターが、座標のないファイルや場所の名前がないファイルを正しく扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task Location_HandlesMissingCoordinatesAndNames() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Position = CreatePosition(1, "Tokyo Tower")),
			TestMediaItems.Create(2, configure: x => x.Position = CreatePosition(2, null)),
			TestMediaItems.Create(3));

		(await this.FilterAsync(new LocationFilterItemObject { Contains = true })).ShouldBe([1, 2]);
		(await this.FilterAsync(new LocationFilterItemObject { Contains = false })).ShouldBe([3]);
		(await this.FilterAsync(new LocationFilterItemObject { Text = "Tokyo" })).ShouldBe([1]);
	}

	/// <summary>
	/// ファイルパスと場所のフィルターが、英字の大文字と小文字を区別しないことを検証します（#381）。
	/// </summary>
	[Fact]
	public async Task TextFilters_IgnoreCase() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, "/m/IMG_001.jpg", configure: x => x.Position = CreatePosition(1, "Tokyo Tower")),
			TestMediaItems.Create(2, "/m/scan.jpg"));

		(await this.FilterAsync(new FilePathFilterItemObject { Text = "img", SearchType = SearchTypeInclude.Include })).ShouldBe([1]);
		(await this.FilterAsync(new FilePathFilterItemObject { Text = "img", SearchType = SearchTypeInclude.Exclude })).ShouldBe([2]);
		(await this.FilterAsync(new LocationFilterItemObject { Text = "tokyo" })).ShouldBe([1]);
	}

	/// <summary>
	/// フィルターに入力した <c>%</c> と <c>_</c> が、ワイルドカードではなくそのままの文字として扱われることを検証します（#381）。
	/// </summary>
	/// <param name="text">入力した文字</param>
	/// <param name="expected">残るファイルの ID</param>
	[Theory]
	[InlineData("0%", new long[] { 1 })]
	[InlineData("a_b", new long[] { 2 })]
	[InlineData("", new long[] { 1, 2, 3 })]
	public async Task FilePath_TreatsWildcardsAsPlainText(string text, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, "/m/100%.jpg"),
			TestMediaItems.Create(2, "/m/a_b.jpg"),
			TestMediaItems.Create(3, "/m/100 axb.jpg"));

		(await this.FilterAsync(new FilePathFilterItemObject { Text = text, SearchType = SearchTypeInclude.Include })).ShouldBe(expected);
	}

	/// <summary>
	/// 範囲の一部が欠けた場所フィルターは、全件ではなく 0 件になることを検証します。
	/// </summary>
	[Fact]
	public async Task Location_IncompleteRange_ReturnsNothing() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => x.Position = CreatePosition(1, null)));

		var ids = await this.FilterAsync(new LocationFilterItemObject { South = 0, North = 10, West = 0 });

		ids.ShouldBeEmpty();
	}

	/// <summary>
	/// フォルダグループの中のファイルの表示・非表示を切り替えるフィルターを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeInclude.Include, new long[] { 2 })]
	[InlineData(SearchTypeInclude.Exclude, new long[] { 1 })]
	public async Task FolderGroup_FiltersByMembership(SearchTypeInclude searchType, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2, configure: x => x.IsUnderFolderGroup = true));

		(await this.FilterAsync(new FolderGroupFilterItemObject { SearchType = searchType })).ShouldBe(expected);
	}

	private async Task<long[]> FilterAsync(params IFilterItemObject[] items) {
		var filterObject = new FilterObject();
		foreach (var item in items) {
			filterObject.FilterItemObjects.Add(item);
		}
		using var condition = new FilteringCondition(filterObject);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await condition.SetFilterConditions(db.MediaItems).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}

	private readonly Dictionary<string, Tag> _tags = [];

	private MediaItem CreateTagged(long id, string path, MediaType mediaType, int rate, string tagName) {
		if (!this._tags.TryGetValue(tagName, out var tag)) {
			this._tags[tagName] = tag = CreateTag(tagName);
		}
		return TestMediaItems.Create(id, path, mediaType, x => {
			x.Rate = rate;
			x.MediaItemTags = [new MediaItemTag { Tag = tag }];
		});
	}

	private static Tag CreateTag(string name) {
		return new Tag { TagName = name, Detail = string.Empty };
	}

	private static Position CreatePosition(double coordinate, string? displayName) {
		return new Position { Latitude = coordinate, Longitude = coordinate, DisplayName = displayName, Addresses = [], NameDetails = [], MediaItems = [] };
	}
}