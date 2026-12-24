using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Statistics;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Statistics;

/// <summary>
/// <see cref="LibraryStatisticsService"/> の単体テスト。
/// </summary>
public sealed class LibraryStatisticsServiceTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テスト用の DB を破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 種類別・撮影年別・タグ・整理状況の件数を集計できることを検証します。
	/// 評価が -1（未評価の既定値）と 0 のアイテムは、どちらも未評価として数えます。
	/// </summary>
	[Fact]
	public async Task GetAsync_CountsEachCategory() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Tags.AddRange(
				new Tag { TagId = 1, TagName = "cat", Detail = "" },
				new Tag { TagId = 2, TagName = "dog", Detail = "" },
				new Tag { TagId = 3, TagName = "unused", Detail = "" });
			var a = CreateItem(1, MediaType.Image, 100, rate: 3, takenTime: new DateTime(2024, 5, 1));
			var b = CreateItem(2, MediaType.Image, 200, rate: 0, takenTime: new DateTime(2024, 12, 31));
			var c = CreateItem(3, MediaType.Video, 1000, rate: -1, takenTime: new DateTime(2023, 1, 1), isExists: false);
			var d = CreateItem(4, MediaType.Image, 50, rate: 5, takenTime: null);
			db.MediaItems.AddRange(a, b, c, d);
			await db.SaveChangesAsync();
			await db.Database.ExecuteSqlRawAsync("""INSERT INTO "MediaItemTags" ("MediaItemId", "TagId") VALUES (1, 1), (2, 1), (2, 2);""");
		}

		var statistics = await new LibraryStatisticsService(this._dbFactory).GetAsync();

		statistics.TotalCount.ShouldBe(4);
		statistics.TotalFileSize.ShouldBe(1350);
		statistics.MediaTypes.ShouldBe([
			new MediaTypeStatistics(MediaType.Image, 3, 350),
			new MediaTypeStatistics(MediaType.Video, 1, 1000),
		]);
		statistics.TakenYears.ShouldBe([new YearStatistics(2024, 2), new YearStatistics(2023, 1)]);
		statistics.NoTakenTimeCount.ShouldBe(1);
		statistics.TopTags.Select(x => (x.TagName, x.Count)).ShouldBe([("cat", 2L), ("dog", 1L)]);
		statistics.UntaggedCount.ShouldBe(2);
		statistics.UnratedCount.ShouldBe(2);
		statistics.MissingCount.ShouldBe(1);
	}

	/// <summary>
	/// タグ数のプロパティ検索で、タグの付いていないアイテムを探せることを検証します。
	/// </summary>
	[Fact]
	public async Task TagCountProperty_FindsUntaggedItems() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Tags.Add(new Tag { TagId = 1, TagName = "cat", Detail = "" });
			db.MediaItems.AddRange(
				CreateItem(1, MediaType.Image, 1, rate: 0, takenTime: null),
				CreateItem(2, MediaType.Image, 1, rate: 0, takenTime: null));
			await db.SaveChangesAsync();
			await db.Database.ExecuteSqlRawAsync("""INSERT INTO "MediaItemTags" ("MediaItemId", "TagId") VALUES (1, 1);""");
		}
		var predicate = MediaItemPropertyCatalog.Find("TagCount")!.Build(SearchTypeComparison.Equal, "0");
		predicate.ShouldNotBeNull();

		await using var query = await this._dbFactory.CreateDbContextAsync();
		var ids = await query.MediaItems.Where(predicate).Select(x => x.MediaItemId).ToListAsync();

		ids.ShouldBe([2L]);
	}

	/// <summary>
	/// 概要統計が種類別・欠損数・タグ数・タグカテゴリ数・通常およびスマートアルバム数を集計できることを検証します。
	/// </summary>
	[Fact]
	public async Task GetOverviewAsync_CountsItemsTypesTagsCategoriesAndAlbums() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.TagCategories.AddRange(
				new TagCategory { TagCategoryId = 1, TagCategoryName = "SecretCategory", Detail = "", Tags = [] },
				new TagCategory { TagCategoryId = 2, TagCategoryName = "OtherCategory", Detail = "", Tags = [] });
			db.Tags.AddRange(
				new Tag { TagId = 1, TagName = "SecretTag", Detail = "", TagCategoryId = 1 },
				new Tag { TagId = 2, TagName = "SecondTag", Detail = "", TagCategoryId = 2 },
				new Tag { TagId = 3, TagName = "UnusedTag", Detail = "" });
			db.Albums.AddRange(
				new Album { AlbumId = 1, Path = "Normal/Album1", SmartSearchConditionJson = null },
				new Album { AlbumId = 2, Path = "Normal/Album2", SmartSearchConditionJson = null },
				new Album { AlbumId = 3, Path = "Smart/Album1", SmartSearchConditionJson = "{}" });
			db.MediaItems.AddRange(
				CreateItem(1, MediaType.Image, 100, rate: 3, takenTime: new DateTime(2024, 5, 1)),
				CreateItem(2, MediaType.Image, 200, rate: 0, takenTime: null, isExists: false),
				CreateItem(3, MediaType.Video, 1000, rate: 4, takenTime: new DateTime(2023, 1, 1)),
				CreateItem(4, MediaType.Pdf, 300, rate: 0, takenTime: null),
				CreateItem(5, MediaType.Archive, 500, rate: 5, takenTime: null, isExists: false));
			await db.SaveChangesAsync();
		}

		var overview = await new LibraryStatisticsService(this._dbFactory).GetOverviewAsync();

		overview.TotalCount.ShouldBe(5);
		overview.TotalFileSize.ShouldBe(2100);
		overview.MediaTypes.ShouldBe([
			new MediaTypeStatistics(MediaType.Image, 2, 300),
			new MediaTypeStatistics(MediaType.Video, 1, 1000),
			new MediaTypeStatistics(MediaType.Pdf, 1, 300),
			new MediaTypeStatistics(MediaType.Archive, 1, 500),
		]);
		overview.MissingCount.ShouldBe(2);
		overview.TagCount.ShouldBe(3);
		overview.TagCategoryCount.ShouldBe(2);
		overview.AlbumCount.ShouldBe(3);
		overview.SmartAlbumCount.ShouldBe(1);
	}

	/// <summary>
	/// 空のデータベースで概要統計がすべて 0 件および空の種別一覧になることを検証します。
	/// </summary>
	[Fact]
	public async Task GetOverviewAsync_WhenEmpty_ReturnsZeros() {
		var overview = await new LibraryStatisticsService(this._dbFactory).GetOverviewAsync();

		overview.TotalCount.ShouldBe(0);
		overview.TotalFileSize.ShouldBe(0);
		overview.MediaTypes.ShouldBeEmpty();
		overview.MissingCount.ShouldBe(0);
		overview.TagCount.ShouldBe(0);
		overview.TagCategoryCount.ShouldBe(0);
		overview.AlbumCount.ShouldBe(0);
		overview.SmartAlbumCount.ShouldBe(0);
	}

	private static MediaItem CreateItem(long id, MediaType type, long size, int rate, DateTime? takenTime, bool isExists = true) {
		return new MediaItem {
			MediaItemId = id,
			MediaType = type,
			FilePath = $"/library/{id}",
			DirectoryPath = "/library",
			Description = "",
			IsUnderFolderGroup = false,
			FileSize = size,
			Rate = rate,
			TakenTime = takenTime,
			IsExists = isExists,
		};
	}
}