using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Stores.State;
using MediaDeck.Store.State;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// <see cref="AlbumRepositoryViewModel"/> の単体テスト。
/// </summary>
public sealed class AlbumRepositoryViewModelTests : IDisposable {
	private readonly SynchronizationContext? _originalSyncContext;
	private readonly InlineSynchronizationContext _syncContext;
	private readonly List<IDisposable> _disposables = [];

	/// <summary>
	/// テスト用の同期コンテキストを初期化します。
	/// </summary>
	public AlbumRepositoryViewModelTests() {
		this._originalSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テストで使用したリソースと同期コンテキストを解放・復元します。
	/// </summary>
	public void Dispose() {
		foreach (var disposable in this._disposables) {
			disposable.Dispose();
		}
		SynchronizationContext.SetSynchronizationContext(this._originalSyncContext);
	}

	/// <summary>
	/// <see cref="AlbumRepositoryViewModel.CanDropMediaItems"/> が通常アルバムで <c>true</c>、スマートアルバムおよび <c>null</c> で <c>false</c> を返すことを確認します。
	/// </summary>
	[Fact]
	public void CanDropMediaItems_ReturnsExpectedValue() {
		var normalAlbum = new AlbumObject(null, "Photos", [new ValueCountPair<string>("Photos", 0)]);
		var smartAlbum = new AlbumObject(null, "Smart", [new ValueCountPair<string>("Smart", 0)]) {
			IsSmart = true
		};

		AlbumRepositoryViewModel.CanDropMediaItems(normalAlbum).ShouldBeTrue();
		AlbumRepositoryViewModel.CanDropMediaItems(smartAlbum).ShouldBeFalse();
		AlbumRepositoryViewModel.CanDropMediaItems(null).ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AlbumRepositoryViewModel.ShouldAutoExpandOnDrag"/> が子アルバムを持ち未展開のノードのみ <c>true</c> を返すことを確認します。
	/// </summary>
	[Fact]
	public void ShouldAutoExpandOnDrag_ReturnsTrueOnlyForCollapsedParent() {
		var parent = new AlbumObject(null, "Travel", [
			new ValueCountPair<string>("Travel", 0),
			new ValueCountPair<string>("Travel/2026", 1),
		]);
		var leaf = parent.ChildAlbums.ShouldHaveSingleItem();

		AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(parent).ShouldBeTrue();

		parent.IsExpanded = true;
		AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(parent).ShouldBeFalse();

		parent.IsExpanded = false;
		parent.IsSmart = true;
		AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(parent).ShouldBeTrue();

		AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(leaf).ShouldBeFalse();
		AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(null).ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AlbumRepositoryViewModel.AddItemsAsync"/> が通常アルバムへアイテムを追加し、重複をスキップして件数を更新することを確認します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_NormalAlbum_AddsDistinctItemsAndUpdatesCount() {
		var dbFactory = new SqliteTestDbFactory();
		this._disposables.Add(dbFactory);
		await SeedMediaItemsAsync(dbFactory, 1, 2);

		var (vm, albumRepository) = this.CreateSut(dbFactory);
		await albumRepository.GetOrCreateAsync("Travel");
		await albumRepository.GetOrCreateAsync("Travel/2026");

		var travel = vm.RootAlbum.Value.ChildAlbums.ShouldHaveSingleItem();
		var album2026 = travel.ChildAlbums.ShouldHaveSingleItem();

		await vm.AddItemsAsync(album2026, [1, 2, 1]);
		await vm.AddItemsAsync(album2026, [2]);

		album2026.FileCount.ShouldBe(2);
		travel.FileCount.ShouldBe(2);

		await using var db = await dbFactory.CreateDbContextAsync();
		var savedIds = await db.MediaItemAlbums
			.OrderBy(x => x.MediaItemId)
			.Select(x => x.MediaItemId)
			.ToListAsync();
		savedIds.ShouldBe([1, 2]);
	}

	/// <summary>
	/// <see cref="AlbumRepositoryViewModel.AddItemsAsync"/> がスマートアルバムや空の ID 一覧に対して何もしないことを確認します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_SmartAlbumOrEmptyIds_DoesNotModifyDatabase() {
		var dbFactory = new SqliteTestDbFactory();
		this._disposables.Add(dbFactory);
		await SeedMediaItemsAsync(dbFactory, 1);

		var (vm, albumRepository) = this.CreateSut(dbFactory);
		await albumRepository.GetOrCreateAsync("Photos");
		await albumRepository.CreateSmartAlbumAsync("Smart", [new WordSearchCondition { Word = "cat" }]);

		var normalAlbum = vm.RootAlbum.Value.ChildAlbums.First(x => x.AlbumPath == "Photos");
		var smartAlbum = vm.RootAlbum.Value.ChildAlbums.First(x => x.AlbumPath == "Smart");

		await vm.AddItemsAsync(normalAlbum, []);
		await vm.AddItemsAsync(smartAlbum, [1]);

		normalAlbum.FileCount.ShouldBe(0);
		smartAlbum.FileCount.ShouldBe(0);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItemAlbums.CountAsync()).ShouldBe(0);
	}

	private (AlbumRepositoryViewModel ViewModel, AlbumRepository AlbumRepository) CreateSut(IDbContextFactory<MediaDeckDbContext> dbFactory) {
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		var provider = services.BuildServiceProvider();
		this._disposables.Add(provider);

		var tabState = provider.GetRequiredService<TabStateModel>();
		var rootState = provider.GetRequiredService<RootStateModel>();
		rootState.Tabs.Add(tabState);

		var stateStore = new Mock<IStateStore>();
		stateStore.Setup(x => x.RootState).Returns(rootState);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(a => a());

		var dispatcher = new SearchConditionNotificationDispatcher();
		this._disposables.Add(dispatcher);

		var serializer = new SearchConditionSerializer(
			provider.GetRequiredService<IServiceScopeFactory>(),
			NullLogger<SearchConditionSerializer>.Instance);

		var albumRepository = new AlbumRepository(
			dbFactory,
			dispatcher,
			tabState,
			uiDispatcher.Object,
			new DatabaseWriteCoordinator(),
			stateStore.Object,
			serializer);
		this._disposables.Add(albumRepository);

		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());

		var folderRepository = new FolderRepository(dbFactory, dispatcher, tabState, uiDispatcher.Object);
		this._disposables.Add(folderRepository);

		var searchConditionManager = new SearchConditionManager(dispatcher, tagsManager.Object, folderRepository, tabState);
		this._disposables.Add(searchConditionManager);

		var filesLoader = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		var mediaContentLibrary = new MediaContentLibrary(
			filesLoader.Object,
			new SearchConfigModel(),
			searchConditionManager,
			dispatcher,
			uiDispatcher.Object);
		this._disposables.Add(mediaContentLibrary);

		var vm = new AlbumRepositoryViewModel(albumRepository, mediaContentLibrary);
		this._disposables.Add(vm);

		return (vm, albumRepository);
	}

	private static async Task SeedMediaItemsAsync(IDbContextFactory<MediaDeckDbContext> dbFactory, params long[] ids) {
		await using var db = await dbFactory.CreateDbContextAsync();
		foreach (var id in ids) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = id,
				DirectoryPath = Path.Combine("photos"),
				FilePath = Path.Combine("photos", $"item_{id}.jpg"),
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100,
			});
		}
		await db.SaveChangesAsync();
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}