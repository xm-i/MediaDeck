using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Stores.State;
using MediaDeck.Store.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// <see cref="AlbumRepository"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class AlbumRepositoryTests : IDisposable {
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
	/// アルバムのツリーが条件を満たした状態で通知されるまで待ちます。
	/// ほかのインスタンスの変更は別のスレッドで反映され、かかる時間も決まっていないため、変更する操作の前に呼び出しておき、操作のあとで待ちます。
	/// </summary>
	/// <param name="sut">対象のリポジトリ。</param>
	/// <param name="condition">待つ条件。</param>
	/// <returns>条件を満たすと完了するタスク。</returns>
	private static async Task WaitForRootAlbumAsync(AlbumRepository sut, Func<AlbumObject, bool> condition) {
		var reflected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = sut.RootAlbum.Where(condition).Subscribe(_ => reflected.TrySetResult());
		await reflected.Task.WaitAsync(TestTimeouts.Wait);
	}

	/// <summary>
	/// アルバムをリネームすると、そのアルバム（配下を含む）を条件に使うスマートアルバムの条件も新しいパスに変わり、
	/// ほかの条件や、名前の先頭が同じだけの別のアルバムの条件は変わらないことを検証します（#373）。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_RewritesSmartAlbumConditions() {
		var dbFactory = this.CreateSqliteDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1));
		using var sut = CreateSut(dbFactory);
		await sut.AddItemsAsync("Travel/2024", [1]);
		await sut.AddItemsAsync("TravelOther", [1]);
		await sut.CreateSmartAlbumAsync("Smart/Trips", [
			new AlbumSearchCondition { AlbumPath = "Travel", IncludeSubAlbums = true },
			new WordSearchCondition { Word = "cat" },
			new AlbumSearchCondition { AlbumPath = "Travel/2024" },
		]);
		await sut.CreateSmartAlbumAsync("Smart/Other", [new AlbumSearchCondition { AlbumPath = "TravelOther" }]);

		(await sut.RenameAlbumAsync("Travel", "Trips")).ShouldBe(AlbumRenameResult.Success);

		var conditions = (await sut.GetSmartAlbumConditionsAsync("Smart/Trips")).ShouldNotBeNull();
		conditions.Count.ShouldBe(3);
		var parent = conditions[0].ShouldBeOfType<AlbumSearchCondition>();
		parent.AlbumPath.ShouldBe("Trips");
		parent.IncludeSubAlbums.ShouldBeTrue();
		conditions[1].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("cat");
		conditions[2].ShouldBeOfType<AlbumSearchCondition>().AlbumPath.ShouldBe("Trips/2024");
		var others = (await sut.GetSmartAlbumConditionsAsync("Smart/Other")).ShouldNotBeNull();
		others.ShouldHaveSingleItem().ShouldBeOfType<AlbumSearchCondition>().AlbumPath.ShouldBe("TravelOther");
	}

	/// <summary>
	/// 読めない検索条件が保存されたスマートアルバムがあっても、アルバムをリネームでき、保存されている内容が消えないことを検証します（#373）。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_KeepsUnreadableSmartAlbumConditions() {
		const string UnreadableJson = "[{\"$type\":\"unknown\"}]";
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.AddRange(new Album { Path = "Travel" }, new Album { Path = "Smart", SmartSearchConditionJson = UnreadableJson });
			await db.SaveChangesAsync();
		}
		using var sut = CreateSut(dbFactory);

		(await sut.RenameAlbumAsync("Travel", "Trips")).ShouldBe(AlbumRenameResult.Success);

		await using var verifyDb = await dbFactory.CreateDbContextAsync();
		(await verifyDb.Albums.SingleAsync(x => x.Path == "Smart")).SmartSearchConditionJson.ShouldBe(UnreadableJson);
	}

	/// <summary>
	/// SQLite の変数の上限を超える件数のファイルでも、まとめてアルバムへ追加でき、追加済みのファイルは重複しないことを検証します（#371）。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_OverSqliteVariableLimit_AddsAllItems() {
		var dbFactory = this.CreateSqliteDbFactory();
		var ids = await TestMediaItems.SeedOverSqliteVariableLimitAsync(dbFactory);
		using var sut = CreateSut(dbFactory);
		await sut.AddItemsAsync("Travel", [ids[^1]]);

		await sut.AddItemsAsync("Travel", ids);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItemAlbums.Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe(ids);
	}

	private static AlbumRepository CreateSut(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IUiDispatcher? uiDispatcher = null,
		TabStateModel? tabState = null,
		ISearchConditionNotificationDispatcher? dispatcher = null,
		IDatabaseWriteCoordinator? writeCoordinator = null,
		AlbumRenameGate? renameGate = null,
		params TabStateModel[] allTabs) {
		if (dispatcher == null) {
			var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
			dispatcherMock.Setup(x => x.UpdateRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>());
			dispatcherMock.Setup(x => x.RewriteRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>());
			dispatcher = dispatcherMock.Object;
		}
		tabState ??= CreateTabState();
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var rootState = services.BuildServiceProvider().GetRequiredService<RootStateModel>();
		rootState.Tabs.AddRange(allTabs);
		var stateStore = new Mock<IStateStore>();
		stateStore.Setup(x => x.RootState).Returns(rootState);
		return new AlbumRepository(dbFactory, dispatcher, tabState, uiDispatcher ?? new RecordingUiDispatcher(), writeCoordinator ?? new DatabaseWriteCoordinator(), stateStore.Object, CreateSerializer(), renameGate ?? new AlbumRenameGate());
	}

	private static SearchConditionSerializer CreateSerializer() {
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		var provider = services.BuildServiceProvider();
		return new SearchConditionSerializer(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<SearchConditionSerializer>.Instance);
	}

	/// <summary>
	///     スマートアルバムを作成すると、ツリーでスマートアルバムとして扱われ、保存した検索条件を取り出せることを確認します。
	/// </summary>
	[Fact]
	public async Task CreateSmartAlbumAsync_SavesConditionsAndMarksTreeNode() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		var created = await sut.CreateSmartAlbumAsync("Smart/HighRate", [
			new WordSearchCondition { Word = "cat", IsExcluded = true },
			new OrSeparatorSearchCondition(),
			new FolderSearchCondition { FolderPath = "/photos" },
		]);

		created.ShouldBeTrue();
		var smart = sut.RootAlbum.Value.ChildAlbums.ShouldHaveSingleItem();
		smart.AlbumPath.ShouldBe("Smart/HighRate");
		smart.IsSmart.ShouldBeTrue();

		var conditions = await sut.GetSmartAlbumConditionsAsync("Smart/HighRate");
		conditions.ShouldNotBeNull();
		conditions.Count.ShouldBe(3);
		var word = conditions[0].ShouldBeOfType<WordSearchCondition>();
		word.Word.ShouldBe("cat");
		word.IsExcluded.ShouldBeTrue();
		conditions[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		conditions[2].ShouldBeOfType<FolderSearchCondition>().FolderPath.ShouldBe("/photos");

		// 同じパスでは作れない
		(await sut.CreateSmartAlbumAsync("Smart/HighRate", [new WordSearchCondition { Word = "dog" }])).ShouldBeFalse();
	}

	/// <summary>
	///     スマートアルバムの検索条件を更新でき、通常のアルバムは更新対象にならないことを確認します。
	/// </summary>
	[Fact]
	public async Task UpdateSmartAlbumConditionsAsync_ReplacesConditionsOnlyForSmartAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);
		await sut.CreateSmartAlbumAsync("Smart", [new WordSearchCondition { Word = "cat" }]);
		await sut.GetOrCreateAsync("Normal");

		(await sut.UpdateSmartAlbumConditionsAsync("Smart", [new WordSearchCondition { Word = "dog" }])).ShouldBeTrue();
		(await sut.UpdateSmartAlbumConditionsAsync("Normal", [new WordSearchCondition { Word = "dog" }])).ShouldBeFalse();

		var conditions = await sut.GetSmartAlbumConditionsAsync("Smart");
		conditions.ShouldNotBeNull();
		conditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("dog");
		(await sut.GetSmartAlbumConditionsAsync("Normal")).ShouldBeNull();
	}

	/// <summary>
	///     スマートアルバムを開くと、このタブの検索条件が保存した検索条件に置き換わることを確認します。
	/// </summary>
	[Fact]
	public async Task OpenSmartAlbumAsync_ReplacesSearchConditions() {
		var dbFactory = this.CreateSqliteDbFactory();
		var updateRequest = new Subject<Action<ObservableList<ISearchCondition>>>();
		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.UpdateRequest).Returns(updateRequest);
		dispatcherMock.Setup(x => x.RewriteRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>());
		var list = new ObservableList<ISearchCondition> { new WordSearchCondition { Word = "old" } };
		updateRequest.Subscribe(change => change(list));
		using var sut = CreateSut(dbFactory, dispatcher: dispatcherMock.Object);
		await sut.CreateSmartAlbumAsync("Smart", [new WordSearchCondition { Word = "new" }]);

		(await sut.OpenSmartAlbumAsync("Smart")).ShouldBeTrue();

		list.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("new");
	}

	/// <summary>
	///     スマートアルバムにはファイルを追加できず、最近使ったアルバムにも出ないことを確認します。
	/// </summary>
	[Fact]
	public async Task SmartAlbum_IsExcludedFromAddItemsAndRecentAlbums() {
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				FilePath = "/test.jpg",
				DirectoryPath = "/",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100,
			});
			await db.SaveChangesAsync();
		}
		using var sut = CreateSut(dbFactory);
		await sut.CreateSmartAlbumAsync("Smart", [new WordSearchCondition { Word = "cat" }]);
		await sut.GetOrCreateAsync("Normal");

		await sut.AddItemsAsync("Smart", [1]);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			(await db.MediaItemAlbums.CountAsync()).ShouldBe(0);
		}
		(await sut.GetRecentAlbumsAsync()).ShouldHaveSingleItem().Path.ShouldBe("Normal");
	}

	private static TabStateModel CreateTabState() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		return services.BuildServiceProvider().GetRequiredService<TabStateModel>();
	}

	/// <summary>
	///     Loadで空のDBからルートアルバムが作成されることを確認します。
	/// </summary>
	[Fact]
	public async Task Load_EmptyDb_CreatesRootAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.Load();

		sut.RootAlbum.Value.ShouldNotBeNull();
		sut.RootAlbum.Value.AlbumPath.ShouldBe("");
	}

	/// <summary>
	///     Loadでアルバムを含むDBからツリーが構築されることを確認します。
	/// </summary>
	[Fact]
	public async Task Load_WithAlbums_BuildsTree() {
		var dbFactory = this.CreateSqliteDbFactory();

		// Seed
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Travel/2024", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Travel/2025", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory);

		await sut.Load();

		sut.RootAlbum.Value.ShouldNotBeNull();
		sut.RootAlbum.Value.ChildAlbums.ShouldNotBeEmpty();
	}

	/// <summary>
	///     GetOrCreateAsyncが存在しないパスを作成することを確認します。
	/// </summary>
	[Fact]
	public async Task GetOrCreateAsync_CreatesNewAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		var result = await sut.GetOrCreateAsync("NewAlbum/Sub");

		result.ShouldNotBeNull();
		result.Path.ShouldBe("NewAlbum/Sub");
	}

	/// <summary>
	///     GetOrCreateAsyncが既存のアルバムを返すことを確認します。
	/// </summary>
	[Fact]
	public async Task GetOrCreateAsync_ReturnsExisting() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Existing", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory);
		var result = await sut.GetOrCreateAsync("Existing");

		result.ShouldNotBeNull();
		result.Path.ShouldBe("Existing");
	}

	/// <summary>
	///     AddItemsAsyncがアルバムにアイテムを追加することを確認します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_AddsMediaItems() {
		var dbFactory = this.CreateSqliteDbFactory();

		// Seed a media item
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				FilePath = "/test.jpg",
				DirectoryPath = "/",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100,
			});
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory);
		await sut.AddItemsAsync("TestAlbum", [1]);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var links = await db.MediaItemAlbums.ToListAsync();
			links.Count.ShouldBe(1);
			links[0].MediaItemId.ShouldBe(1);
		}
	}
	/// <summary>
	/// 同じファイルを重複して渡しても、すでに登録済みのファイルが混ざっていても、1 件ずつだけ登録されることを検証します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_DuplicatedAndExistingItems_AreAddedOnce() {
		var dbFactory = this.CreateSqliteDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = CreateSut(dbFactory);
		await sut.AddItemsAsync("trip", [1]);

		await sut.AddItemsAsync("TRIP", [2, 1, 2]);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.Albums.Select(x => x.Path).ToArrayAsync()).ShouldBe(["trip"]);
		(await db.MediaItemAlbums.Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe([1, 2]);
	}

	/// <summary>
	/// 登録を削除済みのファイルが混ざっていても、残りのファイルを追加できることを検証します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_WhenSomeItemsDoNotExist_AddsRemainingItems() {
		var dbFactory = this.CreateSqliteDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = CreateSut(dbFactory);

		await sut.AddItemsAsync("trip", [1, 999, 2]);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItemAlbums.Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe([1, 2]);
	}

	/// <summary>
	/// ファイルの登録を削除した通知を受けると、アルバムの件数を読み直すことを検証します。
	/// </summary>
	[Fact]
	public async Task FilesChanged_ReloadsAlbumCounts() {
		var dbFactory = this.CreateSqliteDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = CreateSut(dbFactory);
		await sut.AddItemsAsync("trip", [1, 2]);
		var reflected = WaitForRootAlbumAsync(sut, x => x.ChildAlbums is [{ FileCount: 1 }]);
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId == 1).ExecuteDeleteAsync();
		}

		FileNotifications.FilesChanged.OnNext(Unit.Default);

		await reflected;
		sut.RootAlbum.Value.ChildAlbums.Single().FileCount.ShouldBe(1);
	}

	/// <summary>
	/// 大文字と小文字だけが違うアルバム（DB では ASCII 以外の文字が区別される）が両方あるときの名前の変更は、
	/// 例外にせず重複として知らせ、何も変えないことを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_WhenCaseVariantsCollide_ReturnsDuplicatePath() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);
		await sut.GetOrCreateAsync("ＡＢＣ");
		await sut.GetOrCreateAsync("ａｂｃ");

		(await sut.RenameAlbumAsync("ａｂｃ", "Trips")).ShouldBe(AlbumRenameResult.DuplicatePath);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.Albums.Select(x => x.Path).ToArrayAsync()).ShouldBe(["ＡＢＣ", "ａｂｃ"], ignoreOrder: true);
	}

	/// <summary>
	/// 登録に失敗したときに、ファイルの入っていないアルバムだけが残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task AddItemsAsync_WhenItemDoesNotExist_DoesNotLeaveEmptyAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await Should.ThrowAsync<DbUpdateException>(() => sut.AddItemsAsync("trip", [999]));

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.Albums.AnyAsync()).ShouldBeFalse();
	}

	/// <summary>
	/// 名前の変更で子アルバムの移動先が別のアルバムと重なるときは、親も含めて何も変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_WhenChildConflicts_ChangesNothing() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);
		foreach (var path in new[] { "a", "a/x", "b/x" }) {
			await sut.GetOrCreateAsync(path);
		}

		var result = await sut.RenameAlbumAsync("a", "b");

		result.ShouldBe(AlbumRenameResult.DuplicatePath);
		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.Albums.Select(x => x.Path).OrderBy(x => x).ToArrayAsync()).ShouldBe(["a", "a/x", "b/x"]);
	}

	/// <summary>
	/// 存在しないアルバムの削除と名前の変更が、例外にならず結果で分かることを検証します。
	/// </summary>
	[Fact]
	public async Task DeleteAndRename_MissingAlbum_ReportNotFound() {
		using var sut = CreateSut(this.CreateSqliteDbFactory());

		(await sut.DeleteAlbumAsync("missing")).ShouldBeFalse();
		(await sut.RenameAlbumAsync("missing", "new")).ShouldBe(AlbumRenameResult.NotFound);
	}

	/// <summary>
	///     GetRecentAlbumsAsyncが最近のアルバムを返すことを確認します。
	/// </summary>
	[Fact]
	public async Task GetRecentAlbumsAsync_ReturnsAlbums() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "A", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "B", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory);
		var result = await sut.GetRecentAlbumsAsync();

		result.Count.ShouldBe(2);
	}

	/// <summary>
	///     空パスでGetOrCreateAsyncを呼ぶと例外がスローされることを確認します。
	/// </summary>
	[Fact]
	public async Task GetOrCreateAsync_EmptyPath_ThrowsArgumentException() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await Should.ThrowAsync<ArgumentException>(() => sut.GetOrCreateAsync(""));
	}

	/// <summary>
	/// GetOrCreateAsync で新規アルバムを作成したとき RootAlbum が更新され、他の AlbumRepository インスタンスにも通知されることを確認します。
	/// </summary>
	[Fact]
	public async Task GetOrCreateAsync_NewAlbum_UpdatesRootAlbumAndNotifiesOthers() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut1 = CreateSut(dbFactory);
		using var sut2 = CreateSut(dbFactory);

		await sut1.Load();
		await sut2.Load();
		sut1.RootAlbum.Value.ChildAlbums.ShouldBeEmpty();
		sut2.RootAlbum.Value.ChildAlbums.ShouldBeEmpty();

		var reflected = WaitForRootAlbumAsync(sut2, x => x.ChildAlbums.Count > 0);

		await sut1.GetOrCreateAsync("TestAlbum");

		sut1.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		sut1.RootAlbum.Value.ChildAlbums[0].AlbumName.ShouldBe("TestAlbum");

		await reflected;
		sut2.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		sut2.RootAlbum.Value.ChildAlbums[0].AlbumName.ShouldBe("TestAlbum");
	}

	/// <summary>
	/// DeleteAlbumAsync で単アルバムを削除するとアルバムと紐付けのみが削除され、メディア本体は残り、他の AlbumRepository にも通知されることを確認します。
	/// </summary>
	[Fact]
	public async Task DeleteAlbumAsync_LeafAlbum_DeletesAlbumAndLinksAndNotifiesOthers() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				FilePath = "/test.jpg",
				DirectoryPath = "/",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100,
			});
			await db.SaveChangesAsync();
		}

		using var sut1 = CreateSut(dbFactory);
		using var sut2 = CreateSut(dbFactory);
		await sut1.AddItemsAsync("TestAlbum", [1]);
		await sut2.Load();
		sut2.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		var reflected = WaitForRootAlbumAsync(sut2, x => x.ChildAlbums.Count == 0);

		var deleted = await sut1.DeleteAlbumAsync("TestAlbum");

		deleted.ShouldBeTrue();
		sut1.RootAlbum.Value.ChildAlbums.ShouldBeEmpty();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			(await db.Albums.CountAsync()).ShouldBe(0);
			(await db.MediaItemAlbums.CountAsync()).ShouldBe(0);
			(await db.MediaItems.CountAsync()).ShouldBe(1);
		}

		await reflected;
		sut2.RootAlbum.Value.ChildAlbums.ShouldBeEmpty();
	}

	/// <summary>
	/// 子アルバムを持つ親ノードは DeleteAlbumAsync で削除できず、子アルバムを削除した後にのみ削除できることを確認します。
	/// </summary>
	[Fact]
	public async Task DeleteAlbumAsync_ParentAlbum_ReturnsFalseAndDoesNotDelete() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.GetOrCreateAsync("Parent");
		await sut.GetOrCreateAsync("Parent/Child");

		sut.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		var parentNode = sut.RootAlbum.Value.ChildAlbums[0];
		parentNode.CanDelete.ShouldBeFalse();
		parentNode.ChildAlbums.Count.ShouldBe(1);
		parentNode.ChildAlbums[0].CanDelete.ShouldBeTrue();

		var deletedParent = await sut.DeleteAlbumAsync("Parent");
		deletedParent.ShouldBeFalse();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			(await db.Albums.CountAsync()).ShouldBe(2);
		}

		var deletedChild = await sut.DeleteAlbumAsync("Parent/Child");
		deletedChild.ShouldBeTrue();
		sut.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		sut.RootAlbum.Value.ChildAlbums[0].CanDelete.ShouldBeTrue();

		var deletedParentAfterChildRemoved = await sut.DeleteAlbumAsync("Parent");
		deletedParentAfterChildRemoved.ShouldBeTrue();
		sut.RootAlbum.Value.ChildAlbums.ShouldBeEmpty();
	}

	/// <summary>
	/// RenameAlbumAsync で単アルバムをリネームすると DB とツリーが更新され、メディアとの紐付けが維持され、他インスタンスにも通知されることを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_SingleAlbum_RenamesAndNotifiesOthers() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				FilePath = "/test.jpg",
				DirectoryPath = "/",
				MediaType = MediaType.Image,
				Description = "",
				IsUnderFolderGroup = false,
				ThumbnailFileName = "",
				FileSize = 100,
			});
			await db.SaveChangesAsync();
		}

		using var sut1 = CreateSut(dbFactory);
		using var sut2 = CreateSut(dbFactory);
		await sut1.AddItemsAsync("OldAlbum", [1]);
		await sut2.Load();
		var reflected = WaitForRootAlbumAsync(sut2, x => x.ChildAlbums.Any(a => a.AlbumPath == "NewAlbum"));

		var result = await sut1.RenameAlbumAsync("OldAlbum", "NewAlbum");

		result.ShouldBe(AlbumRenameResult.Success);
		sut1.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		sut1.RootAlbum.Value.ChildAlbums[0].AlbumPath.ShouldBe("NewAlbum");
		sut1.RootAlbum.Value.ChildAlbums[0].FileCount.ShouldBe(1);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var albums = await db.Albums.Include(a => a.MediaItemAlbums).ToListAsync();
			albums.Count.ShouldBe(1);
			albums[0].Path.ShouldBe("NewAlbum");
			albums[0].MediaItemAlbums.Count.ShouldBe(1);
		}

		await reflected;
		sut2.RootAlbum.Value.ChildAlbums[0].AlbumPath.ShouldBe("NewAlbum");
	}

	/// <summary>
	/// アルバムを追加してツリーを再構築しても、展開していたアルバムの展開状態が引き継がれることを確認します。
	/// </summary>
	[Fact]
	public async Task Load_WhenTreeIsRebuilt_PreservesExpandedAlbums() {
		var dbFactory = this.CreateSqliteDbFactory();
		var tabState = CreateTabState();
		using var sut = CreateSut(dbFactory, tabState: tabState);
		await sut.GetOrCreateAsync("Parent/Child1");
		await sut.GetOrCreateAsync("Parent/Child2");
		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Parent").IsExpanded = true;

		await sut.GetOrCreateAsync("Other");

		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Parent").IsExpanded.ShouldBeTrue();
		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Other").IsExpanded.ShouldBeFalse();
		tabState.ExpandedAlbumPaths.ShouldBe(["Parent"]);
	}

	/// <summary>
	/// RenameAlbumAsync で展開していたアルバムをリネームすると、展開状態が新しいパスに引き継がれることを確認します。
	/// 開いていないタブの展開状態も書き換えられることを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_ExpandedAlbum_KeepsExpandedStateWithNewPath() {
		var dbFactory = this.CreateSqliteDbFactory();
		var tabState = CreateTabState();
		var otherTab = CreateTabState();
		otherTab.ExpandedAlbumPaths.Add("Old");
		using var sut = CreateSut(dbFactory, tabState: tabState, allTabs: [tabState, otherTab]);
		await sut.GetOrCreateAsync("Old/Child1");
		await sut.GetOrCreateAsync("Old/Child2");
		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Old").IsExpanded = true;

		var result = await sut.RenameAlbumAsync("Old", "New");

		result.ShouldBe(AlbumRenameResult.Success);
		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "New").IsExpanded.ShouldBeTrue();
		tabState.ExpandedAlbumPaths.ShouldBe(["New"]);
		otherTab.ExpandedAlbumPaths.ShouldBe(["New"]);
	}

	/// <summary>
	/// リネームを DB に保存してから展開状態のパスを書き換えるまでの間に、ほかの通知でツリーが読み直されても、
	/// 展開していたアルバムが閉じないことを確認します（#625）。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_ReloadedBeforeExpandedPathsAreRewritten_KeepsExpandedState() {
		var dbFactory = this.CreateSqliteDbFactory();
		await SeedAlbumsAsync(dbFactory, "Old/Child1", "Old/Child2");
		var tabState = CreateTabState();
		var afterSave = () => Task.CompletedTask;
		var writeCoordinator = new Mock<IDatabaseWriteCoordinator>();
		writeCoordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<AlbumRenameResult>>>(), It.IsAny<CancellationToken>()))
			.Returns(async (Func<CancellationToken, Task<AlbumRenameResult>> operation, CancellationToken ct) => {
				var result = await operation(ct);
				await afterSave();
				return result;
			});
		using var sut = CreateSut(dbFactory, tabState: tabState, writeCoordinator: writeCoordinator.Object, allTabs: [tabState]);
		await sut.Load();
		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Old").IsExpanded = true;
		var reload = Task.CompletedTask;
		afterSave = async () => {
			reload = sut.Load();
			// リネームの途中の状態を反映する場合に、反映し終わるだけの時間を与える（反映しない場合は、リネームが終わるまで完了しない）
			await reload.WaitAsync(TimeSpan.FromMilliseconds(200)).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
		};

		await sut.RenameAlbumAsync("Old", "New");
		await reload;

		sut.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "New").IsExpanded.ShouldBeTrue();
		tabState.ExpandedAlbumPaths.ShouldBe(["New"]);
	}

	/// <summary>
	/// 別のタブがリネーム前に読み込んだ内容を、リネームのあとで反映しようとしても、展開していたアルバムが閉じないことを確認します（#625）。
	/// </summary>
	[Fact]
	public async Task Load_WhenAlbumIsRenamedWhileLoading_KeepsExpandedState() {
		var dbFactory = this.CreateSqliteDbFactory();
		await SeedAlbumsAsync(dbFactory, "Old/Child1", "Old/Child2");
		var tabState = CreateTabState();
		var otherTab = CreateTabState();
		var uiDispatcher = new PausableUiDispatcher();
		using var renameGate = new AlbumRenameGate();
		using var sut = CreateSut(dbFactory, tabState: tabState, renameGate: renameGate, allTabs: [tabState, otherTab]);
		using var other = CreateSut(dbFactory, uiDispatcher, otherTab, renameGate: renameGate, allTabs: [tabState, otherTab]);
		await other.Load();
		other.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "Old").IsExpanded = true;
		await SeedAlbumsAsync(dbFactory, "Added");
		var (paused, resume) = uiDispatcher.Pause();
		var load = other.Load();
		await paused.WaitAsync(TestTimeouts.Wait);

		await sut.RenameAlbumAsync("Old", "New");
		resume();
		await load;

		other.RootAlbum.Value.ChildAlbums.Single(x => x.AlbumPath == "New").IsExpanded.ShouldBeTrue();
		otherTab.ExpandedAlbumPaths.ShouldBe(["New"]);
	}

	/// <summary>
	/// 指定したパスのアルバムをデータベースに追加します。
	/// </summary>
	/// <param name="dbFactory">追加先のデータベースのファクトリ。</param>
	/// <param name="paths">アルバムのパス。</param>
	/// <returns>処理を表すタスク。</returns>
	private static async Task SeedAlbumsAsync(IDbContextFactory<MediaDeckDbContext> dbFactory, params string[] paths) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.Albums.AddRange(paths.Select(x => new Album { Path = x }));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// RenameAlbumAsync で親ノードをリネームすると配下の全サブアルバムのプレフィックスも一括更新されることを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_ParentAndChildAlbums_RenamesPrefix() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.GetOrCreateAsync("Travel/2024");
		await sut.GetOrCreateAsync("Travel/2025/Summer");

		var result = await sut.RenameAlbumAsync("Travel", "Trip");

		result.ShouldBe(AlbumRenameResult.Success);
		sut.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
		sut.RootAlbum.Value.ChildAlbums[0].AlbumName.ShouldBe("Trip");

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var paths = await db.Albums.Select(a => a.Path).OrderBy(p => p).ToListAsync();
			paths.ShouldBe(["Trip/2024", "Trip/2025/Summer"]);
		}
	}

	/// <summary>
	/// RenameAlbumAsync で既存パスまたは既存親グループと重複する場合は DuplicatePath を返し DB を変更しないことを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_DuplicatePath_ReturnsDuplicatePath() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.GetOrCreateAsync("AlbumA");
		await sut.GetOrCreateAsync("AlbumB");
		await sut.GetOrCreateAsync("Group/One");
		await sut.GetOrCreateAsync("Group/Two");

		(await sut.RenameAlbumAsync("AlbumA", "albumB")).ShouldBe(AlbumRenameResult.DuplicatePath);
		(await sut.RenameAlbumAsync("AlbumA", "Group")).ShouldBe(AlbumRenameResult.DuplicatePath);
		(await sut.RenameAlbumAsync("AlbumA", "Group/Three")).ShouldBe(AlbumRenameResult.Success);
	}

	/// <summary>
	/// RenameAlbumAsync で変更元自身の配下へ移動しようとした場合は InvalidDestinationUnderSource を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_DestinationUnderSource_ReturnsInvalidDestinationUnderSource() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.GetOrCreateAsync("Travel/2024");
		await sut.GetOrCreateAsync("Travel/2025");

		var result = await sut.RenameAlbumAsync("Travel", "Travel/Sub");

		result.ShouldBe(AlbumRenameResult.InvalidDestinationUnderSource);
	}

	/// <summary>
	/// RenameAlbumAsync で大文字・小文字のみの変更が正常に反映されることを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_CaseOnlyChange_UpdatesCasing() {
		var dbFactory = this.CreateSqliteDbFactory();
		using var sut = CreateSut(dbFactory);

		await sut.GetOrCreateAsync("travel");
		await sut.GetOrCreateAsync("travel/2024");

		var result = await sut.RenameAlbumAsync("travel", "Travel");

		result.ShouldBe(AlbumRenameResult.Success);
		sut.RootAlbum.Value.ChildAlbums[0].AlbumPath.ShouldBe("Travel");
		sut.RootAlbum.Value.ChildAlbums[0].ChildAlbums[0].AlbumPath.ShouldBe("Travel/2024");
	}

	/// <summary>
	/// Load が呼び出し元スレッドとは別のバックグラウンドスレッドで DB クエリを実行し、IUiDispatcher 経由で RootAlbum を更新することを確認します。
	/// </summary>
	[Fact]
	public void Load_RunsDbQueryOffCallerThread_AndUpdatesRootAlbumViaUiDispatcher() {
		var baseFactory = this.CreateSqliteDbFactory();
		using (var db = baseFactory.CreateDbContext()) {
			db.Albums.Add(new Album { Path = "Travel/2024", MediaItemAlbums = [] });
			db.SaveChanges();
		}

		var trackingFactory = new TrackingDbContextFactory(baseFactory);
		var uiDispatcher = new RecordingUiDispatcher();
		using var sut = CreateSut(trackingFactory, uiDispatcher);

		int? callerThreadId = null;
		Exception? threadException = null;
		var thread = new Thread(() => {
			try {
				callerThreadId = Environment.CurrentManagedThreadId;
				sut.Load().GetAwaiter().GetResult();
			} catch (Exception ex) {
				threadException = ex;
			}
		});
		thread.IsBackground = true;
		thread.Start();
		thread.Join(TestTimeouts.Wait).ShouldBeTrue();

		threadException.ShouldBeNull();
		callerThreadId.ShouldNotBeNull();
		trackingFactory.DbQueryThreadIds.ShouldNotBeEmpty();
		trackingFactory.DbQueryThreadIds.ShouldAllBe(id => id != callerThreadId.Value);
		uiDispatcher.RunAsyncActionCount.ShouldBe(1);
		sut.RootAlbum.Value.ShouldNotBeNull();
		sut.RootAlbum.Value.ChildAlbums.Count.ShouldBe(1);
	}

	/// <summary>
	/// アルバムをリネームすると、開いているタブ・読み込まれていないタブの両方で、
	/// そのアルバムと配下を指す検索条件が新しいパスに置き換わり、名前の前方が一致するだけのアルバムの条件は変わらないことを確認します。
	/// </summary>
	[Fact]
	public async Task RenameAlbumAsync_UpdatesSearchConditionsOfAllTabs() {
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Trip", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trip/Day1", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trips", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		// 開いているタブ: SearchConditionManager の代わりに、RewriteRequest（履歴に積まない書き換え）をこのリストに適用する
		var openTab = CreateTabState();
		openTab.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trip/Day1", IncludeSubAlbums = true });
		var openTabConditions = new ObservableList<ISearchCondition>(openTab.SearchState.SearchCondition);
		using var dispatcher = new SearchConditionNotificationDispatcher();
		using var rewriteSubscription = dispatcher.RewriteRequest.Subscribe(x => x(openTabConditions));

		var unloadedTab = CreateTabState();
		unloadedTab.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trip" });
		var otherTab = CreateTabState();
		otherTab.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trips" });

		using var sut = CreateSut(dbFactory, tabState: openTab, dispatcher: dispatcher, allTabs: [openTab, unloadedTab, otherTab]);

		var result = await sut.RenameAlbumAsync("Trip", "Journey");

		result.ShouldBe(AlbumRenameResult.Success);
		var openCondition = openTabConditions.OfType<AlbumSearchCondition>().ShouldHaveSingleItem();
		openCondition.AlbumPath.ShouldBe("Journey/Day1");
		openCondition.IncludeSubAlbums.ShouldBeTrue();
		unloadedTab.SearchState.SearchCondition.OfType<AlbumSearchCondition>().ShouldHaveSingleItem().AlbumPath.ShouldBe("Journey");
		otherTab.SearchState.SearchCondition.OfType<AlbumSearchCondition>().ShouldHaveSingleItem().AlbumPath.ShouldBe("Trips");
	}

	/// <summary>
	/// アルバムを削除すると、そのアルバムを指す検索条件が全タブから取り除かれることを確認します。
	/// </summary>
	[Fact]
	public async Task DeleteAlbumAsync_RemovesSearchConditionsOfDeletedAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Trip", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trips", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		var tab = CreateTabState();
		tab.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trip" });
		var otherTab = CreateTabState();
		otherTab.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trips" });

		using var sut = CreateSut(dbFactory, allTabs: [tab, otherTab]);

		(await sut.DeleteAlbumAsync("Trip")).ShouldBeTrue();

		tab.SearchState.SearchCondition.OfType<AlbumSearchCondition>().ShouldBeEmpty();
		otherTab.SearchState.SearchCondition.OfType<AlbumSearchCondition>().ShouldHaveSingleItem().AlbumPath.ShouldBe("Trips");
	}

	/// <summary>
	/// ツリーの展開状態の復元で、名前の前方が一致するだけのアルバム（"Trip" と "Trips"）を取り違えないことを確認します。
	/// </summary>
	[Fact]
	public async Task Load_WithAlbumSearchCondition_DoesNotExpandAlbumThatOnlySharesPrefix() {
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Trip", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trip/A", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trips", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Trips/B", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		var tabState = CreateTabState();
		tabState.SearchState.SearchCondition.Add(new AlbumSearchCondition { AlbumPath = "Trips/B" });

		using var sut = CreateSut(dbFactory, tabState: tabState);
		await sut.Load();

		var root = sut.RootAlbum.Value;
		root.ChildAlbums.First(x => x.AlbumName == "Trip").IsExpanded.ShouldBeFalse();
		root.ChildAlbums.First(x => x.AlbumName == "Trips").IsExpanded.ShouldBeTrue();
	}

	/// <summary>
	/// AlbumSearchCondition が設定されている場合、RootAlbum 更新通知の時点で IsExpanded が既に復元されていることを確認します。
	/// </summary>
	[Fact]
	public async Task Load_WithAlbumSearchCondition_RestoresIsExpandedBeforePublishingRootAlbum() {
		var dbFactory = this.CreateSqliteDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Albums.Add(new Album { Path = "Travel/2024", MediaItemAlbums = [] });
			db.Albums.Add(new Album { Path = "Travel/2025", MediaItemAlbums = [] });
			await db.SaveChangesAsync();
		}

		var tabState = CreateTabState();
		tabState.SearchState.SearchCondition.Add(new AlbumSearchCondition {
			AlbumPath = "Travel/2024",
			IncludeSubAlbums = true,
		});

		using var sut = CreateSut(dbFactory, tabState: tabState);
		AlbumObject? observedRoot = null;
		bool? observedParentExpanded = null;
		bool? observedTargetExpanded = null;
		using var subscription = sut.RootAlbum
			.Where(root => root != null)
			.Subscribe(root => {
				observedRoot = root;
				var travel = root.ChildAlbums.FirstOrDefault(x => x.AlbumName == "Travel");
				observedParentExpanded = travel?.IsExpanded;
				observedTargetExpanded = travel?.ChildAlbums.FirstOrDefault(x => x.AlbumName == "2024")?.IsExpanded;
			});

		await sut.Load();

		observedRoot.ShouldNotBeNull();
		observedParentExpanded.ShouldBe(true);
		observedTargetExpanded.ShouldBe(true);
	}

	/// <summary>
	/// 同一データで Load を 2 回呼び出してもツリーが再構築されず、UI ディスパッチャーも再呼び出しされないことを確認します。
	/// </summary>
	[Fact]
	public async Task Load_CalledTwiceWithSameData_DoesNotRebuildTreeOrInvokeUiDispatcherAgain() {
		var dbFactory = this.CreateSqliteDbFactory();
		var uiDispatcher = new RecordingUiDispatcher();
		using var sut = CreateSut(dbFactory, uiDispatcher);

		await sut.Load();
		var first = sut.RootAlbum.Value;
		var countAfterFirst = uiDispatcher.RunAsyncActionCount;

		await sut.Load();
		var second = sut.RootAlbum.Value;

		first.ShouldBeSameAs(second);
		uiDispatcher.RunAsyncActionCount.ShouldBe(countAfterFirst);
	}

	/// <summary>
	/// Dispose 後に Load を呼び出しても UI ディスパッチャー呼び出しや RootAlbum 更新が行われないことを確認します。
	/// </summary>
	[Fact]
	public async Task Load_WhenDisposed_SkipsUiUpdate() {
		var dbFactory = this.CreateSqliteDbFactory();
		var uiDispatcher = new RecordingUiDispatcher();
		var sut = CreateSut(dbFactory, uiDispatcher);

		sut.Dispose();
		await sut.Load();

		uiDispatcher.RunAsyncActionCount.ShouldBe(0);
		sut.RootAlbum.Value.ShouldBeNull();
	}

	/// <summary>
	/// ApplyIncludeSubAlbums が一致するアルバム条件を新しいインスタンスに差し替え、複数行時に不一致アルバムで他行を書き換えないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyIncludeSubAlbums_UpdatesMatchingRowsAndRespectsFallbackRule() {
		var first = new AlbumSearchCondition { AlbumPath = "Travel/2024", IncludeSubAlbums = false };
		var second = new AlbumSearchCondition { AlbumPath = "Travel/2024", IncludeSubAlbums = false };
		var list = new List<ISearchCondition> { first, new OrSeparatorSearchCondition(), second };

		AlbumRepository.ApplyIncludeSubAlbums(list, "Travel/2024", includeSubAlbums: true, fallbackToFirstRowIfSingleRow: false).ShouldBeTrue();
		var updated = list.OfType<AlbumSearchCondition>().ToArray();
		updated.Length.ShouldBe(2);
		updated.ShouldAllBe(x => x.IncludeSubAlbums);
		ReferenceEquals(updated[0], first).ShouldBeFalse();
		ReferenceEquals(updated[1], second).ShouldBeFalse();

		// 複数行で不一致アルバムの場合は変更しない
		AlbumRepository.ApplyIncludeSubAlbums(list, "Other", includeSubAlbums: false, fallbackToFirstRowIfSingleRow: false).ShouldBeFalse();
		list.OfType<AlbumSearchCondition>().ShouldAllBe(x => x.AlbumPath == "Travel/2024");

		// 単一行で不一致アルバムかつフォールバック有効なら 1 行目を置き換える
		var singleRow = new List<ISearchCondition> { new AlbumSearchCondition { AlbumPath = "Travel/2024", IncludeSubAlbums = true } };
		AlbumRepository.ApplyIncludeSubAlbums(singleRow, "Other", includeSubAlbums: false, fallbackToFirstRowIfSingleRow: true).ShouldBeTrue();
		var replaced = singleRow.OfType<AlbumSearchCondition>().ShouldHaveSingleItem();
		replaced.AlbumPath.ShouldBe("Other");
		replaced.IncludeSubAlbums.ShouldBeFalse();
	}

	/// <summary>
	/// 同期的にコールバックを実行しつつ呼び出し回数を記録するテスト用 <see cref="IUiDispatcher"/> 実装。
	/// </summary>
	private sealed class RecordingUiDispatcher : IUiDispatcher {
		private int _runAsyncActionCount;

		/// <summary>
		/// <see cref="RunAsync(Action)"/> が呼ばれた回数を取得します。
		/// </summary>
		public int RunAsyncActionCount {
			get {
				return Volatile.Read(ref this._runAsyncActionCount);
			}
		}

		/// <inheritdoc />
		public Task RunAsync(Action action) {
			Interlocked.Increment(ref this._runAsyncActionCount);
			action();
			return Task.CompletedTask;
		}

		/// <inheritdoc />
		public Task RunAsync(Func<Task> action) {
			return action();
		}
	}

	/// <summary>
	/// UI スレッドへの反映を、テストの指示で止めておけるテスト用 <see cref="IUiDispatcher"/> 実装。
	/// </summary>
	private sealed class PausableUiDispatcher : IUiDispatcher {
		private Func<Task> _beforeRun = () => Task.CompletedTask;

		/// <summary>
		/// 以降の反映を止めます。
		/// </summary>
		/// <returns>最初の反映が止まると完了するタスクと、止めた反映を再開させる処理。</returns>
		public (Task Paused, Action Resume) Pause() {
			var paused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			this._beforeRun = () => {
				paused.TrySetResult();
				return resumed.Task;
			};
			return (paused.Task, resumed.SetResult);
		}

		/// <inheritdoc />
		public async Task RunAsync(Action action) {
			await this._beforeRun();
			action();
		}

		/// <inheritdoc />
		public async Task RunAsync(Func<Task> action) {
			await this._beforeRun();
			await action();
		}
	}

	/// <summary>
	/// <see cref="CreateDbContextAsync"/> 実行時のスレッド ID を記録するテスト用ラッパーファクトリ。
	/// </summary>
	private sealed class TrackingDbContextFactory(IDbContextFactory<MediaDeckDbContext> inner) : IDbContextFactory<MediaDeckDbContext> {
		private readonly List<int> _dbQueryThreadIds = [];

		/// <summary>
		/// 記録されたマネージドスレッド ID 一覧を取得します。
		/// </summary>
		public IReadOnlyList<int> DbQueryThreadIds {
			get {
				lock (this._dbQueryThreadIds) {
					return [.. this._dbQueryThreadIds];
				}
			}
		}

		/// <inheritdoc />
		public MediaDeckDbContext CreateDbContext() {
			return inner.CreateDbContext();
		}

		/// <inheritdoc />
		public Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			lock (this._dbQueryThreadIds) {
				this._dbQueryThreadIds.Add(Environment.CurrentManagedThreadId);
			}
			return inner.CreateDbContextAsync(cancellationToken);
		}
	}
}