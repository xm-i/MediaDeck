using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

public class MediaItemPropertyCatalogTests {
	/// <summary>
	/// 大文字小文字を無視してプロパティ記述子を取得できること
	/// </summary>
	[Theory]
	[InlineData("rate")]
	[InlineData("RATE")]
	[InlineData("Rate")]
	public void Find_ReturnsDescriptorIgnoringCase(string propertyName) {
		var descriptor = MediaItemPropertyCatalog.Find(propertyName);

		descriptor.ShouldNotBeNull();
		descriptor.Name.ShouldBe("Rate");
	}

	/// <summary>
	/// 存在しないプロパティ名を指定した場合は null を返すこと
	/// </summary>
	[Fact]
	public void Find_UnknownProperty_ReturnsNull() {
		var descriptor = MediaItemPropertyCatalog.Find("UnknownProperty");

		descriptor.ShouldBeNull();
	}

	/// <summary>
	/// 数値型プロパティに対して正しい比較式が生成されること
	/// </summary>
	[Fact]
	public void Build_ComparableProperty_ValidValue_ReturnsPredicate() {
		var descriptor = MediaItemPropertyCatalog.Find("Rate");
		descriptor.ShouldNotBeNull();

		// Rate >= 3
		var expression = descriptor.Build(SearchTypeComparison.GreaterThanOrEqual, "3");
		expression.ShouldNotBeNull();

		var predicate = expression.Compile();

		var itemMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Image, IsUnderFolderGroup = false, Rate = 4 };
		var itemNotMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Image, IsUnderFolderGroup = false, Rate = 2 };

		predicate(itemMatch).ShouldBeTrue();
		predicate(itemNotMatch).ShouldBeFalse();
	}

	/// <summary>
	/// 数値として不正な文字列の場合は null を返すこと
	/// </summary>
	[Fact]
	public void Build_ComparableProperty_InvalidValue_ReturnsNull() {
		var descriptor = MediaItemPropertyCatalog.Find("Rate");
		descriptor.ShouldNotBeNull();

		var expression = descriptor.Build(SearchTypeComparison.Equal, "InvalidNumber");

		expression.ShouldBeNull();
	}

	/// <summary>
	/// 列挙型プロパティに対して正しい比較式が生成されること
	/// </summary>
	[Fact]
	public void Build_EnumProperty_ValidValue_ReturnsPredicate() {
		var descriptor = MediaItemPropertyCatalog.Find("MediaType");
		descriptor.ShouldNotBeNull();

		// MediaType = Image
		var expression = descriptor.Build(SearchTypeComparison.Equal, "Image");
		expression.ShouldNotBeNull();

		var predicate = expression.Compile();

		var itemMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Image, IsUnderFolderGroup = false };
		var itemNotMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Video, IsUnderFolderGroup = false };

		predicate(itemMatch).ShouldBeTrue();
		predicate(itemNotMatch).ShouldBeFalse();
	}

	/// <summary>
	/// 真偽値プロパティに対して正しい比較式が生成されること
	/// </summary>
	[Fact]
	public void Build_BoolProperty_ValidValue_ReturnsPredicate() {
		var descriptor = MediaItemPropertyCatalog.Find("IsExists");
		descriptor.ShouldNotBeNull();

		// IsExists = true
		var expression = descriptor.Build(SearchTypeComparison.Equal, "true");
		expression.ShouldNotBeNull();

		var predicate = expression.Compile();

		var itemMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Image, IsUnderFolderGroup = false, IsExists = true };
		var itemNotMatch = new MediaItem { DirectoryPath = "", FilePath = "", Description = "", MediaType = MediaType.Image, IsUnderFolderGroup = false, IsExists = false };

		predicate(itemMatch).ShouldBeTrue();
		predicate(itemNotMatch).ShouldBeFalse();
	}

	/// <summary>
	/// 文字列型プロパティに対してContainsの比較式が生成されること
	/// </summary>
	[Fact]
	public async Task Build_StringProperty_Contains_ReturnsPredicate() {
		var descriptor = MediaItemPropertyCatalog.Find("Description");
		descriptor.ShouldNotBeNull();

		// Description contains "keyword"
		var expression = descriptor.Build(SearchTypeComparison.Contains, "keyword");
		expression.ShouldNotBeNull();

		// SQL の LIKE に変換される式のため、実際の SQLite で確かめる
		using var dbFactory = new SqliteTestDbFactory();
		await TestMediaItems.SeedAsync(dbFactory,
			TestMediaItems.Create(1, configure: x => x.Description = "This is a keyword test."),
			TestMediaItems.Create(2, configure: x => x.Description = "This is another test."));
		await using var db = await dbFactory.CreateDbContextAsync();

		(await db.MediaItems.Where(expression).Select(x => x.MediaItemId).ToArrayAsync()).ShouldBe([1L]);
	}

	/// <summary>
	/// Duration プロパティに対して各種表記・比較演算子の比較式が生成され、非動画や長さ未取得が除外されること
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.GreaterThan, "600", 601d, true)]
	[InlineData(SearchTypeComparison.GreaterThan, "600", 600d, false)]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, "10m", 600d, true)]
	[InlineData(SearchTypeComparison.Equal, "1:30", 90d, true)]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "10:00", 600d, true)]
	[InlineData(SearchTypeComparison.LessThan, "600", 599d, true)]
	public void Build_DurationProperty_ValidValue_EvaluatesCorrectly(SearchTypeComparison op, string rawValue, double duration, bool expected) {
		var descriptor = MediaItemPropertyCatalog.Find("Duration");
		descriptor.ShouldNotBeNull();
		descriptor.InputKind.ShouldBe(MediaItemPropertyInputKind.Duration);

		var expression = descriptor.Build(op, rawValue);
		expression.ShouldNotBeNull();
		var predicate = expression.Compile();

		var videoItem = new MediaItem {
			DirectoryPath = "",
			FilePath = "",
			Description = "",
			MediaType = MediaType.Video,
			IsUnderFolderGroup = false,
			VideoFile = new VideoFile { Duration = duration }
		};
		var nonVideoItem = new MediaItem {
			DirectoryPath = "",
			FilePath = "",
			Description = "",
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			VideoFile = null
		};
		var nullDurationVideo = new MediaItem {
			DirectoryPath = "",
			FilePath = "",
			Description = "",
			MediaType = MediaType.Video,
			IsUnderFolderGroup = false,
			VideoFile = new VideoFile { Duration = null }
		};

		predicate(videoItem).ShouldBe(expected);
		predicate(nonVideoItem).ShouldBeFalse();
		predicate(nullDurationVideo).ShouldBeFalse();
	}

	/// <summary>
	/// Duration プロパティに対して不正な文字列を指定した場合は null を返すこと
	/// </summary>
	[Fact]
	public void Build_DurationProperty_InvalidValue_ReturnsNull() {
		var descriptor = MediaItemPropertyCatalog.Find("Duration");
		descriptor.ShouldNotBeNull();

		descriptor.Build(SearchTypeComparison.GreaterThan, "invalid").ShouldBeNull();
		descriptor.Build(SearchTypeComparison.GreaterThan, "-10").ShouldBeNull();
	}

	/// <summary>
	/// Duration プロパティの式ツリーが EF Core SQLite クエリとして正しく翻訳・実行されること
	/// </summary>
	[Fact]
	public async Task Build_DurationProperty_ExecutesAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					DirectoryPath = "/v",
					FilePath = "/v/short.mp4",
					Description = "",
					MediaType = MediaType.Video,
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 1, Duration = 120d }
				},
				new MediaItem {
					MediaItemId = 2,
					DirectoryPath = "/v",
					FilePath = "/v/long.mp4",
					Description = "",
					MediaType = MediaType.Video,
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 2, Duration = 900d }
				},
				new MediaItem {
					MediaItemId = 3,
					DirectoryPath = "/v",
					FilePath = "/v/unknown.mp4",
					Description = "",
					MediaType = MediaType.Video,
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 3, Duration = null }
				},
				new MediaItem {
					MediaItemId = 4,
					DirectoryPath = "/v",
					FilePath = "/v/image.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false
				});
			await db.SaveChangesAsync();
		}

		var descriptor = MediaItemPropertyCatalog.Find("Duration")!;
		var gtPredicate = descriptor.Build(SearchTypeComparison.GreaterThan, "10:00")!;
		var ltPredicate = descriptor.Build(SearchTypeComparison.LessThan, "600")!;

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var gtIds = db.MediaItems.Where(gtPredicate).Select(x => x.MediaItemId).ToList();
			var ltIds = db.MediaItems.Where(ltPredicate).Select(x => x.MediaItemId).ToList();

			gtIds.ShouldBe([2L]);
			ltIds.ShouldBe([1L]);
		}
	}

	/// <summary>
	/// TakenTime（撮影日時）とカメラ機種の式ツリーが SQLite で実行でき、撮影日時の無いアイテムはどの比較にも一致しないこと
	/// </summary>
	[Fact]
	public async Task Build_TakenTimeAndCameraModel_ExecuteAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					DirectoryPath = "/p",
					FilePath = "/p/old.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false,
					TakenTime = new DateTime(2020, 1, 1),
					CameraModel = "X100V"
				},
				new MediaItem {
					MediaItemId = 2,
					DirectoryPath = "/p",
					FilePath = "/p/new.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false,
					TakenTime = new DateTime(2025, 6, 1),
					CameraModel = "Canon EOS R5"
				},
				new MediaItem {
					MediaItemId = 3,
					DirectoryPath = "/p",
					FilePath = "/p/none.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false
				});
			await db.SaveChangesAsync();
		}

		var takenTime = MediaItemPropertyCatalog.Find("TakenTime")!;
		takenTime.InputKind.ShouldBe(MediaItemPropertyInputKind.DateTime);
		var afterPredicate = takenTime.Build(SearchTypeComparison.GreaterThanOrEqual, "2024-01-01")!;
		var beforePredicate = takenTime.Build(SearchTypeComparison.LessThan, "2024-01-01")!;
		var modelPredicate = MediaItemPropertyCatalog.Find("CameraModel")!.Build(SearchTypeComparison.Contains, "EOS")!;

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Where(afterPredicate).Select(x => x.MediaItemId).ToList().ShouldBe([2L]);
			db.MediaItems.Where(beforePredicate).Select(x => x.MediaItemId).ToList().ShouldBe([1L]);
			db.MediaItems.Where(modelPredicate).Select(x => x.MediaItemId).ToList().ShouldBe([2L]);
		}
	}

	/// <summary>
	/// HealthStatus プロパティで正常・読み込みエラー状態のアイテムを SQLite 上で絞り込めることを検証します。
	/// </summary>
	[Fact]
	public async Task Build_HealthStatusProperty_ExecutesAgainstSqlite() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					DirectoryPath = "/p",
					FilePath = "/p/ok.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.Normal
				},
				new MediaItem {
					MediaItemId = 2,
					DirectoryPath = "/p",
					FilePath = "/p/broken.jpg",
					Description = "",
					MediaType = MediaType.Image,
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.ReadError,
					ErrorMessage = "corrupted"
				});
			await db.SaveChangesAsync();
		}

		var descriptor = MediaItemPropertyCatalog.Find("HealthStatus");
		descriptor.ShouldNotBeNull();
		descriptor.InputKind.ShouldBe(MediaItemPropertyInputKind.Enum);

		var errPredicate = descriptor.Build(SearchTypeComparison.Equal, nameof(FileHealthStatus.ReadError))!;
		var normPredicate = descriptor.Build(SearchTypeComparison.Equal, nameof(FileHealthStatus.Normal))!;

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Where(errPredicate).Select(x => x.MediaItemId).ToList().ShouldBe([2L]);
			db.MediaItems.Where(normPredicate).Select(x => x.MediaItemId).ToList().ShouldBe([1L]);
		}
	}
}