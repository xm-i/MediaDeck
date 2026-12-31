using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="SearchConditionManager"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class SearchConditionManagerTests : IDisposable {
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
	/// テスト用の <see cref="SearchConditionManagerTestContext"/> を生成します。
	/// </summary>
	/// <returns>テストコンテキスト</returns>
	private SearchConditionManagerTestContext CreateSut() {
		var addSubject = new Subject<ISearchCondition>();
		var removeSubject = new Subject<ISearchCondition>();
		var updateSubject = new Subject<Action<ObservableList<ISearchCondition>>>();

		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.AddRequest).Returns(addSubject);
		dispatcherMock.Setup(x => x.RemoveRequest).Returns(removeSubject);
		dispatcherMock.Setup(x => x.UpdateRequest).Returns(updateSubject);
		dispatcherMock.Setup(x => x.RewriteRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>());
		dispatcherMock.Setup(x => x.SearchConditionChanged).Returns(new Subject<Unit>());

		var tags = new ObservableList<ITagModel>();
		var tagsManagerMock = new Mock<ITagsManager>();
		tagsManagerMock.Setup(x => x.Tags).Returns(tags);
		tagsManagerMock.Setup(x => x.FindTagById(It.IsAny<int>())).Returns<int>(id => tags.FirstOrDefault(x => x.TagId == id));

		// FolderRepositoryにSQLiteインメモリDBを渡して空のルートフォルダを返す状態にする
		var dbFactory = this.CreateSqliteDbFactory();
		var folderDispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		var folderUpdateSubject = new Subject<Action<ObservableList<ISearchCondition>>>();
		folderDispatcherMock.Setup(x => x.UpdateRequest).Returns(folderUpdateSubject);
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();
		var uiDispatcherMock = new Mock<IUiDispatcher>();
		uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
		var folderRepo = new FolderRepository(dbFactory, folderDispatcherMock.Object, tabState, uiDispatcherMock.Object);
		folderRepo.RootFolder.Value = new FolderObject(null, "", []);

		var sources = new SearchSuggestionTestSources(dbFactory, tagsManagerMock.Object, tabState, uiDispatcherMock.Object);
		var addressRepo = new AddressRepository(dbFactory, folderDispatcherMock.Object, tabState, uiDispatcherMock.Object, new StubStringProvider());
		var manager = new SearchConditionManager(dispatcherMock.Object, tagsManagerMock.Object, folderRepo, sources.AlbumRepository, sources.RecentConditions, tabState, addressRepository: addressRepo);
		return new SearchConditionManagerTestContext(manager, folderRepo, addressRepo, sources, tags, addSubject, removeSubject, updateSubject, folderUpdateSubject);
	}

	/// <summary>
	///     AddRequestで検索条件が追加されることを確認します。
	/// </summary>
	[Fact]
	public void AddRequest_AddsSearchCondition() {
		using var context = this.CreateSut();

		var condition = new WordSearchCondition { Word = "test" };
		context.AddSubject.OnNext(condition);

		context.Manager.SearchConditions.ShouldContain(condition);
	}

	/// <summary>
	///     RemoveRequestで検索条件が削除されることを確認します。
	/// </summary>
	[Fact]
	public void RemoveRequest_RemovesSearchCondition() {
		using var context = this.CreateSut();

		var condition = new WordSearchCondition { Word = "test" };
		context.AddSubject.OnNext(condition);
		context.RemoveSubject.OnNext(condition);

		context.Manager.SearchConditions.ShouldNotContain(condition);
	}

	/// <summary>
	///     UpdateRequestでリストを操作できることを確認します。
	/// </summary>
	[Fact]
	public void UpdateRequest_ModifiesSearchConditions() {
		using var context = this.CreateSut();

		var condition = new WordSearchCondition { Word = "injected" };
		context.UpdateSubject.OnNext(list => list.Add(condition));

		context.Manager.SearchConditions.ShouldContain(condition);
	}

	/// <summary>
	///     SearchConditionCandidatesにPropertySearchConditionのサジェストが含まれることを確認します。
	/// </summary>
	[Fact]
	public void Candidates_ContainPropertySearchConditions() {
		using var context = this.CreateSut();

		context.Manager.SearchConditionCandidates.OfType<PropertySearchCondition>().ShouldNotBeEmpty();
	}

	/// <summary>
	///     SearchConditionCandidatesにMetadataSearchConditionのサジェストが1件含まれることを確認します。
	/// </summary>
	[Fact]
	public void Candidates_ContainMetadataSearchConditionStub() {
		using var context = this.CreateSut();

		context.Manager.SearchConditionCandidates.OfType<MetadataSearchCondition>().Count().ShouldBe(1);
	}

	/// <summary>
	///     フォルダの候補を選んだとき、サブフォルダのファイルも検索対象になることを確認します（#377）。
	/// </summary>
	[Fact]
	public void Candidates_FolderIncludesSubDirectories() {
		using var context = this.CreateSut();

		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new("/photos/travel", 8)]);

		var candidates = context.Manager.SearchConditionCandidates.OfType<FolderSearchCondition>().ToArray();
		candidates.ShouldNotBeEmpty();
		candidates.ShouldAllBe(x => x.IncludeSubDirectories);
	}

	/// <summary>
	///     タグ追加時に候補が更新され、さらにタグ内容編集後も最新のDisplayText・サジェスト判定に追従することを確認します。
	/// </summary>
	[Fact]
	public void Candidates_ReflectAddedAndEditedTag() {
		using var context = this.CreateSut();
		using var tag = new MediaDeck.Core.Models.Tags.TagModel {
			TagId = 42,
			TagName = string.Empty
		};

		// 新規タグ追加（空名）
		context.Tags.Add(tag);
		var tagCandidate = context.Manager.SearchConditionCandidates
			.OfType<TagSearchCondition>()
			.FirstOrDefault(x => x.TagId == 42);
		tagCandidate.ShouldNotBeNull();
		tagCandidate.DisplayText.ShouldBe("TagName=");

		// 編集後（タグ名と別名を更新）
		tag.TagName = "風景";
		tag.Ruby = "ふうけい";
		using var alias = new MediaDeck.Core.Models.Tags.TagAliasModel {
			Alias = "絶景",
			Ruby = "ぜっけい"
		};
		tag.TagAliases = [alias];

		tagCandidate.IsMatchForSuggest("fuukei").ShouldBeTrue();
		tagCandidate.DisplayText.ShouldBe("TagName=風景");

		tagCandidate.IsMatchForSuggest("zekkei").ShouldBeTrue();
		tagCandidate.DisplayText.ShouldBe("TagName=風景 (絶景)");

		// 再度タグ名一致に戻ると代表テキストが解除される
		tagCandidate.IsMatchForSuggest("風景").ShouldBeTrue();
		tagCandidate.DisplayText.ShouldBe("TagName=風景");

		// タグ削除で候補からも除去される
		context.Tags.Remove(tag);
		context.Manager.SearchConditionCandidates.OfType<TagSearchCondition>().ShouldNotContain(x => x.TagId == 42);
	}

	/// <summary>
	///     フォルダとアルバムの候補に、配下を含むファイル数が付くことと、スマートアルバムは候補に出ないことを確認します。
	/// </summary>
	[Fact]
	public void GetSuggestions_ReturnsFoldersAndAlbumsWithCounts() {
		using var context = this.CreateSut();
		var folderPath = Path.Combine("photos", "travel");
		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new(folderPath, 1234)]);
		var rootAlbum = new AlbumObject(null, "", [new("Travel", 2), new("Travel/2026", 3), new("Travel smart", 0)]);
		rootAlbum.MarkSmartAlbums(new HashSet<string> { "Travel smart" });
		context.Sources.AlbumRepository.RootAlbum.Value = rootAlbum;

		var suggestions = context.Manager.GetSuggestions("travel", new StubStringProvider());

		suggestions.Select(x => x.Condition.DisplayText).ShouldBe([
			"Album=Travel&IncludeSubAlbums",
			$"Folder={folderPath}&IncludeSubFolders",
			"Album=Travel/2026&IncludeSubAlbums",
		]);
		suggestions.Select(x => x.Count).ShouldBe([5, 1234, 3]);
	}

	/// <summary>
	///     ファイル数だけが変わったときは候補の一覧を変えず、件数は最新になることを確認します。
	/// </summary>
	[Fact]
	public void Candidates_AreKeptWhenOnlyCountsChanged() {
		using var context = this.CreateSut();
		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new("photos", 1)]);
		var changed = 0;
		using var subscription = context.Manager.SearchConditionCandidates.ObserveChanged().Subscribe(_ => changed++);

		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new("photos", 2)]);

		changed.ShouldBe(0);
		context.Manager.GetSuggestions("photos", new StubStringProvider()).ShouldHaveSingleItem().Count.ShouldBe(2);
	}

	/// <summary>
	///     使っている候補をもう一度出すときは、ほかの行にも追加できるよう別のインスタンスになることを確認します。
	/// </summary>
	[Fact]
	public void GetSuggestions_CopiesConditionAlreadyInUse() {
		using var context = this.CreateSut();
		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new("photos", 1)]);
		var stringProvider = new StubStringProvider();
		var first = context.Manager.GetSuggestions("photos", stringProvider).ShouldHaveSingleItem().Condition;
		context.Manager.GetSuggestions("photos", stringProvider).ShouldHaveSingleItem().Condition.ShouldBeSameAs(first);

		context.Manager.SearchConditions.Add(first);

		var second = context.Manager.GetSuggestions("photos", stringProvider).ShouldHaveSingleItem().Condition;
		second.ShouldNotBeSameAs(first);
		second.GetIdentity().ShouldBe(first.GetIdentity());
	}

	/// <summary>
	///     最近使った条件を新しい順に上限まで返し、行に既にある条件と、なくなったフォルダは除くことを確認します。
	/// </summary>
	[Fact]
	public void GetRecentSuggestions_ReturnsAvailableConditionsNewestFirst() {
		using var context = this.CreateSut();
		context.FolderRepository.RootFolder.Value = new FolderObject(null, "", [new("photos", 1)]);
		for (var i = 0; i <= SearchConditionManager.MaxRecentSuggestions; i++) {
			context.Manager.RecordRecentCondition(new WordSearchCondition { Word = $"word{i}" });
		}
		context.Manager.RecordRecentCondition(new FolderSearchCondition { FolderPath = "removed", IncludeSubDirectories = true });
		context.Manager.RecordRecentCondition(new FolderSearchCondition { FolderPath = "photos", IncludeSubDirectories = true });
		context.Manager.RecordRecentCondition(new WordSearchCondition { Word = "applied" });

		var suggestions = context.Manager.GetRecentSuggestions([new WordSearchCondition { Word = "applied" }]);

		suggestions.Count.ShouldBe(SearchConditionManager.MaxRecentSuggestions);
		suggestions.ShouldAllBe(x => x.IsRecent && x.Count == null);
		suggestions.Take(3).Select(x => x.Condition.DisplayText).ShouldBe(["Folder=photos&IncludeSubFolders", "Word=word8", "Word=word7"]);
	}

	/// <summary>
	///     場所（住所）リポジトリのノードがファイル件数付きでサジェスト候補に出ることを確認します。
	/// </summary>
	[Fact]
	public void GetSuggestions_IncludesAddressCandidatesWithCounts() {
		using var context = this.CreateSut();
		var rootAddress = new Address();
		var jpAddress = new Address { Parent = rootAddress, Type = "country", Name = "Japan" };
		var tokyoAddress = new Address { Parent = jpAddress, Type = "region", Name = "Tokyo" };
		var tokyoNode = new AddressObject(null, "country:Japan/region:Tokyo", tokyoAddress, "Tokyo", 7, []);
		var jpNode = new AddressObject(null, "country:Japan", jpAddress, "Japan", 7, [tokyoNode]);
		context.AddressRepository.RootAddress.Value = new AddressObject(null, "", rootAddress, "", 7, [jpNode]);

		var suggestions = context.Manager.GetSuggestions("Tokyo", new StubStringProvider());

		var hit = suggestions.ShouldHaveSingleItem();
		hit.Condition.ShouldBeOfType<AddressSearchCondition>().Address.Name.ShouldBe("Tokyo");
		hit.Count.ShouldBe(7);
	}

	private sealed class SearchConditionManagerTestContext(
		SearchConditionManager manager,
		FolderRepository folderRepository,
		AddressRepository addressRepository,
		SearchSuggestionTestSources sources,
		ObservableList<ITagModel> tags,
		Subject<ISearchCondition> addSubject,
		Subject<ISearchCondition> removeSubject,
		Subject<Action<ObservableList<ISearchCondition>>> updateSubject,
		Subject<Action<ObservableList<ISearchCondition>>> folderUpdateSubject) : IDisposable {
		public SearchConditionManager Manager {
			get;
		} = manager;

		public ObservableList<ITagModel> Tags {
			get;
		} = tags;

		public Subject<ISearchCondition> AddSubject {
			get;
		} = addSubject;

		public Subject<ISearchCondition> RemoveSubject {
			get;
		} = removeSubject;

		public Subject<Action<ObservableList<ISearchCondition>>> UpdateSubject {
			get;
		} = updateSubject;

		public FolderRepository FolderRepository {
			get;
		} = folderRepository;

		public AddressRepository AddressRepository {
			get;
		} = addressRepository;

		public SearchSuggestionTestSources Sources {
			get;
		} = sources;

		private Subject<Action<ObservableList<ISearchCondition>>> FolderUpdateSubject {
			get;
		} = folderUpdateSubject;

		public void Dispose() {
			this.Manager.Dispose();
			this.Sources.Dispose();
			this.AddressRepository.Dispose();
			this.FolderRepository.Dispose();
			this.AddSubject.Dispose();
			this.RemoveSubject.Dispose();
			this.UpdateSubject.Dispose();
			this.FolderUpdateSubject.Dispose();
		}
	}
}