using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// フィルター・ソート・グループ・検索条件の選択状態について、
/// 検索の再実行の通知が過不足なく出ることと、破棄したあとに外側の状態が変わっても反応しないことを検証するテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class SearchStateSubscriptionTests : IDisposable {
	private readonly ServiceProvider _serviceProvider;
	private readonly SearchDefinitionsConfigModel _definitions;
	private readonly TabStateModel _tabState;
	private readonly SearchConditionNotificationDispatcher _dispatcher = new();
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CompositeDisposable _disposables = [];

	/// <summary>
	/// 検索の定義とタブの状態を用意します。
	/// </summary>
	public SearchStateSubscriptionTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		this._serviceProvider = services.BuildServiceProvider();
		this._definitions = this._serviceProvider.GetRequiredService<SearchDefinitionsConfigModel>();
		this._tabState = this._serviceProvider.GetRequiredService<TabStateModel>();
	}

	/// <inheritdoc />
	public void Dispose() {
		this._disposables.Dispose();
		this._dispatcher.Dispose();
		this._serviceProvider.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 選択中のフィルターの中身を変えたときだけ検索の再実行が通知されることを検証します。
	/// </summary>
	[Fact]
	public void Filter_NotifiesOnlyWhenSelectedConditionIsEdited() {
		var selected = this._definitions.AddFilteringCondition();
		var other = this._definitions.AddFilteringCondition();
		using var sut = this.CreateFilterSelector();
		sut.CurrentFilteringConditions.Value = [sut.FilteringConditions[0]];
		var count = this.CountFilterChanged();

		other.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });
		count().ShouldBe(0);

		selected.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });
		count().ShouldBe(1);
	}

	/// <summary>
	/// 選択を外したフィルターの購読が残らず、あとから編集しても通知されないことを検証します。
	/// </summary>
	[Fact]
	public void Filter_DeselectedCondition_NoLongerNotifies() {
		var filter = this._definitions.AddFilteringCondition();
		using var sut = this.CreateFilterSelector();
		sut.CurrentFilteringConditions.Value = [sut.FilteringConditions[0]];
		sut.CurrentFilteringConditions.Value = [];
		var count = this.CountFilterChanged();

		filter.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });

		count().ShouldBe(0);
		this._tabState.SearchState.CurrentFilteringConditions.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// タブの状態に、すでに削除されたフィルターの ID が残っていても、残っているフィルターだけが選択されることを検証します。
	/// </summary>
	[Fact]
	public void Filter_RestoresOnlyExistingConditionsFromTabState() {
		this._definitions.AddFilteringCondition();
		var existing = this._definitions.AddFilteringCondition();
		this._tabState.SearchState.CurrentFilteringConditions.Value = [Guid.NewGuid(), existing.Id];

		using var sut = this.CreateFilterSelector();

		sut.CurrentFilteringConditions.Value.Select(x => x.FilterObject).ShouldBe([existing]);
		this._tabState.SearchState.CurrentFilteringConditions.Value.ShouldBe([existing.Id]);
	}

	/// <summary>
	/// 定義の一覧が全消去されたときに、選択もなくなって再実行が 1 回だけ通知されることを検証します。
	/// </summary>
	[Fact]
	public void Filter_ClearedDefinitions_ClearSelectionAndNotifyOnce() {
		this._definitions.AddFilteringCondition();
		using var sut = this.CreateFilterSelector();
		sut.CurrentFilteringConditions.Value = [sut.FilteringConditions[0]];
		var count = this.CountFilterChanged();

		this._definitions.FilteringConditions.Clear();

		sut.FilteringConditions.ShouldBeEmpty();
		sut.CurrentFilteringConditions.Value.ShouldBeEmpty();
		this._tabState.SearchState.CurrentFilteringConditions.Value.ShouldBeEmpty();
		count().ShouldBe(1);
	}

	/// <summary>
	/// フィルターの選択を破棄したあとは、定義の追加・編集・削除に反応せず、タブの状態も書き換えないことを検証します。
	/// </summary>
	[Fact]
	public void Filter_AfterDispose_IgnoresDefinitionChanges() {
		var filter = this._definitions.AddFilteringCondition();
		var sut = this.CreateFilterSelector();
		sut.CurrentFilteringConditions.Value = [sut.FilteringConditions[0]];
		sut.Dispose();
		var count = this.CountFilterChanged();

		filter.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = true });
		this._definitions.AddFilteringCondition();
		this._definitions.RemoveFilteringCondition(filter);

		sut.FilteringConditions.ShouldBeEmpty();
		this._tabState.SearchState.CurrentFilteringConditions.Value.ShouldBe([filter.Id]);
		count().ShouldBe(0);
	}

	/// <summary>
	/// ソート条件を切り替えたあとは、新しい条件の編集だけが通知されることを検証します。
	/// </summary>
	[Fact]
	public void Sort_AfterSwitching_NotifiesOnlyForCurrentCondition() {
		var previous = this._definitions.AddSortCondition();
		previous.DisplayName.Value = "previous";
		var current = this._definitions.AddSortCondition();
		current.DisplayName.Value = "current";
		using var sut = new SortSelector(this._tabState, this._definitions, this._dispatcher);
		sut.CurrentSortCondition.Value = previous;
		sut.CurrentSortCondition.Value = current;
		var count = this.CountSortChanged();

		previous.SortItemObjects.Add(new SortItemObject { SortItemKey = SortItemKey.Rate });
		count().ShouldBe(0);

		current.SortItemObjects.Add(new SortItemObject { SortItemKey = SortItemKey.Rate });
		count().ShouldBe(1);
		this._tabState.SearchState.CurrentSortCondition.Value.ShouldBe(current.Id);
	}

	/// <summary>
	/// 名前と中身が同じソート条件が複数あっても、選び直した条件に切り替わることを検証します。
	/// 追加した直後のソート条件は名前も中身も空なので、2 つ続けて追加するとこの状態になる。
	/// </summary>
	[Fact]
	public void Sort_SwitchingBetweenIdenticalConditions_SelectsTheNewOne() {
		var previous = this._definitions.AddSortCondition();
		var current = this._definitions.AddSortCondition();
		using var sut = new SortSelector(this._tabState, this._definitions, this._dispatcher);
		sut.CurrentSortCondition.Value = previous;

		sut.CurrentSortCondition.Value = current;

		sut.CurrentSortCondition.Value.ShouldBeSameAs(current);
		this._tabState.SearchState.CurrentSortCondition.Value.ShouldBe(current.Id);
	}

	/// <summary>
	/// 並びの向きの変更で再実行が 1 回だけ通知され、同じ向きを入れ直しても通知されないことを検証します。
	/// </summary>
	[Fact]
	public void Sort_Direction_NotifiesOncePerChange() {
		using var sut = new SortSelector(this._tabState, this._definitions, this._dispatcher);
		var count = this.CountSortChanged();

		sut.Direction.Value = ListSortDirection.Descending;
		sut.Direction.Value = ListSortDirection.Descending;

		count().ShouldBe(1);
	}

	/// <summary>
	/// ソートの選択を破棄したあとは、タブの状態の変更にも再読み込みにも反応しないことを検証します。
	/// </summary>
	[Fact]
	public void Sort_AfterDispose_IgnoresStateChangesAndReload() {
		var sort = this._definitions.AddSortCondition();
		var sut = new SortSelector(this._tabState, this._definitions, this._dispatcher);
		sut.Dispose();
		var seed = sut.RandomSeed;
		var count = this.CountSortChanged();

		this._tabState.SearchState.CurrentSortCondition.Value = sort.Id;
		this._tabState.SearchState.SortDirection.Value = ListSortDirection.Descending;
		this._dispatcher.ReloadRequested.OnNext(Unit.Default);

		count().ShouldBe(0);
		sut.RandomSeed.ShouldBe(seed);
	}

	/// <summary>
	/// グループ分けの選択を破棄したあとは、タブの状態の変更に反応しないことを検証します。
	/// </summary>
	[Fact]
	public void Group_AfterDispose_IgnoresStateChanges() {
		var sut = new GroupSelector(this._tabState, this._definitions, this._dispatcher);
		var count = 0;
		using var _ = this._dispatcher.GroupChanged.Subscribe(_ => count++);
		sut.CurrentGroupKey.Value = GroupKey.Rate;
		count.ShouldBe(1);
		sut.Dispose();

		this._tabState.SearchState.GroupKey.Value = GroupKey.Folder;
		this._tabState.SearchState.GroupDirection.Value = ListSortDirection.Descending;

		count.ShouldBe(1);
	}

	/// <summary>
	/// フォルダグループの中身の表示設定が、作った時点では通知されず、変更したときと破棄前だけ通知されることを検証します。
	/// </summary>
	[Fact]
	public void FolderGroupContents_NotifiesOnlyOnChangeBeforeDispose() {
		var count = this.CountFilterChanged();
		var sut = new FolderGroupContentsSelector(this._tabState, this._dispatcher);
		count().ShouldBe(0);

		this._tabState.SearchState.ShowFolderGroupContents.Value = !this._tabState.SearchState.ShowFolderGroupContents.Value;
		count().ShouldBe(1);

		sut.Dispose();
		this._tabState.SearchState.ShowFolderGroupContents.Value = !this._tabState.SearchState.ShowFolderGroupContents.Value;
		count().ShouldBe(1);
	}

	/// <summary>
	/// 利用者の操作による条件の変更と、戻る・進むなどによる書き換えが、別の通知として区別されることを検証します。
	/// </summary>
	[Fact]
	public void SearchCondition_DistinguishesCommittedAndRewritten() {
		using var folderRepository = this.CreateFolderRepository();
		using var sources = this.CreateSuggestionSources();
		using var sut = this.CreateSearchConditionManager(folderRepository, sources);
		var committed = 0;
		var rewritten = 0;
		using var d1 = sut.Committed.Subscribe(_ => committed++);
		using var d2 = sut.Rewritten.Subscribe(_ => rewritten++);

		this._dispatcher.AddRequest.OnNext(Word("cat"));
		(committed, rewritten).ShouldBe((1, 0));

		this._dispatcher.RewriteRequest.OnNext(list => list.Clear());
		(committed, rewritten).ShouldBe((1, 1));
		this._tabState.SearchState.SearchCondition.ShouldBeEmpty();
	}

	/// <summary>
	/// OR で区切った行の条件を消して行が空になったら、区切りも消えてタブの状態へ反映されることを検証します。
	/// </summary>
	[Fact]
	public void SearchCondition_RemovingLastConditionOfRow_RemovesSeparator() {
		var cat = Word("cat");
		var dog = Word("dog");
		this._tabState.SearchState.SearchCondition.AddRange([cat, new OrSeparatorSearchCondition(), dog]);
		using var folderRepository = this.CreateFolderRepository();
		using var sources = this.CreateSuggestionSources();
		using var sut = this.CreateSearchConditionManager(folderRepository, sources);
		sut.SearchConditions.Count.ShouldBe(3);

		this._dispatcher.RemoveRequest.OnNext(dog);

		sut.SearchConditions.ShouldBe([cat]);
		this._tabState.SearchState.SearchCondition.ShouldBe([cat]);
	}

	/// <summary>
	/// 検索条件の管理を破棄したあとは、通知を受けても条件やタブの状態が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SearchCondition_AfterDispose_IgnoresRequests() {
		var cat = Word("cat");
		this._tabState.SearchState.SearchCondition.Add(cat);
		using var folderRepository = this.CreateFolderRepository();
		using var sources = this.CreateSuggestionSources();
		var sut = this.CreateSearchConditionManager(folderRepository, sources);
		sut.Dispose();

		this._dispatcher.AddRequest.OnNext(Word("dog"));
		this._dispatcher.RemoveRequest.OnNext(cat);
		this._dispatcher.RewriteRequest.OnNext(list => list.Clear());

		sut.SearchConditions.ShouldBe([cat]);
		this._tabState.SearchState.SearchCondition.ShouldBe([cat]);
	}

	private FilterSelector CreateFilterSelector() {
		return new FilterSelector(this._tabState, this._definitions, this._dispatcher);
	}

	private static ITagsManager CreateTagsManager() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());
		return tagsManager.Object;
	}

	/// <summary>
	/// 候補の取得元を作ります。購読が残ると xUnit がテストの終了を待ち続けるため、テストメソッドの中で破棄してください。
	/// </summary>
	/// <returns>候補の取得元</returns>
	private SearchSuggestionTestSources CreateSuggestionSources() {
		return new SearchSuggestionTestSources(this._dbFactory, CreateTagsManager(), this._tabState);
	}

	private SearchConditionManager CreateSearchConditionManager(FolderRepository folderRepository, SearchSuggestionTestSources sources) {
		return new SearchConditionManager(this._dispatcher, CreateTagsManager(), folderRepository, sources.AlbumRepository, sources.RecentConditions, this._tabState);
	}

	/// <summary>
	/// 空のフォルダツリーを持つリポジトリを作ります。
	/// 非同期の購読を持つため、テストメソッドの中で破棄しないと xUnit が購読の終わりを待ち続ける。
	/// </summary>
	/// <returns>フォルダのリポジトリ</returns>
	private FolderRepository CreateFolderRepository() {
		var repository = new FolderRepository(this._dbFactory, this._dispatcher, this._tabState, Mock.Of<IUiDispatcher>());
		repository.RootFolder.Value = new FolderObject(null, string.Empty, []);
		return repository;
	}

	private Func<int> CountFilterChanged() {
		var count = 0;
		this._dispatcher.FilterChanged.Subscribe(_ => count++).AddTo(this._disposables);
		return () => count;
	}

	private Func<int> CountSortChanged() {
		var count = 0;
		this._dispatcher.SortChanged.Subscribe(_ => count++).AddTo(this._disposables);
		return () => count;
	}

	private static WordSearchCondition Word(string word) {
		return new WordSearchCondition { Word = word };
	}
}