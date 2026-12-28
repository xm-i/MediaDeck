using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// 一覧を見ている間に検索結果が変わっても、追加読み込みでファイルが抜けないことを、実際のデータベースで検証するテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaContentLibraryLoadMoreTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly SearchConditionNotificationDispatcher _conditionDispatcher = new();
	private readonly Subject<Unit> _searchRequested = new();
	private readonly ServiceProvider _serviceProvider;
	private readonly FolderRepository _folderRepository;
	private readonly SearchSuggestionTestSources _suggestionSources;
	private readonly SearchConditionManager _conditionManager;
	private readonly MediaContentLibrary _library;

	/// <summary>
	/// <see cref="MediaContentLibraryLoadMoreTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaContentLibraryLoadMoreTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		this._serviceProvider = services.BuildServiceProvider();
		var tabState = this._serviceProvider.GetRequiredService<TabStateModel>();
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(x => {
			x();
			return Task.CompletedTask;
		});
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(x => x());
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableCollections.ObservableList<ITagModel>());
		this._folderRepository = new FolderRepository(this._dbFactory, this._conditionDispatcher, tabState, uiDispatcher.Object);
		this._suggestionSources = new SearchSuggestionTestSources(this._dbFactory, tagsManager.Object, tabState);
		this._conditionManager = new SearchConditionManager(this._conditionDispatcher, tagsManager.Object, this._folderRepository, this._suggestionSources.AlbumRepository, this._suggestionSources.RecentConditions, tabState);
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcher.Setup(x => x.SearchRequested).Returns(this._searchRequested);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns<MediaItem>(x => Mock.Of<IMediaItemModel>(m => m.Id == x.MediaItemId));
		var searchConfig = new SearchConfigModel();
		searchConfig.InitialLoadCount.Value = 2;
		searchConfig.IncrementalLoadCount.Value = 2;
		searchConfig.MaxLoadCount.Value = 2;
		this._library = new MediaContentLibrary(
			new FilesLoader(this._dbFactory, null!, null!, mediaItemTypeService.Object),
			searchConfig,
			this._conditionManager,
			dispatcher.Object,
			uiDispatcher.Object);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._library.Dispose();
		this._conditionManager.Dispose();
		this._suggestionSources.Dispose();
		this._folderRepository.Dispose();
		this._serviceProvider.Dispose();
		this._searchRequested.Dispose();
		this._conditionDispatcher.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 読み込み済みのファイルの評価を変えて検索結果から外したり、削除したりしたあとも、続きのファイルがすべて読み込まれることを検証します。
	/// </summary>
	[Fact]
	public async Task LoadMore_AfterLoadedFilesLeftResults_LoadsAllRemainingFiles() {
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, 7).Select(i => TestMediaItems.Create(i, $"/files/{i}.jpg", configure: x => x.Rate = 3))]);
		await this.SearchByRateAsync();

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId == 1).ExecuteUpdateAsync(x => x.SetProperty(m => m.Rate, 1));
			await db.MediaItems.Where(x => x.MediaItemId == 2).ExecuteDeleteAsync();
		}

		await this._library.LoadMoreAsync(CancellationToken.None);
		this._library.Files.Select(x => x.Id).ShouldBe([1L, 2L, 3L, 4L]);
		this._library.CanLoadMore.Value.ShouldBeTrue();
		await this._library.LoadMoreAsync(CancellationToken.None);
		await this._library.LoadMoreAsync(CancellationToken.None);
		this._library.Files.Select(x => x.Id).ShouldBe([1L, 2L, 3L, 4L, 5L, 6L, 7L]);
		this._library.CanLoadMore.Value.ShouldBeFalse();
	}

	/// <summary>
	/// まだ読み込んでいないファイルが削除されても、続きがないことが分かり、追加読み込みの表示が残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadMore_AfterUnloadedFilesDeleted_StopsOfferingMore() {
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, 5).Select(i => TestMediaItems.Create(i, $"/files/{i}.jpg", configure: x => x.Rate = 3))]);
		await this.SearchByRateAsync();

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId == 3 || x.MediaItemId == 4).ExecuteDeleteAsync();
		}

		await this._library.LoadMoreAsync(CancellationToken.None);
		this._library.Files.Select(x => x.Id).ShouldBe([1L, 2L, 5L]);
		this._library.CanLoadMore.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 評価が 3 以上のファイルを検索し、最初の 2 件が読み込まれるのを待ちます。
	/// </summary>
	private async Task SearchByRateAsync() {
		this._conditionManager.SearchConditions.Add(new PropertySearchCondition { PropertyName = "Rate", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "3", IsConfigured = true });
		this._searchRequested.OnNext(Unit.Default);
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!this._library.CanLoadMore.Value) {
			(DateTime.UtcNow < timeout).ShouldBeTrue("時間内に検索が終わりませんでした");
			await Task.Delay(10);
		}
		this._library.Files.Select(x => x.Id).ShouldBe([1L, 2L]);
	}
}