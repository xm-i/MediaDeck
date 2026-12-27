using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Microsoft.EntityFrameworkCore;
using Moq;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// <see cref="FilterItemFactory"/>のユニットテスト。
/// フィルタオブジェクトを<see cref="FilterItem"/>に変換し、
/// 生成されたExpressionが期待通りに機能することを検証する。
/// </summary>
public class FilterItemFactoryTests {
	private static MediaItem CreateDummyMediaItem() {
		// 必須プロパティを最低限設定したダミーMediaItem
		return new MediaItem {
			MediaType = MediaType.Image, // 適切なMediaTypeを設定
			DirectoryPath = @"C:\\dummy\\path",
			FilePath = @"C:\\dummy\\path\\file.jpg",
			Description = "ダミー",
			IsUnderFolderGroup = false,
			Width = 0,
			Height = 0,
			Rate = 0,
			UsageCount = 0,
			FileSize = 0,
		};
	}

	[Fact]
	public void Create_WithExistsFilterItemObject_ReturnsCorrectExpression() {
		// Arrange
		var existsObject = new ExistsFilterItemObject { Exists = true };

		// Act
		var filterItem = FilterItemFactory.Create(existsObject);

		// Assert
		filterItem.ShouldNotBeNull();
		var func = filterItem.Condition.Compile();
		var mediaItem = CreateDummyMediaItem();
		mediaItem.IsExists = true;
		func(mediaItem).ShouldBeTrue();

		mediaItem.IsExists = false;
		func(mediaItem).ShouldBeFalse();
	}

	[Fact]
	public async Task Create_WithFilePathFilterItemObject_IncludesText_ReturnsContainsExpression() {
		// Arrange
		var filePathObject = new FilePathFilterItemObject {
			Text = "sample",
			SearchType = SearchTypeInclude.Include
		};

		// Act
		var filterItem = FilterItemFactory.Create(filePathObject);

		// Assert
		// SQL の LIKE に変換される式のため、実際の SQLite で確かめる
		filterItem.ShouldNotBeNull();
		using var dbFactory = new SqliteTestDbFactory();
		await TestMediaItems.SeedAsync(dbFactory,
			TestMediaItems.Create(1, "/path/to/sample/file.txt"),
			TestMediaItems.Create(2, "/other/file.txt"));
		await using var db = await dbFactory.CreateDbContextAsync();

		(await db.MediaItems.Where(filterItem.Condition).Select(x => x.MediaItemId).ToArrayAsync()).ShouldBe([1L]);
	}

	[Fact]
	public void Create_WithTagFilterItemObjectAndTagsManager_IncludesDescendantTags() {
		var tags = new ObservableList<ITagModel>([CreateTagModel(1, "Animal"), CreateTagModel(2, "Cat"), CreateTagModel(3, "Car")]);
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(tags);
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(1)).Returns([1, 2]);
		var include = FilterItemFactory.Create(new TagFilterItemObject { TagName = "Animal", SearchType = SearchTypeInclude.Include }, tagsManager.Object).Condition.Compile();
		var exclude = FilterItemFactory.Create(new TagFilterItemObject { TagName = "Animal", SearchType = SearchTypeInclude.Exclude }, tagsManager.Object).Condition.Compile();

		var cat = CreateDummyMediaItem();
		cat.MediaItemTags = [new MediaItemTag { Tag = new Tag { TagName = "Cat", Detail = string.Empty } }];
		var car = CreateDummyMediaItem();
		car.MediaItemTags = [new MediaItemTag { Tag = new Tag { TagName = "Car", Detail = string.Empty } }];

