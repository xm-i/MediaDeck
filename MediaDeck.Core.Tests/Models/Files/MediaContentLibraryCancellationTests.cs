using System.Runtime.CompilerServices;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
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
/// <see cref="MediaContentLibrary"/> の読み込みが、途中のキャンセルや失敗のあとも正しい一覧になることを検証するテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaContentLibraryCancellationTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly SearchConditionNotificationDispatcher _conditionDispatcher = new();
	private readonly Subject<Unit> _searchRequested = new();
	private readonly ServiceProvider _serviceProvider;
	private readonly Mock<IUiDispatcher> _uiDispatcher = new();
	private readonly Mock<FilesLoader> _filesLoader = new(MockBehavior.Loose, null!, null!, null!, null!);
	private readonly SearchConfigModel _searchConfig = new();

	/// <summary>
	/// 検索のたびに呼ばれる、ファイルの読み込み元。引数は読み込み済みのファイルの ID とキャンセルトークン
	/// </summary>
	private Func<IReadOnlySet<long>, CancellationToken, IAsyncEnumerable<IMediaItemModel>> _stream = static (_, _) => AsyncEnumerable.Empty<IMediaItemModel>();

	/// <summary>
	/// <see cref="MediaContentLibraryCancellationTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaContentLibraryCancellationTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		this._serviceProvider = services.BuildServiceProvider();
		this._uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(x => {
			x();
			return Task.CompletedTask;
		});
		this._uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(x => x());
		this._filesLoader.Setup(x => x.GetFilesStreamAsync(It.IsAny<IEnumerable<ISearchCondition>>(), It.IsAny<IReadOnlySet<long>?>(), It.IsAny<int?>(), It.IsAny<long?>(), It.IsAny<CancellationToken>()))
			.Returns((IEnumerable<ISearchCondition> _, IReadOnlySet<long>? loadedIds, int? _, long? _, CancellationToken ct) => this._stream(loadedIds ?? new HashSet<long>(), ct));
		this._searchConfig.InitialLoadCount.Value = 1;
		this._searchConfig.IncrementalLoadCount.Value = 2;
	}

	/// <inheritdoc />
	public void Dispose() {
		this._searchRequested.Dispose();
		this._serviceProvider.Dispose();
		this._conditionDispatcher.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 読み込みの途中で新しい検索が始まったとき、前の検索の残りが新しい一覧へ混ざらないことを検証します。
	/// </summary>
	[Fact]
	public async Task Search_WhenSwitchedWhileLoading_ShowsOnlyNewResults() {
		using var host = this.CreateHost();
		var sut = host.Library;
		var neverCompletes = new TaskCompletionSource();
		this._stream = (_, ct) => StreamThenWaitAsync([1, 2], neverCompletes.Task, [3], ct);
		this._searchRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => sut.Files.Count > 0);

		this._stream = (_, _) => CreateFiles(11, 12).ToAsyncEnumerable();
		this._searchRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => sut.TotalCount.Value == 2);

		sut.Files.Select(x => x.Id).ShouldBe([11L, 12L]);
		await WaitUntilAsync(() => !sut.IsSearching.Value);
	}

	/// <summary>
	/// 検索が失敗したあとも検索中の表示が残らず、次の検索が普通に動くことを検証します。
	/// </summary>
	[Fact]
	public async Task Search_AfterFailure_NextSearchWorks() {
		using var host = this.CreateHost();
		var sut = host.Library;
		var failed = false;
		this._stream = (_, _) => {
			failed = true;
			throw new InvalidOperationException("検索の失敗");
		};
		this._searchRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => failed && !sut.IsSearching.Value);

		this._stream = (_, _) => CreateFiles(1).ToAsyncEnumerable();
		this._searchRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => sut.TotalCount.Value == 1);

		sut.Files.Select(x => x.Id).ShouldBe([1L]);
	}

	/// <summary>
	/// 追加読み込みを途中でやめても、次の追加読み込みで抜けや重複なく続きが読み込まれることを検証します。
	/// </summary>
	[Fact]
	public async Task LoadMore_AfterCancel_ResumesWithoutGapsOrDuplicates() {
		this._searchConfig.MaxLoadCount.Value = 5;
		this._filesLoader.Setup(x => x.GetTotalCountAsync(It.IsAny<IEnumerable<ISearchCondition>>(), It.IsAny<long?>(), It.IsAny<CancellationToken>())).ReturnsAsync(8);
		using var host = this.CreateHost();
		var sut = host.Library;
		this._stream = (_, _) => CreateFiles(1, 2, 3, 4, 5).ToAsyncEnumerable();
		this._searchRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => sut.CanLoadMore.Value);

		// 6 件目だけを読んだところで止まる。まだ画面には出ていない
		using var cts = new CancellationTokenSource();
		var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this._stream = (_, ct) => StreamThenWaitAsync([6], Task.Delay(Timeout.Infinite, CancellationToken.None), [], ct, waiting);
		var loading = sut.LoadMoreAsync(cts.Token).AsTask();
		await waiting.Task.WaitAsync(TestTimeouts.Wait);
		await cts.CancelAsync();
		await loading.WaitAsync(TestTimeouts.Wait);
		sut.Files.Select(x => x.Id).ShouldBe([1L, 2L, 3L, 4L, 5L]);
		sut.CanLoadMore.Value.ShouldBeTrue();

		this._stream = (loadedIds, _) => CreateFiles(1, 2, 3, 4, 5, 6, 7, 8).Where(x => !loadedIds.Contains(x.Id)).ToAsyncEnumerable();
		await sut.LoadMoreAsync(CancellationToken.None);

		sut.Files.Select(x => x.Id).ShouldBe([1L, 2L, 3L, 4L, 5L, 6L, 7L, 8L]);
		sut.CanLoadMore.Value.ShouldBeFalse();
	}

	private static IMediaItemModel[] CreateFiles(params long[] ids) {
		return ids.Select(id => {
			var mock = new Mock<IMediaItemModel>();
			mock.SetupGet(x => x.Id).Returns(id);
			return mock.Object;
		}).ToArray();
	}

	/// <summary>
	/// 一部のファイルを返したあと、待機してから残りを返します。
	/// </summary>
	/// <param name="first">先に返す ID</param>
	/// <param name="gate">残りを返す前に待つ処理</param>
	/// <param name="rest">待機後に返す ID</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <param name="waiting">待機に入ったことの通知先</param>
	/// <returns>ファイルの列</returns>
	private static async IAsyncEnumerable<IMediaItemModel> StreamThenWaitAsync(long[] first, Task gate, long[] rest, [EnumeratorCancellation] CancellationToken ct, TaskCompletionSource? waiting = null) {
		foreach (var file in CreateFiles(first)) {
			yield return file;
		}
		waiting?.TrySetResult();
		await gate.WaitAsync(ct);
		foreach (var file in CreateFiles(rest)) {
			yield return file;
		}
	}

	private static async Task WaitUntilAsync(Func<bool> condition) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition()) {
			(DateTime.UtcNow < timeout).ShouldBeTrue("時間内に条件が満たされませんでした");
			await Task.Delay(10);
		}
	}

	/// <summary>
	/// テスト対象を作ります。購読が残ると xUnit がテストの終了を待ち続けるため、テストメソッドの中で破棄してください。
	/// </summary>
	/// <returns>テスト対象と依存オブジェクト</returns>
	private Host CreateHost() {
		var tabState = this._serviceProvider.GetRequiredService<TabStateModel>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableCollections.ObservableList<ITagModel>());
		var folderRepository = new FolderRepository(this._dbFactory, this._conditionDispatcher, tabState, this._uiDispatcher.Object);
		var sources = new SearchSuggestionTestSources(this._dbFactory, tagsManager.Object, tabState);
		var conditionManager = new SearchConditionManager(this._conditionDispatcher, tagsManager.Object, folderRepository, sources.AlbumRepository, sources.RecentConditions, tabState);
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcher.Setup(x => x.SearchRequested).Returns(this._searchRequested);
		return new Host(
			new MediaContentLibrary(this._filesLoader.Object, this._searchConfig, conditionManager, dispatcher.Object, this._uiDispatcher.Object),
			conditionManager,
			folderRepository,
			sources);
	}

	/// <summary>
	/// テスト対象と、一緒に破棄する依存オブジェクト。
	/// </summary>
	private sealed record Host(MediaContentLibrary Library, SearchConditionManager ConditionManager, FolderRepository FolderRepository, SearchSuggestionTestSources Sources) : IDisposable {
		/// <inheritdoc />
		public void Dispose() {
			this.Library.Dispose();
			this.ConditionManager.Dispose();
			this.Sources.Dispose();
			this.FolderRepository.Dispose();
		}
	}
}