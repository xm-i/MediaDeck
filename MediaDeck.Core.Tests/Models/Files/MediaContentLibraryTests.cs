using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="MediaContentLibrary"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaContentLibraryTests : IDisposable {
	private readonly MediaContentLibrary _sut;
	private readonly SearchSuggestionTestSources _suggestionSources;
	private readonly SearchConditionManager _searchConditionManager;
	private readonly FolderRepository _folderRepository;
	private readonly SearchConditionNotificationDispatcher _dispatcher;
	private readonly ServiceProvider _serviceProvider;
	private readonly SqliteTestDbFactory _dbFactory;

	/// <summary>
	/// <see cref="MediaContentLibraryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaContentLibraryTests() {
		var filesLoader = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!).Object;
		var searchConfig = new SearchConfigModel();

		// Build TabStateModel via DI
		var services = new ServiceCollection();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<SearchStateModel>();
		services.AddSingleton<ViewerStateModel>();
		services.AddSingleton<TabStateModel>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		this._serviceProvider = services.BuildServiceProvider();
		var tabState = this._serviceProvider.GetRequiredService<TabStateModel>();

		this._dispatcher = new SearchConditionNotificationDispatcher();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableCollections.ObservableList<MediaDeck.Composition.Interfaces.Tags.ITagModel>());

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		// 実 SQLite インメモリ DB を用いた FolderRepository
		this._dbFactory = new SqliteTestDbFactory();
		this._folderRepository = new FolderRepository(this._dbFactory, this._dispatcher, tabState, uiDispatcher.Object);

		this._suggestionSources = new SearchSuggestionTestSources(this._dbFactory, tagsManager.Object, tabState);
		this._searchConditionManager = new SearchConditionManager(this._dispatcher, tagsManager.Object, this._folderRepository, this._suggestionSources.AlbumRepository, this._suggestionSources.RecentConditions, tabState);

		this._sut = new MediaContentLibrary(filesLoader, searchConfig, this._searchConditionManager, this._dispatcher, uiDispatcher.Object);
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._searchConditionManager.Dispose();
		this._suggestionSources.Dispose();
		this._folderRepository.Dispose();
		this._dbFactory.Dispose();
		this._dispatcher.Dispose();
		this._serviceProvider.Dispose();
	}

	[Fact]
	public void Files_InitiallyEmpty() {
		this._sut.Files.ShouldBeEmpty();
	}

	[Fact]
	public void CanLoadMore_DefaultFalse() {
		this._sut.CanLoadMore.Value.ShouldBeFalse();
	}

	[Fact]
	public void SearchElapsedMilliseconds_DefaultNull() {
		this._sut.SearchElapsedMilliseconds.Value.ShouldBeNull();
	}

	[Fact]
	public void TotalCount_DefaultNull() {
		this._sut.TotalCount.Value.ShouldBeNull();
	}

	[Fact]
	public void Dispose_DoesNotThrow() {
		Should.NotThrow(() => this._sut.Dispose());
	}

	private static Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> CreateFileMock(long id) {
		var mock = new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel>();
		mock.Setup(x => x.Id).Returns(id);
		return mock;
	}

	private static async Task WaitForConditionAsync(Func<bool> condition, int timeoutMs = TestTimeouts.WaitMilliseconds) {
		var sw = System.Diagnostics.Stopwatch.StartNew();
		while (!condition()) {
			if (sw.ElapsedMilliseconds > timeoutMs) {
				throw new TimeoutException("Condition was not met within timeout.");
			}
			await Task.Delay(10);
		}
	}

	/// <summary>
	/// 新しい検索が実行された際、前回の検索セッションで読み込まれたファイルモデルが破棄されることを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_DisposesPreviousSessionFiles_WhenNewSearchTriggered() {
		var mockFile1 = CreateFileMock(1);
		var mockFile2 = CreateFileMock(2);

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);

		var callCount = 0;
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? _, int? _, long? _, CancellationToken _) => {
				callCount++;
				return callCount == 1
					? new[] { mockFile1.Object }.ToAsyncEnumerable()
					: new[] { mockFile2.Object }.ToAsyncEnumerable();
			});

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);

		// 1回目の検索
		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);

		sut.Files[0].ShouldBe(mockFile1.Object);
		mockFile1.Verify(x => x.Dispose(), Times.Never);

		// 2回目の検索
		searchRequested.OnNext(Unit.Default);
		// 別のスレッドで入れ替わるため、件数を確かめてから取り出すのではなく、1 回の呼び出しで確かめる
		await WaitForConditionAsync(() => sut.Files.Contains(mockFile2.Object));

		// 1回目のファイルモデルがセッション更新により破棄されていることを検証
		mockFile1.Verify(x => x.Dispose(), Times.Once);
		mockFile2.Verify(x => x.Dispose(), Times.Never);
	}

	/// <summary>
	/// 初回検索で件数読み込み後に <c>GetTotalCountAsync</c> が完了する前のタイミングで <c>LoadMoreAsync</c> が呼ばれても、
	/// ロック解放後に <c>CanLoadMore</c> を評価して次のバッチを正しく読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadMoreAsync_CalledWhileInitialGetTotalCountPending_WaitsForInitialSearchAndLoadsNextBatch() {
		var mockFile1 = CreateFileMock(1);
		var mockFile2 = CreateFileMock(2);
		var mockFile3 = CreateFileMock(3);

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);

		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? loadedIds, int? _, long? _, CancellationToken _) => {
				return loadedIds is null or { Count: 0 }
					? new[] { mockFile1.Object, mockFile2.Object }.ToAsyncEnumerable()
					: new[] { mockFile3.Object }.ToAsyncEnumerable();
			});

		var totalCountEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var totalCountResult = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
		filesLoaderMock.Setup(x => x.GetTotalCountAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(async () => {
				totalCountEntered.TrySetResult();
				return await totalCountResult.Task.ConfigureAwait(false);
			});

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		var searchConfig = new SearchConfigModel();
		searchConfig.MaxLoadCount.Value = 2;
		searchConfig.InitialLoadCount.Value = 2;
		searchConfig.IncrementalLoadCount.Value = 2;

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, searchConfig, this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);

		// 1. 初回検索を開始し、GetTotalCountAsync で待機状態にする（Files.Count == 2 かつ CanLoadMore == false）
		searchRequested.OnNext(Unit.Default);
		await totalCountEntered.Task.WaitAsync(TestTimeouts.Wait);
		await WaitForConditionAsync(() => sut.Files.Count == 2);
		sut.CanLoadMore.Value.ShouldBeFalse();

		// 2. GetTotalCountAsync 完了前に LoadMoreAsync を呼び出す（ロック待ちになるはず）
		var loadMoreTask = sut.LoadMoreAsync(CancellationToken.None).AsTask();
		await Task.Delay(50);
		loadMoreTask.IsCompleted.ShouldBeFalse();

		// 3. GetTotalCountAsync を完了させると、LoadMoreAsync が空振りせず 3 件目を読み込むこと
		totalCountResult.SetResult(3);
		await loadMoreTask.WaitAsync(TestTimeouts.Wait);

		sut.Files.Count.ShouldBe(3);
		sut.TotalCount.Value.ShouldBe(3);
		sut.CanLoadMore.Value.ShouldBeFalse();
	}
	/// <summary>
	/// 追加読み込みでは、検索開始時点の ID 上限と読み込み済みのファイルの ID を渡して、続きのファイルだけを読むことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadMoreAsync_PassesSnapshotAndLoadedIds() {
		var mockFile1 = CreateFileMock(1);
		var mockFile2 = CreateFileMock(2);
		var mockFile3 = CreateFileMock(3);
		var mockFile4 = CreateFileMock(4);

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetMaxMediaItemIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync(10L);

		var requests = new List<(string LoadedIds, long? MaxId)>();
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? loadedIds, int? _, long? maxId, CancellationToken _) => {
				requests.Add((string.Join(",", (loadedIds ?? new HashSet<long>()).Order()), maxId));
				return loadedIds is null or { Count: 0 }
					? new[] { mockFile1.Object, mockFile2.Object }.ToAsyncEnumerable()
					: new[] { mockFile3.Object, mockFile4.Object }.ToAsyncEnumerable();
			});
		filesLoaderMock.Setup(x => x.GetTotalCountAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.ReturnsAsync(4);

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		var searchConfig = new SearchConfigModel();
		searchConfig.MaxLoadCount.Value = 2;
		searchConfig.InitialLoadCount.Value = 2;
		searchConfig.IncrementalLoadCount.Value = 2;

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, searchConfig, this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);

		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.CanLoadMore.Value);

		await sut.LoadMoreAsync(CancellationToken.None);

		requests.ToArray().ShouldBe(new (string, long?)[] { ("", 10L), ("1,2", 10L) });
		sut.Files.ToArray().ShouldBe(new[] { mockFile1.Object, mockFile2.Object, mockFile3.Object, mockFile4.Object });
		// 全体件数に達したため、続きはない
		sut.CanLoadMore.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 初回検索の実行中だけ <see cref="MediaContentLibrary.IsSearching"/> が <see langword="true"/> になり、
	/// 完了後に <see langword="false"/> へ戻ること、また追加読み込みでは <see langword="true"/> にならないことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_SetsIsSearchingDuringInitialSearchAndResetsOnCompletion() {
		var mockFile1 = CreateFileMock(1);
		var mockFile2 = CreateFileMock(2);

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);

		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? loadedIds, int? _, long? _, CancellationToken _) => {
				return loadedIds is null or { Count: 0 }
					? new[] { mockFile1.Object }.ToAsyncEnumerable()
					: new[] { mockFile2.Object }.ToAsyncEnumerable();
			});

		var totalCountEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var totalCountResult = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
		filesLoaderMock.Setup(x => x.GetTotalCountAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(async () => {
				totalCountEntered.TrySetResult();
				return await totalCountResult.Task.ConfigureAwait(false);
			});

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		var searchConfig = new SearchConfigModel();
		searchConfig.MaxLoadCount.Value = 1;
		searchConfig.InitialLoadCount.Value = 1;
		searchConfig.IncrementalLoadCount.Value = 1;

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, searchConfig, this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		sut.IsSearching.Value.ShouldBeFalse();

		searchRequested.OnNext(Unit.Default);
		await totalCountEntered.Task.WaitAsync(TestTimeouts.Wait);
		sut.IsSearching.Value.ShouldBeTrue();

		totalCountResult.SetResult(2);
		await WaitForConditionAsync(() => !sut.IsSearching.Value && sut.CanLoadMore.Value);
		sut.IsSearching.Value.ShouldBeFalse();

		var loadMoreEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var loadMoreGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(WaitAndReturnAsync(mockFile2.Object, loadMoreEntered, loadMoreGate));

		var loadMoreTask = sut.LoadMoreAsync(CancellationToken.None).AsTask();
		await loadMoreEntered.Task.WaitAsync(TestTimeouts.Wait);
		sut.IsSearching.Value.ShouldBeFalse();
		loadMoreGate.SetResult();
		await loadMoreTask.WaitAsync(TestTimeouts.Wait);
		sut.IsSearching.Value.ShouldBeFalse();

		static async IAsyncEnumerable<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> WaitAndReturnAsync(
			MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel item,
			TaskCompletionSource entered,
			TaskCompletionSource gate) {
			entered.TrySetResult();
			await gate.Task.ConfigureAwait(false);
			yield return item;
		}
	}

	/// <summary>
	/// 検索中に新しい検索が発行されて前の検索がキャンセルされた場合でも、
	/// 新しい検索が完了するまで <see cref="MediaContentLibrary.IsSearching"/> が <see langword="true"/> のまま維持されることを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_KeepsIsSearchingTrueWhenSwitchedByNewSearch() {
		var mockFile2 = CreateFileMock(2);

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);

		var firstSearchEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondSearchEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondSearchGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var callCount = 0;

		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? _, int? _, long? _, CancellationToken ct) => {
				callCount++;
				return callCount == 1
					? WaitUntilCanceledAsync(firstSearchEntered, ct)
					: WaitForGateAndYieldAsync(mockFile2.Object, secondSearchEntered, secondSearchGate, ct);
			});

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);

		// 1回目の検索を開始して待機させる
		searchRequested.OnNext(Unit.Default);
		await firstSearchEntered.Task.WaitAsync(TestTimeouts.Wait);
		sut.IsSearching.Value.ShouldBeTrue();

		// 2回目の検索を発行（Switch により 1回目はキャンセルされる）
		searchRequested.OnNext(Unit.Default);
		await secondSearchEntered.Task.WaitAsync(TestTimeouts.Wait);
		sut.IsSearching.Value.ShouldBeTrue();

		// 2回目の検索を完了させる
		secondSearchGate.SetResult();
		await WaitForConditionAsync(() => !sut.IsSearching.Value && sut.Files.Count == 1);
		sut.IsSearching.Value.ShouldBeFalse();

		static async IAsyncEnumerable<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> WaitUntilCanceledAsync(
			TaskCompletionSource entered,
			[System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct) {
			entered.TrySetResult();
			await Task.Delay(Timeout.InfiniteTimeSpan, ct).ConfigureAwait(false);
			yield break;
		}

		static async IAsyncEnumerable<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> WaitForGateAndYieldAsync(
			MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel item,
			TaskCompletionSource entered,
			TaskCompletionSource gate,
			[System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct) {
			entered.TrySetResult();
			await gate.Task.WaitAsync(ct).ConfigureAwait(false);
			yield return item;
		}
	}

	/// <summary>
	/// 再解析通知の受信時に検索結果をクリアせず、読み込み済みモデルをインプレース更新することを確認する。
	/// </summary>
	[Fact]
	public async Task FileReanalyzed_UpdatesExistingModelInPlaceWithoutClearingFiles() {
		var existingModel = new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel>();
		existingModel.Setup(m => m.Id).Returns(42);
		var updatedRecord = new MediaDeck.Composition.Tables.MediaItem {
			MediaItemId = 42,
			MediaType = MediaDeck.Composition.Enum.MediaType.Image,
			IsUnderFolderGroup = false,
			FilePath = Path.Combine(Path.GetTempPath(), "reanalyzed.jpg"),
			DirectoryPath = Path.GetTempPath(),
			Description = string.Empty
		};

		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetMaxMediaItemIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync(42);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(YieldSingleAsync(existingModel.Object));

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);

		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		var mediaItemTypeServiceMock = new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.IMediaItemTypeService>();
		var updatedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		mediaItemTypeServiceMock
			.Setup(x => x.UpdateMediaItemModelFromRecord(existingModel.Object, updatedRecord))
			.Callback(() => updatedTcs.TrySetResult());

		using var sut = new MediaContentLibrary(
			filesLoaderMock.Object,
			new SearchConfigModel(),
			this._searchConditionManager,
			dispatcherMock.Object,
			uiDispatcher.Object,
			mediaItemTypeService: mediaItemTypeServiceMock.Object);

		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);

		MediaDeck.Core.Models.NotificationDispatcher.FileNotifications.FileReanalyzed.OnNext(updatedRecord);
		await updatedTcs.Task.WaitAsync(TestTimeouts.Wait);

		sut.Files.Count.ShouldBe(1);
		sut.Files[0].ShouldBeSameAs(existingModel.Object);
		mediaItemTypeServiceMock.Verify(x => x.UpdateMediaItemModelFromRecord(existingModel.Object, updatedRecord), Times.Once);

		static async IAsyncEnumerable<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> YieldSingleAsync(
			MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel item) {
			await Task.Yield();
			yield return item;
		}
	}

	/// <summary>
	/// 閲覧履歴を消去すると、読み込み済みのモデルの最終閲覧日時も空になることを確認する。
	/// </summary>
	[Fact]
	public async Task ViewHistoryCleared_ClearsLoadedModels() {
		var viewed = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_100_001, FilePath = "1.jpg", LastViewedTime = new DateTime(2026, 12, 26) };
		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { viewed }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);

		FileNotifications.ViewHistoryCleared.OnNext(Unit.Default);

		await WaitForConditionAsync(() => viewed.LastViewedTime is null);
		viewed.LastViewedTime.ShouldBeNull();
	}

	/// <summary>
	/// クラウドのみかどうかが変わると、読み込み済みのモデルに反映し、表示の更新を知らせることを確認する。
	/// </summary>
	[Fact]
	public async Task CloudOnlyStatesChanged_UpdatesLoadedModels() {
		var changed = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_300_001, FilePath = "1.jpg" };
		var other = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_300_002, FilePath = "2.jpg", IsCloudOnly = true };
		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { changed, other }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 2);
		var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = sut.BatchUpdated.Subscribe(_ => updated.TrySetResult());

		// 読み込んでいないファイルが含まれていてもよい
		FileNotifications.CloudOnlyStatesChanged.OnNext(new Dictionary<long, bool> { [changed.Id] = true, [8_300_003] = true });
		await updated.Task.WaitAsync(TestTimeouts.Wait);

		(changed.IsCloudOnly, other.IsCloudOnly).ShouldBe((true, true));
	}

	/// <summary>
	/// 評価とキーワードを取り込むと、読み込み済みのモデルの評価とタグに反映し、表示の更新を知らせることを確認する。取り込みのあとに付けた評価や、付いているタグは変えない。
	/// </summary>
	[Fact]
	public async Task AnnotationsImported_UpdatesLoadedModels() {
		var existingTag = new Mock<ITagModel>();
		existingTag.Setup(x => x.TagId).Returns(1);
		var newTag = new Mock<ITagModel>();
		newTag.Setup(x => x.TagId).Returns(2);
		var unrated = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_200_001, FilePath = "1.jpg", Rate = -1, Tags = [existingTag.Object] };
		var rated = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_200_002, FilePath = "2.jpg", Rate = 2 };
		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { unrated, rated }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 2);
		var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = sut.BatchUpdated.Subscribe(_ => updated.TrySetResult());

		// 読み込んでいないファイルが含まれていてもよい
		FileNotifications.AnnotationsImported.OnNext(new(
			new Dictionary<long, int> { [unrated.Id] = 4, [rated.Id] = 5, [8_200_003] = 3 },
			new Dictionary<long, IReadOnlyList<ITagModel>> { [unrated.Id] = [existingTag.Object, newTag.Object], [8_200_003] = [newTag.Object] }));
		await updated.Task.WaitAsync(TestTimeouts.Wait);

		(unrated.Rate, rated.Rate).ShouldBe((4, 2));
		unrated.Tags.ShouldBe([existingTag.Object, newTag.Object]);
		rated.Tags.ShouldBeEmpty();
	}

	/// <summary>
	/// 検索の読み込み中にサムネイルが作り直された場合でも、読み込みの終了を待って、ID が一致するモデルだけに反映することを確認する。
	/// </summary>
	[Fact]
	public async Task ThumbnailRegenerated_WhileLoading_AppliesToMatchingModelAfterLoad() {
		var target = CreateFileModel(8_000_001);
		var other = CreateFileModel(8_000_002);
		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var filesLoaderMock = new Mock<FilesLoader>(
			MockBehavior.Loose,
			null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition> _, IReadOnlySet<long>? _, int? _, long? _, CancellationToken ct) => YieldAfterGateAsync(ct));

		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);

		searchRequested.OnNext(Unit.Default);
		await entered.Task.WaitAsync(TestTimeouts.Wait);
		FileNotifications.ThumbnailRegenerated.OnNext(new MediaDeck.Composition.Objects.MediaItemThumbnail(target.Id) {
			FilePath = "new.jpg",
			Size = 240
		});
		target.ThumbnailRevision.ShouldBe(0);
		gate.SetResult();

		await WaitForConditionAsync(() => target.ThumbnailRevision == 1);
		sut.Files.ShouldBe([target, other]);
		target.ThumbnailFilePath.ShouldBe("new.jpg");
		target.ThumbnailSize.ShouldBe(240);
		other.ThumbnailRevision.ShouldBe(0);
		other.ThumbnailFilePath.ShouldBe("old.jpg");

		static MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel CreateFileModel(long id) {
			return new() {
				Id = id,
				FilePath = $"{id}.jpg",
				ThumbnailFilePath = "old.jpg",
				ThumbnailSize = 300
			};
		}

		async IAsyncEnumerable<MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel> YieldAfterGateAsync(
			[System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct) {
			entered.TrySetResult();
			await gate.Task.WaitAsync(ct).ConfigureAwait(false);
			yield return target;
			yield return other;
		}
	}

	/// <summary>
	/// 一括再解析の完了通知は、読み込み済みモデルを 1 件以上更新した場合だけ <see cref="MediaContentLibrary.BatchUpdated"/> を 1 回発行し、
	/// 無関係な ID の再解析だけでは発行しないことを確認する。
	/// </summary>
	[Fact]
	public async Task ReanalysisBatchCompleted_RaisesBatchUpdatedOnlyWhenLoadedModelUpdated() {
		var existing = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_200_001, FilePath = "1.jpg" };
		var unrelatedRecord = new MediaDeck.Composition.Tables.MediaItem {
			MediaItemId = 9_999_999,
			MediaType = MediaDeck.Composition.Enum.MediaType.Image,
			DirectoryPath = string.Empty,
			FilePath = "other.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false
		};
		var matchingRecord = new MediaDeck.Composition.Tables.MediaItem {
			MediaItemId = existing.Id,
			MediaType = MediaDeck.Composition.Enum.MediaType.Image,
			DirectoryPath = string.Empty,
			FilePath = "1.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false
		};

		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { existing }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		var typeService = new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.IMediaItemTypeService>();

		using var sut = new MediaContentLibrary(
			filesLoaderMock.Object,
			new SearchConfigModel(),
			this._searchConditionManager,
			dispatcherMock.Object,
			uiDispatcher.Object,
			mediaItemTypeService: typeService.Object);
		var batchUpdatedCount = 0;
		using var batchSub = sut.BatchUpdated.Subscribe(_ => batchUpdatedCount++);

		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);

		FileNotifications.FileReanalyzed.OnNext(unrelatedRecord);
		FileNotifications.ReanalysisBatchCompleted.OnNext(Unit.Default);
		await Task.Delay(50);
		batchUpdatedCount.ShouldBe(0);

		FileNotifications.FileReanalyzed.OnNext(matchingRecord);
		FileNotifications.ReanalysisBatchCompleted.OnNext(Unit.Default);
		await WaitForConditionAsync(() => batchUpdatedCount == 1);
		batchUpdatedCount.ShouldBe(1);
		typeService.Verify(x => x.UpdateMediaItemModelFromRecord(existing, matchingRecord), Times.Once);
	}

	/// <summary>
	/// 閲覧履歴の消去で 1 件以上クリアされた場合のみ <see cref="MediaContentLibrary.BatchUpdated"/> を発行することを確認する。
	/// </summary>
	[Fact]
	public async Task ViewHistoryCleared_RaisesBatchUpdatedOnlyWhenAnyModelCleared() {
		var viewed = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_200_002, FilePath = "1.jpg", LastViewedTime = new DateTime(2026, 12, 26) };
		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { viewed }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => { a(); return Task.CompletedTask; });
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		var batchUpdatedCount = 0;
		using var batchSub = sut.BatchUpdated.Subscribe(_ => batchUpdatedCount++);

		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);

		FileNotifications.ViewHistoryCleared.OnNext(Unit.Default);
		await WaitForConditionAsync(() => batchUpdatedCount == 1);
		viewed.LastViewedTime.ShouldBeNull();

		// すでにすべて null の場合は再発行しない
		FileNotifications.ViewHistoryCleared.OnNext(Unit.Default);
		await Task.Delay(50);
		batchUpdatedCount.ShouldBe(1);
	}

	/// <summary>
	/// サムネイル再生成の通知が読み込み対象外の ID だった場合は、UI スレッドへディスパッチしないことを確認する。
	/// </summary>
	[Fact]
	public async Task ThumbnailRegenerated_WhenIdIsNotLoaded_DoesNotDispatchToUi() {
		var loaded = new MediaDeck.Core.Tests.Models.Files.Sort.TestFileModel { Id = 8_200_003, FilePath = "1.jpg" };
		var filesLoaderMock = new Mock<FilesLoader>(MockBehavior.Loose, null!, null!, null!, null!);
		filesLoaderMock.Setup(x => x.GetFilesStreamAsync(
				It.IsAny<IEnumerable<MediaDeck.Composition.Interfaces.Files.ISearchCondition>>(),
				It.IsAny<IReadOnlySet<long>?>(),
				It.IsAny<int?>(),
				It.IsAny<long?>(),
				It.IsAny<CancellationToken>()))
			.Returns(new MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IMediaItemModel[] { loaded }.ToAsyncEnumerable());
		var searchRequested = new Subject<Unit>();
		var dispatcherMock = new Mock<MediaDeck.Composition.Interfaces.Notifications.ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(d => d.SearchRequested).Returns(searchRequested);
		var runCount = 0;
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			Interlocked.Increment(ref runCount);
			a();
			return Task.CompletedTask;
		});
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());

		using var sut = new MediaContentLibrary(filesLoaderMock.Object, new SearchConfigModel(), this._searchConditionManager, dispatcherMock.Object, uiDispatcher.Object);
		searchRequested.OnNext(Unit.Default);
		await WaitForConditionAsync(() => sut.Files.Count == 1);
		var runCountAfterLoad = runCount;

		FileNotifications.ThumbnailRegenerated.OnNext(new MediaDeck.Composition.Objects.MediaItemThumbnail(9_999_998) {
			FilePath = "other.jpg",
			Size = 300
		});
		await Task.Delay(50);

		runCount.ShouldBe(runCountAfterLoad);
	}
}