		include(cat).ShouldBeTrue();
		include(car).ShouldBeFalse();
		exclude(cat).ShouldBeFalse();
		exclude(car).ShouldBeTrue();
	}

	/// <summary>
	/// ID を持つタグフィルターは、名前が今のタグと違っていても、ID の一致するタグと子孫のタグで絞り込むことを検証します。
	/// </summary>
	/// <param name="searchType">含めるか除くか</param>
	/// <param name="expectedIds">残るファイルの ID</param>
	[Theory]
	[InlineData(SearchTypeInclude.Include, new long[] { 1, 2 })]
	[InlineData(SearchTypeInclude.Exclude, new long[] { 3, 4 })]
	public async Task Create_WithTagId_FiltersByIdIncludingDescendants(SearchTypeInclude searchType, long[] expectedIds) {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedTaggedItemsAsync(dbFactory);
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(1)).Returns([1, 2]);

		var filterItem = FilterItemFactory.Create(new TagFilterItemObject { TagId = 1, TagName = "Car", SearchType = searchType }, tagsManager.Object);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItems.Where(filterItem.Condition).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe(expectedIds);
	}

	/// <summary>
	/// タグマネージャーが無い場合、ID を持つタグフィルターは、ID の一致するタグだけで絞り込むことを検証します。
	/// </summary>
	/// <param name="searchType">含めるか除くか</param>
	/// <param name="expectedIds">残るファイルの ID</param>
	[Theory]
	[InlineData(SearchTypeInclude.Include, new long[] { 1 })]
	[InlineData(SearchTypeInclude.Exclude, new long[] { 2, 3, 4 })]
	public async Task Create_WithTagIdWithoutTagsManager_FiltersById(SearchTypeInclude searchType, long[] expectedIds) {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedTaggedItemsAsync(dbFactory);

		var filterItem = FilterItemFactory.Create(new TagFilterItemObject { TagId = 1, TagName = "Car", SearchType = searchType });

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItems.Where(filterItem.Condition).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe(expectedIds);
	}

	/// <summary>
	/// Animal（1）・Cat（2）・Car（3）のタグが 1 つずつ付いたファイルと、タグの無いファイル（4）を登録します。
	/// </summary>
	private static async Task SeedTaggedItemsAsync(SqliteTestDbFactory dbFactory) {
		Tag[] tags = [
			new() { TagId = 1, TagName = "Animal", Detail = string.Empty },
			new() { TagId = 2, TagName = "Cat", Detail = string.Empty },
			new() { TagId = 3, TagName = "Car", Detail = string.Empty },
		];
		await TestMediaItems.SeedAsync(dbFactory, [
			.. tags.Select(tag => TestMediaItems.Create(tag.TagId, configure: x => x.MediaItemTags = [new MediaItemTag { Tag = tag }])),
			TestMediaItems.Create(4),
		]);
	}

	/// <summary>
	/// フィルターとタグの名前で大文字と小文字だけが違っても、子孫のタグが付いたファイルを含めることを検証します。
	/// </summary>
	[Fact]
	public void Create_WithTagFilterItemObjectInDifferentCase_IncludesDescendantTags() {
		var tags = new ObservableList<ITagModel>([CreateTagModel(1, "Animal"), CreateTagModel(2, "Cat")]);
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(tags);
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(1)).Returns([1, 2]);
		var cat = CreateDummyMediaItem();
		cat.MediaItemTags = [new MediaItemTag { Tag = new Tag { TagName = "Cat", Detail = string.Empty } }];

		var filterItem = FilterItemFactory.Create(new TagFilterItemObject { TagName = "animal", SearchType = SearchTypeInclude.Include }, tagsManager.Object);

		filterItem.Condition.Compile()(cat).ShouldBeTrue();
	}

	[Fact]
	public void Create_WithTagFilterItemObjectAndTagsManager_RecomputesDescendantsOnEachUse() {
		var tags = new ObservableList<ITagModel>([CreateTagModel(1, "Animal"), CreateTagModel(2, "Cat")]);
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(tags);
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(1)).Returns([1]);
		var filterItem = FilterItemFactory.Create(new TagFilterItemObject { TagName = "Animal", SearchType = SearchTypeInclude.Include }, tagsManager.Object);
		var cat = CreateDummyMediaItem();
		cat.MediaItemTags = [new MediaItemTag { Tag = new Tag { TagName = "Cat", Detail = string.Empty } }];
		filterItem.Condition.Compile()(cat).ShouldBeFalse();

		// 後から親子関係が変わっても、次のクエリから反映される
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(1)).Returns([1, 2]);

		filterItem.Condition.Compile()(cat).ShouldBeTrue();
	}

	private static ITagModel CreateTagModel(int tagId, string tagName) {
		var mock = new Mock<ITagModel>();
		mock.Setup(x => x.TagId).Returns(tagId);
		mock.Setup(x => x.TagName).Returns(tagName);
		return mock.Object;
	}

	[Fact]
	public void Create_WithTagFilterItemObject_ReturnsTagContainsExpression() {
		// Arrange
		var tagObject = new TagFilterItemObject {
			TagName = "Nature",
			SearchType = SearchTypeInclude.Include
		};

		// Act
		var filterItem = FilterItemFactory.Create(tagObject);

		// Assert
		filterItem.ShouldNotBeNull();
		var func = filterItem.Condition.Compile();

		var tag = new Tag { TagName = "Nature", Detail = "テスト" };
		var mediaItem = CreateDummyMediaItem();
		mediaItem.MediaItemTags = new[]
		{
			new MediaItemTag { Tag = tag }
		};
		func(mediaItem).ShouldBeTrue();

		var otherTag = new Tag { TagName = "Urban", Detail = "テスト" };
		var otherItem = CreateDummyMediaItem();
		otherItem.MediaItemTags = new[]
		{
			new MediaItemTag { Tag = otherTag }
		};
		func(otherItem).ShouldBeFalse();
	}

	/// <summary>
	/// DurationFilterItemObject の範囲・下限のみ・上限のみの各条件が境界値と非動画除外を含めて正しく評価されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(60d, 600d, 59.9d, false)]
	[InlineData(60d, 600d, 60d, true)]
	[InlineData(60d, 600d, 600d, true)]
	// 画面では 1 秒未満を切り捨てて 10:00 と表示されるため、10:00 以下に含める
	[InlineData(60d, 600d, 600.9d, true)]
	[InlineData(60d, 600d, 601d, false)]
	[InlineData(60d, null, 59.9d, false)]
	[InlineData(60d, null, 60d, true)]
	[InlineData(null, 600d, 600d, true)]
	[InlineData(null, 600d, 600.9d, true)]
	[InlineData(null, 600d, 601d, false)]
	[InlineData(null, 600.5d, 600.6d, false)]
	public void Create_WithDurationFilterItemObject_EvaluatesBoundsAndExcludesNonVideos(double? min, double? max, double duration, bool expected) {
		var filterObject = new DurationFilterItemObject {
			MinSeconds = min,
			MaxSeconds = max
		};

		var filterItem = FilterItemFactory.Create(filterObject);
		var func = filterItem.Condition.Compile();

		var video = CreateDummyMediaItem();
		video.MediaType = MediaType.Video;
		video.VideoFile = new VideoFile { Duration = duration };
		func(video).ShouldBe(expected);

		var nonVideo = CreateDummyMediaItem();
		nonVideo.VideoFile = null;
		func(nonVideo).ShouldBeFalse();

		var nullDurationVideo = CreateDummyMediaItem();
		nullDurationVideo.MediaType = MediaType.Video;
		nullDurationVideo.VideoFile = new VideoFile { Duration = null };
		func(nullDurationVideo).ShouldBeFalse();
	}

	/// <summary>
	/// DurationFilterItemObject で生成された式ツリーが EF Core SQLite クエリで正しく翻訳・実行されることを検証します。
	/// </summary>
	[Fact]
	public async Task Create_WithDurationFilterItemObject_ExecutesAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Video,
					DirectoryPath = "/v",
					FilePath = "/v/1.mp4",
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 1, Duration = 30d }
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Video,
					DirectoryPath = "/v",
					FilePath = "/v/2.mp4",
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 2, Duration = 300d }
				},
				new MediaItem {
					MediaItemId = 3,
					MediaType = MediaType.Video,
					DirectoryPath = "/v",
					FilePath = "/v/3.mp4",
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 3, Duration = 900d }
				},
				new MediaItem {
					MediaItemId = 4,
					MediaType = MediaType.Image,
					DirectoryPath = "/v",
					FilePath = "/v/4.jpg",
					Description = "",
					IsUnderFolderGroup = false
				});
			await db.SaveChangesAsync();
		}

		var rangeFilter = FilterItemFactory.Create(new DurationFilterItemObject { MinSeconds = 60d, MaxSeconds = 600d });

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var ids = db.MediaItems.Where(rangeFilter.Condition).Select(x => x.MediaItemId).ToList();
			ids.ShouldBe([2L]);
		}
	}

	/// <summary>
	/// MediaTypeFilterItemObject で指定したメディアタイプのファイルだけに一致することを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	[InlineData(MediaType.FolderGroup)]
	public void Create_WithMediaTypeFilterItemObject_MatchesOnlySpecifiedMediaType(MediaType mediaType) {
		var filterItem = FilterItemFactory.Create(new MediaTypeFilterItemObject { MediaType = mediaType });
		var func = filterItem.Condition.Compile();

		foreach (var candidate in new[] { MediaType.Image, MediaType.Video, MediaType.Pdf, MediaType.Archive, MediaType.FolderGroup }) {
			var mediaItem = CreateDummyMediaItem();
			mediaItem.MediaType = candidate;
			func(mediaItem).ShouldBe(candidate == mediaType);
		}
	}

	/// <summary>
	/// 古い設定の「画像」（IsVideo = false）は画像だけに一致し、PDF などには一致しないことを検証します。
	/// </summary>
	[Fact]
	public void Create_WithLegacyImageMediaTypeFilter_MatchesOnlyImages() {
		var filterItem = FilterItemFactory.Create(new MediaTypeFilterItemObject { IsVideo = false });
		var func = filterItem.Condition.Compile();

		var image = CreateDummyMediaItem();
		image.MediaType = MediaType.Image;
		func(image).ShouldBeTrue();

		var pdf = CreateDummyMediaItem();
		pdf.MediaType = MediaType.Pdf;
		func(pdf).ShouldBeFalse();
	}

	/// <summary>
	/// MediaTypeFilterItemObject で生成された式ツリーが EF Core SQLite クエリで正しく翻訳・実行されることを検証します。
	/// </summary>
	[Fact]
	public async Task Create_WithMediaTypeFilterItemObject_ExecutesAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				CreateSqliteMediaItem(1, MediaType.Image, "/m/1.jpg"),
				CreateSqliteMediaItem(2, MediaType.Video, "/m/2.mp4"),
				CreateSqliteMediaItem(3, MediaType.Pdf, "/m/3.pdf"),
				CreateSqliteMediaItem(4, MediaType.Archive, "/m/4.zip"),
				CreateSqliteMediaItem(5, MediaType.FolderGroup, "/m/5"),
				CreateSqliteMediaItem(6, MediaType.Pdf, "/m/6.pdf"));
			await db.SaveChangesAsync();
		}

		var pdfFilter = FilterItemFactory.Create(new MediaTypeFilterItemObject { MediaType = MediaType.Pdf });
		var legacyVideoFilter = FilterItemFactory.Create(new MediaTypeFilterItemObject { IsVideo = true });

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Where(pdfFilter.Condition).Select(x => x.MediaItemId).OrderBy(x => x).ToList().ShouldBe([3L, 6L]);
			db.MediaItems.Where(legacyVideoFilter.Condition).Select(x => x.MediaItemId).ToList().ShouldBe([2L]);
		}
	}

	/// <summary>
	/// 座標範囲フィルターが範囲内（境界を含む）の座標だけに一致し、位置情報のないファイルには一致しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(35.7, 139.7, true)]
	[InlineData(35.5, 139.5, true)]
	[InlineData(35.9, 139.9, true)]
	[InlineData(35.4, 139.7, false)]
	[InlineData(36.0, 139.7, false)]
	[InlineData(35.7, 139.4, false)]
	[InlineData(35.7, 140.0, false)]
	public void Create_WithLocationRangeFilter_MatchesCoordinatesInRange(double latitude, double longitude, bool expected) {
		var filterItem = FilterItemFactory.Create(new LocationFilterItemObject { South = 35.5, North = 35.9, West = 139.5, East = 139.9 });
		var func = filterItem.Condition.Compile();

		var mediaItem = CreateDummyMediaItem();
		mediaItem.Latitude = latitude;
		mediaItem.Longitude = longitude;
		func(mediaItem).ShouldBe(expected);

		func(CreateDummyMediaItem()).ShouldBeFalse();
	}

	/// <summary>
	/// 西端が東端より大きい座標範囲は、経度 180 度の線をまたぐ範囲として扱われることを検証します。
	/// </summary>
	[Theory]
	[InlineData(175.0, true)]
	[InlineData(180.0, true)]
	[InlineData(-180.0, true)]
	[InlineData(-175.0, true)]
	[InlineData(0.0, false)]
	[InlineData(160.0, false)]
	[InlineData(-160.0, false)]
	public void Create_WithLocationRangeFilterCrossingAntimeridian_MatchesBothSides(double longitude, bool expected) {
		var filterItem = FilterItemFactory.Create(new LocationFilterItemObject { South = -20, North = -10, West = 170, East = -170 });
		var func = filterItem.Condition.Compile();

		var mediaItem = CreateDummyMediaItem();
		mediaItem.Latitude = -15;
		mediaItem.Longitude = longitude;
		func(mediaItem).ShouldBe(expected);
	}

	/// <summary>
	/// 座標範囲フィルターの式ツリーが EF Core SQLite クエリで正しく翻訳・実行されることを検証します。
	/// </summary>
	[Fact]
	public async Task Create_WithLocationRangeFilter_ExecutesAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var points = new (long Id, double? Latitude, double? Longitude)[] {
				(1, 35.68, 139.76),
				(2, 34.69, 135.50),
				(3, -17.7, 178.0),
				(4, -17.7, -179.0),
				(5, null, null)
			};
			foreach (var (id, latitude, longitude) in points) {
				var item = CreateSqliteMediaItem(id, MediaType.Image, $"/m/{id}.jpg");
				if (latitude is { } lat && longitude is { } lon) {
					// MediaItem の緯度・経度は Position への外部キーのため、先に Position を用意する
					db.Positions.Add(new Position { Latitude = lat, Longitude = lon });
					item.Latitude = lat;
					item.Longitude = lon;
				}
				db.MediaItems.Add(item);
			}
			await db.SaveChangesAsync();
		}

		var tokyoArea = FilterItemFactory.Create(new LocationFilterItemObject { South = 35, North = 36, West = 139, East = 140 });
		var acrossAntimeridian = FilterItemFactory.Create(new LocationFilterItemObject { South = -20, North = -15, West = 170, East = -170 });

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Where(tokyoArea.Condition).Select(x => x.MediaItemId).ToList().ShouldBe([1L]);
			db.MediaItems.Where(acrossAntimeridian.Condition).Select(x => x.MediaItemId).OrderBy(x => x).ToList().ShouldBe([3L, 4L]);
		}
	}
	/// <summary>
	/// SQLite に登録するための最低限の項目を持つ <see cref="MediaItem"/> を作成します。
	/// </summary>
	/// <param name="id">メディアアイテム ID。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <param name="filePath">ファイルパス。</param>
	/// <returns>作成した <see cref="MediaItem"/>。</returns>
	private static MediaItem CreateSqliteMediaItem(long id, MediaType mediaType, string filePath) {
		return new MediaItem {
			MediaItemId = id,
			MediaType = mediaType,
			DirectoryPath = "/m",
			FilePath = filePath,
			Description = "",
			IsUnderFolderGroup = false
		};
	}
}