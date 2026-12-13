using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Files.Sort;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// <see cref="FolderGroupContentsSelector"/> と、それを使った <see cref="FilesLoader"/> の検索結果の単体テスト。
/// </summary>
public sealed class FolderGroupContentsSelectorTests : IDisposable {
	private static readonly string Root = Path.Combine(Path.GetTempPath(), "MediaDeckFolderGroupContents");
	private static readonly string GroupPath = Path.Combine(Root, "Series");
	private static readonly string ExtrasPath = Path.Combine(GroupPath, "Extras");

	private const long GroupId = 1;
	private const long LooseFileId = 2;
	private const long ChildFileId = 3;
	private const long GrandChildFileId = 4;

	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly TabStateModel _tabState;
	private readonly Subject<Unit> _filterChanged = new();
	private readonly FolderGroupContentsSelector _selector;
	private readonly FilesLoader _loader;

	/// <summary>
	/// フォルダグループ 1 件、その子・孫のファイル、グループ外のファイルを登録した DB と、テスト対象を準備します。
	/// </summary>
	public FolderGroupContentsSelectorTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		this._tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();

		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.FilterChanged).Returns(this._filterChanged);
		dispatcherMock.Setup(x => x.SortChanged).Returns(new Subject<Unit>());
		this._selector = new FolderGroupContentsSelector(this._tabState, dispatcherMock.Object);

		var spMock = new Mock<IServiceProvider>();
		spMock.Setup(x => x.GetService(typeof(SortObject))).Returns(() => new SortObject(spMock.Object));
		spMock.Setup(x => x.GetService(typeof(SortItemObject))).Returns(() => new SortItemObject());
		var searchDefs = new SearchDefinitionsConfigModel(spMock.Object, new StubStringProvider());
		var sortSelector = new SortSelector(this._tabState, searchDefs, dispatcherMock.Object);
		var filterSelector = new FilterSelector(this._tabState, searchDefs, dispatcherMock.Object);

		var mediaItemTypeMock = new Mock<IMediaItemTypeService>();
		mediaItemTypeMock.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns((MediaItem item) => {
				var modelMock = new Mock<IMediaItemModel>();
				modelMock.Setup(m => m.Id).Returns(item.MediaItemId);
				return modelMock.Object;
			});
		mediaItemTypeMock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>()))
			.Returns((IQueryable<MediaItem> q) => q);

		this._loader = new FilesLoader(this._dbFactory, sortSelector, filterSelector, mediaItemTypeMock.Object, null, this._selector);

		using var db = this._dbFactory.CreateDbContext();
		db.MediaItems.AddRange(
			CreateItem(GroupId, MediaType.FolderGroup, Root, GroupPath, false),
			CreateItem(LooseFileId, MediaType.Video, Root, Path.Combine(Root, "movie.avi"), false),
			CreateItem(ChildFileId, MediaType.Video, GroupPath, Path.Combine(GroupPath, "ep01.avi"), true),
			CreateItem(GrandChildFileId, MediaType.Video, ExtrasPath, Path.Combine(ExtrasPath, "extra01.avi"), true));
		var album = new Album { AlbumId = 1, Path = "Favorites" };
		db.Albums.Add(album);
		db.SaveChanges();
		db.MediaItemAlbums.Add(new MediaItemAlbum { MediaItemId = GrandChildFileId, AlbumId = album.AlbumId });
		db.SaveChanges();
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._selector.Dispose();
		this._filterChanged.Dispose();
		this._dbFactory.Dispose();
	}

	private static MediaItem CreateItem(long id, MediaType mediaType, string directoryPath, string filePath, bool isUnderFolderGroup) {
		return new MediaItem {
			MediaItemId = id,
			MediaType = mediaType,
			DirectoryPath = directoryPath,
			FilePath = filePath,
			Description = "",
			IsUnderFolderGroup = isUnderFolderGroup,
		};
	}

	private async Task<long[]> LoadIdsAsync(params ISearchCondition[] conditions) {
		var ids = new List<long>();
		await foreach (var item in this._loader.GetFilesStreamAsync(conditions)) {
			ids.Add(item.Id);
		}
		(await this._loader.GetTotalCountAsync(conditions)).ShouldBe(ids.Count);
		return [.. ids.Order()];
	}

	/// <summary>
	/// 既定では、条件なしでも親フォルダ（サブフォルダ込み）の検索でも、フォルダグループ配下のファイルは子も孫も出ないことを検証します。
	/// </summary>
	[Fact]
	public async Task Default_HidesChildAndGrandChildOfFolderGroup() {
		(await this.LoadIdsAsync()).ShouldBe([GroupId, LooseFileId]);
		(await this.LoadIdsAsync(new FolderSearchCondition { FolderPath = Root, IncludeSubDirectories = true })).ShouldBe([GroupId, LooseFileId]);
	}

	/// <summary>
	/// フォルダグループ自体、またはその中のフォルダで検索した場合（グループを開いた場合）は中身が出ることを検証します。
	/// </summary>
	[Fact]
	public async Task FolderConditionInsideGroup_ShowsContents() {
		(await this.LoadIdsAsync(new FolderSearchCondition { FolderPath = GroupPath, IncludeSubDirectories = true })).ShouldBe([ChildFileId, GrandChildFileId]);
		(await this.LoadIdsAsync(new FolderSearchCondition { FolderPath = ExtrasPath, IncludeSubDirectories = false })).ShouldBe([GrandChildFileId]);
	}

	/// <summary>
	/// アルバムで検索した場合は、フォルダグループ配下のファイルも出ることを検証します。
	/// </summary>
	[Fact]
	public async Task AlbumCondition_ShowsContents() {
		(await this.LoadIdsAsync(new AlbumSearchCondition { AlbumPath = "Favorites" })).ShouldBe([GrandChildFileId]);
	}

	/// <summary>
	/// 表示を切り替えると中身も出るようになり、再検索の通知が出ることを検証します。
	/// </summary>
	[Fact]
	public async Task ShowFolderGroupContents_ShowsContentsAndRequestsSearch() {
		var notified = 0;
		using var subscription = this._filterChanged.Subscribe(_ => notified++);

		this._selector.ShowFolderGroupContents.Value = true;

		notified.ShouldBe(1);
		this._tabState.SearchState.ShowFolderGroupContents.Value.ShouldBeTrue();
		(await this.LoadIdsAsync()).ShouldBe([GroupId, LooseFileId, ChildFileId, GrandChildFileId]);
	}

	/// <summary>
	/// 表示切り替えを持たない <see cref="FilesLoader"/> では、これまでどおり配下のファイルも出ることを検証します。
	/// </summary>
	[Fact]
	public async Task LoaderWithoutSelector_DoesNotHideContents() {
		var loader = new FilesLoader(this._dbFactory, null, null, CreatePassThroughTypeService());
		var count = await loader.GetTotalCountAsync([]);
		count.ShouldBe(4);
	}

	private static IMediaItemTypeService CreatePassThroughTypeService() {
		var mock = new Mock<IMediaItemTypeService>();
		mock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>())).Returns((IQueryable<MediaItem> q) => q);
		return mock.Object;
	}
}