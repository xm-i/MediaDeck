using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.Sort;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Loaders;

/// <summary>
/// <see cref="FilesLoader"/> の単体テスト。
/// </summary>
public sealed class FilesLoaderTests : IDisposable {
	private readonly List<SqliteTestDbFactory> _dbFactories = [];

	/// <summary>
	/// テストで使用したデータベースファクトリを解放します。
	/// </summary>
	public void Dispose() {
		foreach (var factory in this._dbFactories) {
			factory.Dispose();
		}
	}

	/// <summary>
	/// テスト用の SQLite インメモリデータベースファクトリを生成します。
	/// </summary>
	/// <returns>テスト用データベースファクトリ</returns>
	private SqliteTestDbFactory CreateSqliteDbFactory() {
		var factory = new SqliteTestDbFactory();
		this._dbFactories.Add(factory);
		return factory;
	}

	/// <summary>
	/// テスト対象の <see cref="FilesLoader"/> とデータベースファクトリを生成します。
	/// </summary>
	/// <returns>テスト対象インスタンスとデータベースファクトリのタプル</returns>
	private (FilesLoader loader, SqliteTestDbFactory dbFactory) CreateSut() {
		var dbFactory = this.CreateSqliteDbFactory();

		// SortSelector
		var sortDispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		sortDispatcherMock.Setup(x => x.SortChanged).Returns(new Subject<Unit>());
		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		spMock.Setup(x => x.GetService(typeof(SortItemObject))).Returns(() => new SortItemObject());
		var searchDefs = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();
		var sortSelector = new SortSelector(tabState, searchDefs, sortDispatcherMock.Object);

		// FilterSelector
		var filterDispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		filterDispatcherMock.Setup(x => x.FilterChanged).Returns(new Subject<Unit>());
		var filterSelector = new FilterSelector(tabState, searchDefs, filterDispatcherMock.Object);

		// MediaItemTypeService
		var mediaItemTypeMock = new Mock<IMediaItemTypeService>();
		mediaItemTypeMock.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns((MediaItem item) => {
				var modelMock = new Mock<IMediaItemModel>();
				modelMock.Setup(m => m.Id).Returns(item.MediaItemId);
				return modelMock.Object;
			});
		mediaItemTypeMock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>()))
			.Returns((IQueryable<MediaItem> q) => q);

		var loader = new FilesLoader(dbFactory, sortSelector, filterSelector, mediaItemTypeMock.Object);
		return (loader, dbFactory);
	}

	private static async Task SeedItems(SqliteTestDbFactory dbFactory, int count) {
		await using var db = await dbFactory.CreateDbContextAsync();
		for (var i = 1; i <= count; i++) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = i,
				FilePath = $"/files/file{i}.jpg",
				DirectoryPath = "/files",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100 * i,
			});
		}
		await db.SaveChangesAsync();
	}

	[Fact]
	public async Task GetTotalCountAsync_EmptyDb_ReturnsZero() {
		var (loader, _) = this.CreateSut();
		var count = await loader.GetTotalCountAsync([]);
		count.ShouldBe(0);
	}

	[Fact]
	public async Task GetTotalCountAsync_WithItems_ReturnsCount() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 5);

		var count = await loader.GetTotalCountAsync([]);
		count.ShouldBe(5);
	}

	[Fact]
	public async Task GetFilesStreamAsync_ReturnsAllItems() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 3);

		var items = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([])) {
			items.Add(item);
		}
		items.Count.ShouldBe(3);
	}

	[Fact]
	public async Task GetFilesStreamAsync_WithTake_LimitsResults() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 5);

		var items = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([], take: 2)) {
			items.Add(item);
		}
		items.Count.ShouldBe(2);
	}

	[Fact]
	public async Task GetFilesStreamAsync_WithSkip_SkipsItems() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 5);

		var items = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([], skip: 3)) {
			items.Add(item);
		}
		items.Count.ShouldBe(2);
	}

	[Fact]
	public async Task GetMaxMediaItemIdAsync_EmptyDb_ReturnsNull() {
		var (loader, _) = this.CreateSut();
		(await loader.GetMaxMediaItemIdAsync()).ShouldBeNull();
	}

	[Fact]
	public async Task GetMaxMediaItemIdAsync_WithItems_ReturnsMaxId() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 4);
		(await loader.GetMaxMediaItemIdAsync()).ShouldBe(4);
	}

	/// <summary>
	/// 検索開始時点の ID 上限を指定すると、その後に登録されたファイルは件数にも結果にも含まれず、
	/// 追加読み込みの OFFSET がずれないことを検証します。
	/// </summary>
	[Fact]
	public async Task GetFilesStreamAsync_WithMaxMediaItemId_IgnoresItemsRegisteredAfterSnapshot() {
		var (loader, dbFactory) = this.CreateSut();
		await SeedItems(dbFactory, 4);
		var snapshot = await loader.GetMaxMediaItemIdAsync();
		var firstPage = await loader.GetFilesStreamAsync([], skip: 0, take: 2, maxMediaItemId: snapshot).Select(x => x.Id).ToListAsync();

		// 1 ページ目を読み込んだ後に、並び順で先頭に来るファイルが登録される
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 5,
				FilePath = "/files/a-new.jpg",
				DirectoryPath = "/files",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 1,
			});
			await db.SaveChangesAsync();
		}

		var secondPage = await loader.GetFilesStreamAsync([], skip: 2, take: 2, maxMediaItemId: snapshot).Select(x => x.Id).ToListAsync();

		firstPage.Concat(secondPage).Order().ToArray().ShouldBe(new long[] { 1, 2, 3, 4 });
		(await loader.GetTotalCountAsync([], snapshot)).ShouldBe(4);
		(await loader.GetTotalCountAsync([])).ShouldBe(5);
	}
	/// <summary>
	/// ランダムソート設定のテスト対象 <see cref="FilesLoader"/> とデータベースファクトリを生成します。
	/// </summary>
	/// <returns>テスト対象インスタンスとデータベースファクトリのタプル</returns>
	private (FilesLoader loader, SqliteTestDbFactory dbFactory) CreateRandomSut() {
		var dbFactory = this.CreateSqliteDbFactory();

		var sortDispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		sortDispatcherMock.Setup(x => x.SortChanged).Returns(new Subject<Unit>());
		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		spMock.Setup(x => x.GetService(typeof(SortItemObject))).Returns(() => new SortItemObject());
		var searchDefs = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();

		var randomSort = searchDefs.AddSortCondition();
		var sortItem = randomSort.AddSortItemObject();
		sortItem.SortItemKey = SortItemKey.Random;
		tabState.SearchState.CurrentSortCondition.Value = randomSort.Id;

		var sortSelector = new SortSelector(tabState, searchDefs, sortDispatcherMock.Object);

		var filterDispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		filterDispatcherMock.Setup(x => x.FilterChanged).Returns(new Subject<Unit>());
		var filterSelector = new FilterSelector(tabState, searchDefs, filterDispatcherMock.Object);

		var mediaItemTypeMock = new Mock<IMediaItemTypeService>();
		mediaItemTypeMock.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns((MediaItem item) => {
				var modelMock = new Mock<IMediaItemModel>();
				modelMock.Setup(m => m.Id).Returns(item.MediaItemId);
				return modelMock.Object;
			});
		mediaItemTypeMock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>()))
			.Returns((IQueryable<MediaItem> q) => q);

		var loader = new FilesLoader(dbFactory, sortSelector, filterSelector, mediaItemTypeMock.Object);
		return (loader, dbFactory);
	}

	[Fact]
	public async Task GetFilesStreamAsync_RandomSort_ReturnsAllItemsWithoutDuplication() {
		var (loader, dbFactory) = this.CreateRandomSut();
		await SeedItems(dbFactory, 10);

		var items = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([])) {
			items.Add(item);
		}
		items.Count.ShouldBe(10);
		items.Select(x => x.Id).Distinct().Count().ShouldBe(10);
	}

	[Fact]
	public async Task GetFilesStreamAsync_RandomSort_PaginationMaintainsConsistencyWithoutDuplicates() {
		var (loader, dbFactory) = this.CreateRandomSut();
		await SeedItems(dbFactory, 10);

		var page1 = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([], skip: 0, take: 5)) {
			page1.Add(item);
		}

		var page2 = new List<IMediaItemModel>();
		await foreach (var item in loader.GetFilesStreamAsync([], skip: 5, take: 5)) {
			page2.Add(item);
		}

		page1.Count.ShouldBe(5);
		page2.Count.ShouldBe(5);

		var allIds = page1.Concat(page2).Select(x => x.Id).ToList();
		allIds.Count.ShouldBe(10);
		allIds.Distinct().Count().ShouldBe(10);
	}

	[Fact]
	public async Task GetTotalCountAsync_RandomSort_ReturnsCount() {
		var (loader, dbFactory) = this.CreateRandomSut();
		await SeedItems(dbFactory, 7);

		// 一度ストリームを読んでシャッフルキャッシュを生成
		var firstItem = (await loader.GetFilesStreamAsync([], skip: 0, take: 2).ToListAsync()).Count;
		firstItem.ShouldBe(2);

		var count = await loader.GetTotalCountAsync([]);
		count.ShouldBe(7);
	}

	private (FilesLoader loader, SqliteTestDbFactory dbFactory, SortSelector sortSelector, GroupSelector groupSelector) CreateGroupingSut(
		GroupKey groupKey,
		ListSortDirection groupDirection,
		SortItemKey sortKey = SortItemKey.FilePath,
		ListSortDirection sortDirection = ListSortDirection.Ascending,
		DateTime? referenceDate = null) {
		var dbFactory = this.CreateSqliteDbFactory();

		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.SortChanged).Returns(new Subject<Unit>());
		dispatcherMock.Setup(x => x.GroupChanged).Returns(new Subject<Unit>());
		dispatcherMock.Setup(x => x.FilterChanged).Returns(new Subject<Unit>());

		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		spMock.Setup(x => x.GetService(typeof(SortItemObject))).Returns(() => new SortItemObject());
		var searchDefs = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();

		var sortObj = searchDefs.AddSortCondition();
		var sortItem = sortObj.AddSortItemObject();
		sortItem.SortItemKey = sortKey;
		sortItem.Direction = sortDirection;
		tabState.SearchState.CurrentSortCondition.Value = sortObj.Id;
		tabState.SearchState.SortDirection.Value = ListSortDirection.Ascending;

		tabState.SearchState.GroupKey.Value = groupKey;
		tabState.SearchState.GroupDirection.Value = groupDirection;

		var sortSelector = new SortSelector(tabState, searchDefs, dispatcherMock.Object);
		var filterSelector = new FilterSelector(tabState, searchDefs, dispatcherMock.Object);
		var groupSelector = new GroupSelector(tabState, searchDefs, dispatcherMock.Object);
		if (referenceDate.HasValue) {
			groupSelector.RefreshReferenceDate(referenceDate.Value);
		}

		var mediaItemTypeMock = new Mock<IMediaItemTypeService>();
		mediaItemTypeMock.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns((MediaItem item) => {
				var modelMock = new Mock<IMediaItemModel>();
				modelMock.Setup(m => m.Id).Returns(item.MediaItemId);
				modelMock.Setup(m => m.FilePath).Returns(item.FilePath);
				modelMock.Setup(m => m.DirectoryPath).Returns(item.DirectoryPath);
				modelMock.Setup(m => m.MediaType).Returns(item.MediaType);
				modelMock.Setup(m => m.Rate).Returns(item.Rate);
				modelMock.Setup(m => m.FileSize).Returns(item.FileSize);
				modelMock.Setup(m => m.Duration).Returns(item.VideoFile?.Duration);
				modelMock.Setup(m => m.CreationTime).Returns(item.CreationTime);
				return modelMock.Object;
			});
		mediaItemTypeMock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>()))
			.Returns((IQueryable<MediaItem> q) => q);

		var loader = new FilesLoader(dbFactory, sortSelector, filterSelector, mediaItemTypeMock.Object, groupSelector);
		return (loader, dbFactory, sortSelector, groupSelector);
	}

	[Fact]
	public async Task GetFilesStreamAsync_GroupedByCreationTime_OrdersBucketsAndAppliesSecondarySort() {
		var referenceDate = new DateTime(2026, 12, 16);
		var (loader, dbFactory, _, _) = this.CreateGroupingSut(
			GroupKey.CreationTime,
			ListSortDirection.Descending,
			SortItemKey.FilePath,
			ListSortDirection.Ascending,
			referenceDate);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					FilePath = "/b.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					CreationTime = new DateTime(2026, 12, 16, 10, 0, 0),
				},
				new MediaItem {
					MediaItemId = 2,
					FilePath = "/a.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					CreationTime = new DateTime(2026, 12, 16, 8, 0, 0),
				},
				new MediaItem {
					MediaItemId = 3,
					FilePath = "/yesterday.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					CreationTime = new DateTime(2026, 12, 15, 12, 0, 0),
				},
				new MediaItem {
					MediaItemId = 4,
					FilePath = "/old.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					CreationTime = new DateTime(2026, 10, 5, 12, 0, 0),
				},
				new MediaItem {
					MediaItemId = 5,
					FilePath = "/future.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					CreationTime = new DateTime(2026, 12, 20, 12, 0, 0),
				});
			await db.SaveChangesAsync();
		}

		var items = await loader.GetFilesStreamAsync([]).ToListAsync();
		// 未来 -> 今日(a.jpg, b.jpg の FilePath 昇順) -> 昨日 -> 2026/10
		items.Select(x => x.Id).ShouldBe([5L, 2L, 1L, 3L, 4L]);
	}

	[Fact]
	public async Task GetFilesStreamAsync_GroupedByExtension_UsesSqliteCustomFunctionAndSecondarySort() {
		var (loader, dbFactory, _, _) = this.CreateGroupingSut(
			GroupKey.Extension,
			ListSortDirection.Ascending,
			SortItemKey.FilePath,
			ListSortDirection.Ascending);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					FilePath = "/dir/b.png",
					DirectoryPath = "/dir",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					FilePath = "/dir/folder.name",
					DirectoryPath = "/dir",
					MediaType = MediaType.FolderGroup,
					Description = "",
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 3,
					FilePath = "/dir/a.JPG",
					DirectoryPath = "/dir",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 4,
					FilePath = "/dir/c.jpg",
					DirectoryPath = "/dir",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		var items = await loader.GetFilesStreamAsync([]).ToListAsync();
		// "" (FolderGroup) -> ".jpg" (/dir/a.JPG, /dir/c.jpg) -> ".png" (/dir/b.png)
		items.Select(x => x.Id).ShouldBe([2L, 3L, 4L, 1L]);
	}

	[Theory]
	[InlineData(GroupKey.Folder, ListSortDirection.Ascending)]
	[InlineData(GroupKey.MediaType, ListSortDirection.Ascending)]
	[InlineData(GroupKey.Rate, ListSortDirection.Descending)]
	[InlineData(GroupKey.FileSize, ListSortDirection.Ascending)]
	[InlineData(GroupKey.Resolution, ListSortDirection.Descending)]
	[InlineData(GroupKey.ModifiedTime, ListSortDirection.Descending)]
	[InlineData(GroupKey.RegisteredTime, ListSortDirection.Ascending)]
	[InlineData(GroupKey.Duration, ListSortDirection.Ascending)]
	[InlineData(GroupKey.Duration, ListSortDirection.Descending)]
	[InlineData(GroupKey.TakenTime, ListSortDirection.Ascending)]
	[InlineData(GroupKey.TakenTime, ListSortDirection.Descending)]
	public async Task GetFilesStreamAsync_AllGroupKeys_ExecuteWithoutSqlTranslationErrorAndPaginate(
		GroupKey groupKey,
		ListSortDirection direction) {
		var (loader, dbFactory, _, _) = this.CreateGroupingSut(
			groupKey,
			direction,
			SortItemKey.FilePath,
			ListSortDirection.Ascending,
			new DateTime(2026, 12, 16));

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					FilePath = "/b/photo.jpg",
					DirectoryPath = "/b",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					Rate = 5,
					FileSize = 2_000_000,
					Width = 1920,
					Height = 1080,
					CreationTime = new DateTime(2026, 12, 16),
					ModifiedTime = new DateTime(2026, 12, 16),
					RegisteredTime = new DateTime(2026, 12, 16),
				},
				new MediaItem {
					MediaItemId = 2,
					FilePath = "/a/clip.mp4",
					DirectoryPath = "/a",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					Rate = 1,
					FileSize = 500,
					Width = 3840,
					Height = 2160,
					CreationTime = new DateTime(2026, 11, 1),
					ModifiedTime = new DateTime(2026, 11, 1),
					RegisteredTime = new DateTime(2026, 11, 1),
				},
				new MediaItem {
					MediaItemId = 3,
					FilePath = "/a/small.png",
					DirectoryPath = "/a",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
					Rate = 0,
					FileSize = 0,
					Width = 0,
					Height = 0,
					CreationTime = new DateTime(2025, 1, 1),
					ModifiedTime = new DateTime(2025, 1, 1),
					RegisteredTime = new DateTime(2025, 1, 1),
				});
			await db.SaveChangesAsync();
		}

		var all = await loader.GetFilesStreamAsync([]).ToListAsync();
		var page1 = await loader.GetFilesStreamAsync([], skip: 0, take: 2).ToListAsync();
		var page2 = await loader.GetFilesStreamAsync([], skip: 2, take: 2).ToListAsync();

		all.Count.ShouldBe(3);
		page1.Concat(page2).Select(x => x.Id).ShouldBe(all.Select(x => x.Id));
	}

	/// <summary>
	/// <see cref="GroupKey.Duration"/> で非動画・各長さ帯の動画が SQLite クエリで正しくグループ順・第2ソート順に並ぶことを検証します。
	/// </summary>
	[Fact]
	public async Task GetFilesStreamAsync_GroupedByDuration_OrdersBucketsAndAppliesSecondarySort() {
		var (loader, dbFactory, _, _) = this.CreateGroupingSut(
			GroupKey.Duration,
			ListSortDirection.Ascending,
			SortItemKey.FilePath,
			ListSortDirection.Ascending);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					FilePath = "/z_image.jpg",
					DirectoryPath = "/",
					MediaType = MediaType.Image,
					Description = "",
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					FilePath = "/b_short.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 2, Duration = 30d },
				},
				new MediaItem {
					MediaItemId = 3,
					FilePath = "/a_short.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 3, Duration = 45d },
				},
				new MediaItem {
					MediaItemId = 4,
					FilePath = "/mid.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 4, Duration = 240d },
				},
				new MediaItem {
					MediaItemId = 5,
					FilePath = "/two_hours.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 5, Duration = 7200d },
				},
				new MediaItem {
					MediaItemId = 6,
					FilePath = "/ten_hours.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 6, Duration = 36000d },
				},
				new MediaItem {
					MediaItemId = 7,
					FilePath = "/over_day.mp4",
					DirectoryPath = "/",
					MediaType = MediaType.Video,
					Description = "",
					IsUnderFolderGroup = false,
					VideoFile = new VideoFile { MediaItemId = 7, Duration = 90000d },
				});
			await db.SaveChangesAsync();
		}

		var items = await loader.GetFilesStreamAsync([]).ToListAsync();
		// Rank 0 (image) -> Rank 1 (/a_short.mp4, /b_short.mp4) -> Rank 2 (/mid.mp4) -> Rank 7 (/two_hours.mp4) -> Rank 11 (/ten_hours.mp4) -> Rank 13 (/over_day.mp4)
		items.Select(x => x.Id).ShouldBe([1L, 3L, 2L, 4L, 5L, 6L, 7L]);
	}

	/// <summary>
	/// <see cref="GroupKey.TakenTime"/> で撮影日時の無いアイテムが先頭のグループに、撮影日時のあるアイテムが年月ごとに並び、
	/// グループ内は第2ソート順になることを SQLite クエリで検証します。
	/// </summary>
	[Fact]
	public async Task GetFilesStreamAsync_GroupedByTakenTime_PutsMissingFirstAndOrdersByMonth() {
		var (loader, dbFactory, _, _) = this.CreateGroupingSut(
			GroupKey.TakenTime,
			ListSortDirection.Ascending,
			SortItemKey.FilePath,
			ListSortDirection.Ascending,
			new DateTime(2026, 12, 16));

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				CreateTakenItem(1, "/b_2024_05.jpg", new DateTime(2024, 5, 20)),
				CreateTakenItem(2, "/no_exif.jpg", null),
				CreateTakenItem(3, "/a_2024_05.jpg", new DateTime(2024, 5, 1)),
				CreateTakenItem(4, "/2023_01.jpg", new DateTime(2023, 1, 1)),
				CreateTakenItem(5, "/today.jpg", new DateTime(2026, 12, 16, 9, 0, 0)));
			await db.SaveChangesAsync();
		}

		var items = await loader.GetFilesStreamAsync([]).ToListAsync();
		// Rank 0 (撮影日時なし) -> 2023/01 -> 2024/05 (/a_..., /b_...) -> 今日
		items.Select(x => x.Id).ShouldBe([2L, 4L, 3L, 1L, 5L]);
	}

	private static MediaItem CreateTakenItem(long id, string filePath, DateTime? takenTime) {
		return new MediaItem {
			MediaItemId = id,
			FilePath = filePath,
			DirectoryPath = "/",
			MediaType = MediaType.Image,
			Description = "",
			IsUnderFolderGroup = false,
			TakenTime = takenTime,
		};
	}
}