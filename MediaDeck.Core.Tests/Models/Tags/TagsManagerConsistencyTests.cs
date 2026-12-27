using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Tests.Models.Files.Sort;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tags;

/// <summary>
/// <see cref="TagsManager"/> について、データベースとメモリ上の状態が食い違わないことを検証するテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class TagsManagerConsistencyTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();

	/// <inheritdoc />
	public void Dispose() {
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 一部のファイルにだけ付いているタグをまとめて付けたとき、付いていなかったファイルだけに付き、使用数もその分だけ増えることを検証します。
	/// </summary>
	[Fact]
	public async Task AddTag_PartiallyTaggedFiles_AddsOnlyMissingOnes() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		var files = CreateFiles(1, 2, 3);
		await sut.AddTagAsync([files[1]], tag);

		await sut.AddTagAsync(files, tag);

		files.ShouldAllBe(x => x.Tags.Count == 1 && x.Tags[0] == tag);
		tag.UsageCount.Value.ShouldBe(3);
		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBe([1, 2, 3]);
	}

	/// <summary>
	/// 登録を削除済みのファイルが混ざっていても、残っているファイルにはタグが付くことを検証します（#392）。
	/// </summary>
	[Fact]
	public async Task AddTag_WithRemovedFiles_TagsRemainingOnes() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		var files = CreateFiles(1, 999, 2);

		await sut.AddTagAsync(files, tag);

		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBe([1, 2]);
		tag.UsageCount.Value.ShouldBe(2);
		files.Where(x => x.Tags.Contains(tag)).Select(x => x.Id).ShouldBe([1, 2]);
	}

	/// <summary>
	/// 途中で保存に失敗したとき、一部だけ保存されたり、メモリ上だけタグが付いたりしないことを検証します。
	/// </summary>
	[Fact]
	public async Task AddTag_WhenSaveFails_ChangesNothing() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		var files = CreateFiles(1, 2);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectSecondFile BEFORE INSERT ON MediaItemTags WHEN NEW.MediaItemId = 2 BEGIN SELECT RAISE(ABORT, 'rejected'); END;");
		}

		await Should.ThrowAsync<DbUpdateException>(() => sut.AddTagAsync(files, tag));

		files.ShouldAllBe(x => x.Tags.Count == 0);
		tag.UsageCount.Value.ShouldBe(0);
		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBeEmpty();
	}

	/// <summary>
	/// 別のタブですでにタグを付けたファイルに、古い表示のまま同じタグを付けても失敗しないことを検証します。
	/// タブごとに別のモデルを持つため、もう一方のタブのモデルにはタグが付いていない状態になる。
	/// </summary>
	[Fact]
	public async Task AddTag_AlreadyTaggedInAnotherTab_DoesNotFail() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		await sut.AddTagAsync(CreateFiles(1), tag);
		var staleFiles = CreateFiles(1, 2);

		await sut.AddTagAsync(staleFiles, tag);

		staleFiles.ShouldAllBe(x => x.Tags.Contains(tag));
		tag.UsageCount.Value.ShouldBe(2);
		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBe([1, 2]);
	}

	/// <summary>
	/// 別のタブですでにタグを外したファイルから、古い表示のまま同じタグを外すと、表示からもタグが消えることを検証します。
	/// </summary>
	[Fact]
	public async Task RemoveTag_AlreadyRemovedInAnotherTab_RemovesFromModel() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		var file = CreateFiles(1);
		var staleFile = CreateFiles(1);
		await sut.AddTagAsync(file, tag);
		staleFile[0].Tags.Add(tag);
		await sut.RemoveTagAsync(file, tag.TagId);

		await sut.RemoveTagAsync(staleFile, tag.TagId);

		tag.UsageCount.Value.ShouldBe(0);
		staleFile[0].Tags.ShouldBeEmpty();
	}

	/// <summary>
	/// 複数のファイルからまとめてタグを外したとき、他のタグとほかのファイルのタグが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task RemoveTag_KeepsOtherTagsAndOtherFiles() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		using var sut = await this.CreateSutAsync();
		var travel = await CreateTagAsync(sut, "travel");
		var work = await CreateTagAsync(sut, "work");
		var files = CreateFiles(1, 2, 3);
		await sut.AddTagAsync(files, travel);
		await sut.AddTagAsync([files[0]], work);

		await sut.RemoveTagAsync([files[0], files[1]], travel.TagId);

		files[0].Tags.ShouldBe([work]);
		files[1].Tags.ShouldBeEmpty();
		files[2].Tags.ShouldBe([travel]);
		travel.UsageCount.Value.ShouldBe(1);
		(await this.GetTaggedItemIdsAsync(travel.TagId)).ShouldBe([3]);
		(await this.GetTaggedItemIdsAsync(work.TagId)).ShouldBe([1]);
	}

	/// <summary>
	/// 大文字と小文字だけが違う名前のタグを作ろうとしたときに、例外にならず既存のタグが使われることを検証します。
	/// データベースのタグ名は大文字と小文字を区別しない一意制約になっている。
	/// </summary>
	[Fact]
	public async Task CreateTag_NameDiffersOnlyInCase_ReturnsExistingTag() {
		using var sut = await this.CreateSutAsync();
		var existing = await CreateTagAsync(sut, "Travel");

		sut.ValidateTagName("travel").ShouldBe(TagNameValidationResult.Duplicate);
		(await sut.FindTagByNameAsync("TRAVEL")).ShouldBeSameAs(existing);
		(await sut.CreateTagImmediatelyAsync(null, "travel", null, string.Empty, [])).ShouldBeSameAs(existing);
		sut.CreateUniqueTagName("travel").ShouldBe("travel (2)");
	}

	/// <summary>
	/// タグ名の大文字と小文字だけを直せることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateTag_CaseOnlyRename_IsSaved() {
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");

		var result = await sut.UpdateTagAsync(tag, sut.NoCategory, "Travel", null, string.Empty, []);

		result.ShouldBe(TagNameValidationResult.Valid);
		tag.TagName.ShouldBe("Travel");
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.Tags.SingleAsync()).TagName.ShouldBe("Travel");
	}

	/// <summary>
	/// 名前だけで保存された以前のフィルターに、起動時に ID が付くことを検証します。
	/// 名前の一致するタグが無いものと、すでに移行したものは変えません。
	/// </summary>
	[Fact]
	public async Task Initialize_MigratesSavedFiltersFromNameToId() {
		int travelId;
		using (var previous = await this.CreateSutAsync()) {
			travelId = (await CreateTagAsync(previous, "travel")).TagId;
		}
		var missing = new TagFilterItemObject { TagName = "work" };
		var migrated = new TagFilterItemObject { TagId = travelId, TagName = "travel" };
		await using var provider = CreateSearchDefinitionsProvider();
		var (searchDefinitions, filter) = CreateSavedFilter(provider,
			new TagFilterItemObject { TagName = "TRAVEL", SearchType = SearchTypeInclude.Exclude },
			missing,
			migrated,
			new RateFilterItemObject { Rate = 3 });

		using var sut = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator, searchDefinitions);
		await sut.InitializeAsync();

		var item = filter.FilterItemObjects[0].ShouldBeOfType<TagFilterItemObject>();
		(item.TagId, item.TagName, item.SearchType).ShouldBe((travelId, "travel", SearchTypeInclude.Exclude));
		filter.FilterItemObjects[1].ShouldBeSameAs(missing);
		missing.TagId.ShouldBeNull();
		filter.FilterItemObjects[2].ShouldBeSameAs(migrated);
	}

	/// <summary>
	/// タグの名前を変えたあと、設定を保存できないまま終了しても、次の起動でフィルターの中の名前が今のタグに揃うことを検証します。
	/// </summary>
	[Fact]
	public async Task Initialize_WithOldNameInSavedFilter_KeepsTagAndUpdatesName() {
		int tripId;
		using (var previous = await this.CreateSutAsync()) {
			tripId = (await CreateTagAsync(previous, "trip")).TagId;
			// 同じ名前のタグがあとから作られていても、ID の指すタグのまま変わらない
			await CreateTagAsync(previous, "travel");
		}
		await using var provider = CreateSearchDefinitionsProvider();
		var (searchDefinitions, filter) = CreateSavedFilter(provider, new TagFilterItemObject { TagId = tripId, TagName = "travel" });

		using var sut = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator, searchDefinitions);
		await sut.InitializeAsync();

		var item = filter.FilterItemObjects.ShouldHaveSingleItem().ShouldBeOfType<TagFilterItemObject>();
		(item.TagId, item.TagName).ShouldBe((tripId, "trip"));
	}

	/// <summary>
	/// タグの名前を変えると、保存されているフィルター条件の中の名前も変わり、同じタグを指し続けることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateTag_Rename_UpdatesSavedFilters() {
		await using var provider = CreateSearchDefinitionsProvider();
		var (searchDefinitions, filter) = CreateSavedFilter(provider,
			new TagFilterItemObject { TagName = "TRAVEL", SearchType = SearchTypeInclude.Exclude },
			new TagFilterItemObject { TagName = "work" },
			new RateFilterItemObject { Rate = 3 });
		using var sut = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator, searchDefinitions);
		await sut.InitializeAsync();
		// 名前だけのフィルターと同じ名前のタグを作ると、そのタグの ID が付く
		var tag = await CreateTagAsync(sut, "travel");
		filter.FilterItemObjects[0].ShouldBeOfType<TagFilterItemObject>().TagId.ShouldBe(tag.TagId);
		var changeCount = 0;
		using var subscription = filter.FilterItemObjects.ObserveChanged().Subscribe(_ => changeCount++);

		// 名前以外の変更では、フィルターを変えない（検索のやり直しを起こさない）
		await sut.UpdateTagAsync(tag, sut.NoCategory, "travel", null, "detail", []);
		changeCount.ShouldBe(0);

		await sut.UpdateTagAsync(tag, sut.NoCategory, "trip", null, string.Empty, []);

		changeCount.ShouldBe(1);
		var items = filter.FilterItemObjects.OfType<TagFilterItemObject>().ToArray();
		items.Select(x => (x.TagId, x.TagName, x.SearchType)).ShouldBe([(tag.TagId, "trip", SearchTypeInclude.Exclude), (null, "work", SearchTypeInclude.Include)]);
	}

	private static ServiceProvider CreateSearchDefinitionsProvider() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		return services.BuildServiceProvider();
	}

	private static (SearchDefinitionsConfigModel SearchDefinitions, FilterObject Filter) CreateSavedFilter(ServiceProvider provider, params IFilterItemObject[] items) {
		var searchDefinitions = provider.GetRequiredService<SearchDefinitionsConfigModel>();
		var filter = new FilterObject();
		filter.FilterItemObjects.AddRange(items);
		searchDefinitions.FilteringConditions.Add(filter);
		return (searchDefinitions, filter);
	}

	/// <summary>
	/// 削除済みのカテゴリーを指定してタグを更新すると、カテゴリーなしとして保存され、データベースとメモリの両方で一致することを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateTag_WithDeletedCategory_FallsBackToNoCategory() {
		using var sut = await this.CreateSutAsync();
		var category = await sut.CreateTagCategoryAsync("deleted");
		var tag = await CreateTagAsync(sut, "travel");
		await sut.DeleteTagCategoryAsync(category);

		await sut.UpdateTagAsync(tag, category, "travel", null, "detail", []);

		tag.TagCategory.ShouldBe(sut.NoCategory);
		sut.NoCategory.Tags.Count(x => x == tag).ShouldBe(1);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		var saved = await db.Tags.SingleAsync();
		saved.TagCategoryId.ShouldBeNull();
		saved.Detail.ShouldBe("detail");
	}

	/// <summary>
	/// タグを削除すると、ファイルとの関連・別名も消え、子タグは残ることを検証します。
	/// </summary>
	[Fact]
	public async Task DeleteTag_RemovesRelationsAndAliasesButKeepsChildren() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		using var sut = await this.CreateSutAsync();
		var alias = new Mock<ITagAliasModel>();
		alias.SetupGet(x => x.Alias).Returns("trip");
		var parent = (await sut.CreateTagImmediatelyAsync(null, "travel", null, string.Empty, [alias.Object]))!;
		var child = await CreateTagAsync(sut, "japan");
		await sut.SetParentTagAsync(child, parent);
		await sut.AddTagAsync(CreateFiles(1), parent);

		await sut.DeleteTagAsync(parent);

		sut.Tags.ShouldBe([child]);
		child.ParentTagId.ShouldBeNull();
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.Tags.Select(x => x.TagName).ToArrayAsync()).ShouldBe(["japan"]);
		(await db.TagAliases.AnyAsync()).ShouldBeFalse();
		(await db.MediaItemTags.AnyAsync()).ShouldBeFalse();
		(await db.MediaItems.CountAsync()).ShouldBe(1);
	}

	/// <summary>
	/// 保存に失敗したタグの更新・削除・親の変更で、メモリ上の状態が変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task SaveFails_KeepsInMemoryState() {
		var factory = new SwitchableDbContextFactory(this._dbFactory);
		using var sut = new TagsManager(factory, new TagModelFactory(), this._writeCoordinator);
		await sut.InitializeAsync();
		var parent = await CreateTagAsync(sut, "travel");
		var tag = await CreateTagAsync(sut, "japan");
		var notified = 0;
		using var _ = sut.TagChanged.Subscribe(_ => notified++);
		factory.Fails = true;

		await Should.ThrowAsync<IOException>(() => sut.UpdateTagAsync(tag, sut.NoCategory, "renamed", "ruby", "detail", []));
		await Should.ThrowAsync<IOException>(() => sut.SetParentTagAsync(tag, parent));
		await Should.ThrowAsync<IOException>(() => sut.DeleteTagAsync(tag));
		await Should.ThrowAsync<IOException>(() => sut.CreateTagImmediatelyAsync(null, "new", null, string.Empty, []));

		tag.TagName.ShouldBe("japan");
		tag.Ruby.ShouldBeNull();
		tag.ParentTagId.ShouldBeNull();
		sut.Tags.ShouldBe([parent, tag]);
		sut.FindTagById(tag.TagId).ShouldBe(tag);
		notified.ShouldBe(0);
	}

	/// <summary>
	/// タグの付いたファイルを DB から削除すると、付いていたタグの使用回数だけが減り、変更が通知されることを検証します。
	/// </summary>
	[Fact]
	public async Task RemoveFilesFromDatabase_DecreasesUsageCounts() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		using var sut = await this.CreateSutAsync();
		var travel = await CreateTagAsync(sut, "travel");
		var work = await CreateTagAsync(sut, "work");
		var files = CreateFiles(1, 2, 3);
		await sut.AddTagAsync(files, travel);
		await sut.AddTagAsync([files[0], files[2]], work);
		var notified = 0;
		using var _ = sut.UsageCountChanged.Subscribe(_ => notified++);
		var filesManager = new FilesManager(
			this._dbFactory,
			new AppNotificationDispatcher(),
			this._writeCoordinator,
			new StubStringProvider(),
			Mock.Of<IFilePathService>(),
			TestTagUsageCountUpdater.Create(sut));

		(await filesManager.RemoveFromDatabaseAsync([1, 2])).ShouldBe(2);

		travel.UsageCount.Value.ShouldBe(1);
		work.UsageCount.Value.ShouldBe(1);
		notified.ShouldBe(1);
	}

	/// <summary>
	/// 検知したファイルの削除を DB に反映したときも、タグの使用回数が減ることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyDetectedDeletion_DecreasesUsageCount() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var sut = await this.CreateSutAsync();
		var travel = await CreateTagAsync(sut, "travel");
		await sut.AddTagAsync(CreateFiles(1, 2), travel);
		var config = TestConfigModelFactory.Create();
		using var registrar = new FileRegistrar(config, NullLogger<FileRegistrar>.Instance, Mock.Of<IMediaItemTypeService>(x => x.CreateMediaItemOperators() == Array.Empty<IMediaItemOperator>()));
		using var monitor = new FileChangeMonitorService(
			this._dbFactory,
			new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, config),
			NullLogger<FileChangeMonitorService>.Instance,
			new AppNotificationDispatcher(),
			registrar,
			this._writeCoordinator,
			new StubStringProvider(),
			Mock.Of<IFilePathService>(),
			TestTagUsageCountUpdater.Create(sut));

		await monitor.ApplyChangesAsync([new FileChangeItem { MediaItemId = 1, OldPath = "/media/1.jpg", ChangeType = FileChangeType.Deleted }], false);

		travel.UsageCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// SQLite の変数の上限を超える件数のファイルでも、タグをまとめて付け外しできることを検証します（#371）。
	/// </summary>
	[Fact]
	public async Task AddTagAndRemoveTag_OverSqliteVariableLimit_UpdatesAllFiles() {
		var ids = await TestMediaItems.SeedOverSqliteVariableLimitAsync(this._dbFactory);
		using var sut = await this.CreateSutAsync();
		var tag = await CreateTagAsync(sut, "travel");
		IMediaItemModel[] files = [.. ids.Select(x => new TestFileModel { Id = x })];
		await sut.AddTagAsync([new TestFileModel { Id = ids[^1] }], tag);

		await sut.AddTagAsync(files, tag);

		tag.UsageCount.Value.ShouldBe(ids.Length);
		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBe(ids);

		await sut.RemoveTagAsync(files, tag.TagId);

		tag.UsageCount.Value.ShouldBe(0);
		(await this.GetTaggedItemIdsAsync(tag.TagId)).ShouldBeEmpty();
	}

	private async Task<TagsManager> CreateSutAsync() {
		var manager = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator);
		await manager.InitializeAsync();
		return manager;
	}

	private static async Task<ITagModel> CreateTagAsync(TagsManager manager, string name) {
		return (await manager.CreateTagImmediatelyAsync(null, name, null, string.Empty, [])).ShouldNotBeNull();
	}

	private static IMediaItemModel[] CreateFiles(params long[] ids) {
		return [.. ids.Select(id => {
			var file = new Mock<IMediaItemModel>();
			file.SetupGet(x => x.Id).Returns(id);
			file.SetupGet(x => x.Tags).Returns([]);
			return file.Object;
		})];
	}

	private async Task<long[]> GetTaggedItemIdsAsync(int tagId) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItemTags.Where(x => x.TagId == tagId).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}

	/// <summary>
	/// 途中から失敗するように切り替えられるデータベースファクトリ。
	/// </summary>
	/// <param name="inner">実際のファクトリ</param>
	private sealed class SwitchableDbContextFactory(SqliteTestDbFactory inner) : IDbContextFactory<MediaDeckDbContext> {
		/// <summary>
		/// 作成に失敗させるかどうか
		/// </summary>
		public bool Fails {
			get;
			set;
		}

		/// <inheritdoc />
		public MediaDeckDbContext CreateDbContext() {
			return this.Fails ? throw new IOException("disk full") : inner.CreateDbContext();
		}

		/// <inheritdoc />
		public Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			return this.Fails ? throw new IOException("disk full") : inner.CreateDbContextAsync(cancellationToken);
		}
	}
}