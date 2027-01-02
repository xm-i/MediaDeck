using System.Globalization;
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

	/// <summary>
	/// お気に入りのフィルターで、お気に入りとそれ以外を分けられることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, new long[] { 1 })]
	[InlineData(false, new long[] { 2 })]
	public async Task Favorite_FiltersByState(bool isFavorite, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => x.IsFavorite = true), TestMediaItems.Create(2));

		(await this.FilterAsync(new FavoriteFilterItemObject { IsFavorite = isFavorite })).ShouldBe(expected);
	}

	/// <summary>
	/// 期間を指定した日時のフィルターが、開始日と終了日を含み、日時が記録されていないファイルを除くことを検証します。
	/// </summary>
	[Theory]
	[InlineData("2026-03-01", "2026-03-31", new long[] { 2, 3 })]
	[InlineData("2026-03-01", null, new long[] { 2, 3, 4 })]
	[InlineData(null, "2026-03-01", new long[] { 1, 2 })]
	[InlineData(null, null, new long[] { })]
	public async Task DateTime_Range_IncludesBothEnds(string? from, string? to, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.TakenTime = new DateTime(2026, 2, 28, 23, 59, 59)),
			TestMediaItems.Create(2, configure: x => x.TakenTime = new DateTime(2026, 3, 1)),
			TestMediaItems.Create(3, configure: x => x.TakenTime = new DateTime(2026, 3, 31, 23, 59, 59, 999)),
			TestMediaItems.Create(4, configure: x => x.TakenTime = new DateTime(2026, 4, 1)),
			TestMediaItems.Create(5));

		var ids = await this.FilterAsync(new DateTimeFilterItemObject { From = ParseDate(from), To = ParseDate(to) });

		ids.ShouldBe(expected);
	}

	/// <summary>
	/// 今日からさかのぼる日時のフィルターが、境目の日を「以内」だけに含めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(DateTimeFilterMode.Within, new long[] { 2, 3 })]
	[InlineData(DateTimeFilterMode.Before, new long[] { 1 })]
	public async Task DateTime_Relative_SplitsAtBoundaryDay(DateTimeFilterMode mode, long[] expected) {
		// 日付が変わる瞬間に実行しても結果が変わらないよう、境目の日は余裕を持たせて比べる
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.ModifiedTime = DateTime.Today.AddDays(-12)),
			TestMediaItems.Create(2, configure: x => x.ModifiedTime = DateTime.Today.AddDays(-5)),
			TestMediaItems.Create(3, configure: x => x.ModifiedTime = DateTime.Today));

		var ids = await this.FilterAsync(new DateTimeFilterItemObject { Target = DateTimeFilterTarget.ModifiedTime, Mode = mode, Amount = 10 });

		ids.ShouldBe(expected);
	}

	/// <summary>
	/// 日時が記録されているかどうかで絞り込めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(DateTimeFilterMode.HasValue, new long[] { 1 })]
	[InlineData(DateTimeFilterMode.HasNoValue, new long[] { 2 })]
	public async Task DateTime_Presence_FiltersByRecord(DateTimeFilterMode mode, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.LastViewedTime = new DateTime(2026, 1, 1)),
			TestMediaItems.Create(2));

		(await this.FilterAsync(new DateTimeFilterItemObject { Target = DateTimeFilterTarget.LastViewedTime, Mode = mode })).ShouldBe(expected);
	}

	/// <summary>
	/// ファイルサイズのフィルターが下限と上限を含み、どちらもないときは 0 件になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(100L, 200L, new long[] { 1, 2 })]
	[InlineData(200L, null, new long[] { 2, 3 })]
	[InlineData(null, 100L, new long[] { 1 })]
	[InlineData(null, null, new long[] { })]
	public async Task FileSize_IncludesBothEnds(long? min, long? max, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.FileSize = 100),
			TestMediaItems.Create(2, configure: x => x.FileSize = 200),
			TestMediaItems.Create(3, configure: x => x.FileSize = 201));

		(await this.FilterAsync(new FileSizeFilterItemObject { MinBytes = min, MaxBytes = max })).ShouldBe(expected);
	}

	/// <summary>
	/// 一度も開いていないファイルを、使用回数のフィルターで探せることを検証します。
	/// </summary>
	[Fact]
	public async Task UsageCount_Zero_FindsNeverOpenedFiles() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2, configure: x => x.UsageCount = 1));

		(await this.FilterAsync(new UsageCountFilterItemObject { Max = 0 })).ShouldBe([1]);
	}

	/// <summary>
	/// 拡張子のフィルターが、大文字と小文字を区別せず、拡張子の途中や、ファイル名の中の文字には一致しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeInclude.Include, new long[] { 1, 2 })]
	[InlineData(SearchTypeInclude.Exclude, new long[] { 3, 4, 5 })]
	public async Task Extension_MatchesWholeExtension(SearchTypeInclude searchType, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, "/m/a.JPG"),
			TestMediaItems.Create(2, "/m/b.png"),
			TestMediaItems.Create(3, "/m/c.apng"),
			TestMediaItems.Create(4, "/m/jpg.mp4"),
			TestMediaItems.Create(5, "/m/png"));

		(await this.FilterAsync(new ExtensionFilterItemObject { Extensions = { "jpg", "png" }, SearchType = searchType })).ShouldBe(expected);
	}

	/// <summary>
	/// カメラのフィルターが、メーカーと機種をまたぐ文字列でも一致し、除外では機材が記録されていないファイルを残すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(CameraFilterTarget.Camera, "sony ilce", SearchTypeInclude.Include, new long[] { 1 })]
	[InlineData(CameraFilterTarget.Camera, "sony", SearchTypeInclude.Exclude, new long[] { 2, 3 })]
	[InlineData(CameraFilterTarget.Lens, "35mm", SearchTypeInclude.Include, new long[] { 2 })]
	[InlineData(CameraFilterTarget.Lens, "35mm", SearchTypeInclude.Exclude, new long[] { 1, 3 })]
	public async Task Camera_MatchesMakeModelAndLens(CameraFilterTarget target, string text, SearchTypeInclude searchType, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => (x.CameraMake, x.CameraModel) = ("SONY", "ILCE-7M4")),
			TestMediaItems.Create(2, configure: x => (x.CameraModel, x.LensModel) = ("X100V", "Fujinon 35mm F2")),
			TestMediaItems.Create(3));

		(await this.FilterAsync(new CameraFilterItemObject { Target = target, Text = text, SearchType = searchType })).ShouldBe(expected);
	}

	/// <summary>
	/// 説明のフィルターが、含まれる文字列と、説明の有無のどちらでも絞り込めることを検証します。
	/// </summary>
	[Theory]
	[InlineData("100%", SearchTypeInclude.Include, new long[] { 1 })]
	[InlineData("100%", SearchTypeInclude.Exclude, new long[] { 2, 3 })]
	[InlineData(null, SearchTypeInclude.Include, new long[] { 1, 2 })]
	[InlineData(null, SearchTypeInclude.Exclude, new long[] { 3 })]
	public async Task Description_FiltersByTextAndPresence(string? text, SearchTypeInclude searchType, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Description = "満足度 100% の海"),
			TestMediaItems.Create(2, configure: x => x.Description = "1000 枚目"),
			TestMediaItems.Create(3));

		(await this.FilterAsync(new DescriptionFilterItemObject { Text = text, SearchType = searchType })).ShouldBe(expected);
	}

	/// <summary>
	/// タグが 1 つでも付いているかどうかで絞り込めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, new long[] { 1 })]
	[InlineData(false, new long[] { 2 })]
	public async Task TagPresence_FiltersByAnyTag(bool hasTags, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory, this.CreateTagged(1, "/m/a.jpg", MediaType.Image, 0, "travel"), TestMediaItems.Create(2));

		(await this.FilterAsync(new TagPresenceFilterItemObject { HasTags = hasTags })).ShouldBe(expected);
	}

	/// <summary>
	/// 向きのフィルターで、幅と高さが分からないファイルがどの向きにも一致しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaOrientation.Landscape, new long[] { 1 })]
	[InlineData(MediaOrientation.Portrait, new long[] { 2 })]
	[InlineData(MediaOrientation.Square, new long[] { 3 })]
	public async Task Orientation_IgnoresUnknownSize(MediaOrientation orientation, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => (x.Width, x.Height) = (1920, 1080)),
			TestMediaItems.Create(2, configure: x => (x.Width, x.Height) = (1080, 1920)),
			TestMediaItems.Create(3, configure: x => (x.Width, x.Height) = (500, 500)),
			TestMediaItems.Create(4, configure: x => (x.Width, x.Height) = (0, 0)),
			TestMediaItems.Create(5, configure: x => (x.Width, x.Height) = (100, 0)),
			TestMediaItems.Create(6, configure: x => (x.Width, x.Height) = (0, 100)));

		(await this.FilterAsync(new OrientationFilterItemObject { Orientation = orientation })).ShouldBe(expected);
	}

	/// <summary>
	/// 読み込み状態で絞り込めることを検証します。
	/// </summary>
	[Fact]
	public async Task HealthStatus_FindsReadErrors() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2, configure: x => x.HealthStatus = FileHealthStatus.ReadError));

		(await this.FilterAsync(new HealthStatusFilterItemObject { Status = FileHealthStatus.ReadError })).ShouldBe([2]);
	}

	/// <summary>
	/// クラウドのみのファイルと PC にあるファイルを分けられ、見つからないファイルはどちらにも含めないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(true, new long[] { 1 })]
	[InlineData(false, new long[] { 2 })]
	public async Task CloudOnly_FiltersExistingFilesByState(bool isCloudOnly, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.IsCloudOnly = true),
			TestMediaItems.Create(2),
			TestMediaItems.Create(3, configure: x => (x.IsExists, x.IsCloudOnly) = (false, true)),
			TestMediaItems.Create(4, configure: x => x.IsExists = false));

		(await this.FilterAsync(new CloudOnlyFilterItemObject { IsCloudOnly = isCloudOnly })).ShouldBe(expected);
	}

	/// <summary>
	/// カスタムプロパティの値で絞り込め、プロパティを削除したあとは何も一致しなくなることを検証します。
	/// </summary>
	[Fact]
	public async Task CustomProperty_FiltersByValue_AndMatchesNothingAfterDeletion() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		var manager = TestCustomProperties.CreateManager(this._dbFactory);
		var price = await TestCustomProperties.AddPropertyAsync(manager, "価格", CustomPropertyValueType.Number);
		var editor = TestCustomProperties.CreateEditor(this._dbFactory);
		await editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(9));
		await editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(10));
		var filterObject = new FilterObject();
		filterObject.FilterItemObjects.Add(new CustomPropertyFilterItemObject { CustomPropertyId = price.Id, Operator = CustomPropertySearchOperator.GreaterThanOrEqual, Value = "10" });
		using var condition = new FilteringCondition(filterObject, null, manager);

		(await this.ExecuteAsync(condition)).ShouldBe([2]);

		await manager.DeleteAsync(price.Id);

		(await this.ExecuteAsync(condition)).ShouldBeEmpty();
	}

	private static DateOnly? ParseDate(string? text) {
		return text is null ? null : DateOnly.Parse(text, CultureInfo.InvariantCulture);
	}

	private async Task<long[]> ExecuteAsync(FilteringCondition condition) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await condition.SetFilterConditions(db.MediaItems).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}

	private async Task<long[]> FilterAsync(params IFilterItemObject[] items) {
		var filterObject = new FilterObject();
		foreach (var item in items) {
			filterObject.FilterItemObjects.Add(item);
		}
		using var condition = new FilteringCondition(filterObject);
		return await this.ExecuteAsync(condition);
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
		return new Position { Latitude = coordinate, Longitude = coordinate, DisplayName = displayName, Addresses = [], MediaItems = [] };
	}
}