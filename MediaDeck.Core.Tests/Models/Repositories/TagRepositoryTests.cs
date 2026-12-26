using System.Runtime.CompilerServices;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// サイドバーの「タグ」タブ（<see cref="TagRepository"/> / <see cref="TagRepositoryViewModel"/>）のテスト。
/// </summary>
public sealed class TagRepositoryTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;
	private readonly ITagsManager _tagsManager = new Mock<ITagsManager>().Object;

	/// <summary>
	/// <see cref="TagRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagRepositoryTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	private TagSearchCondition Tag(int tagId) {
		return new TagSearchCondition(this._tagsManager) { TagId = tagId };
	}

	/// <summary>
	/// 普通のクリックでは、ほかのタグ条件を外してこのタグだけにし、タグ以外の条件は残すことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithoutCtrl_ReplacesOtherTagConditions() {
		var word = new WordSearchCondition { Word = "cat" };
		var conditions = new ObservableList<ISearchCondition> { word, this.Tag(1), this.Tag(2) };

		TagRepository.ApplyTagSelection(conditions, 3, addWithAnd: false, () => this.Tag(3));

		conditions.Count.ShouldBe(2);
		conditions.ShouldContain(word);
		conditions.OfType<TagSearchCondition>().Single().TagId.ShouldBe(3);
	}

	/// <summary>
	/// 普通のクリックで、既に条件にあるタグを選んだときは、そのタグだけを残すことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithoutCtrl_KeepsSameTagOnly() {
		var same = this.Tag(2);
		var conditions = new ObservableList<ISearchCondition> { this.Tag(1), same };

		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: false, () => this.Tag(2));

		conditions.Count.ShouldBe(1);
		conditions[0].ShouldBeSameAs(same);
	}

	/// <summary>
	/// Ctrl+クリックでは今のタグ条件を残して AND で追加し、同じタグは二重に追加しないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithCtrl_AddsWithoutDuplicates() {
		var conditions = new ObservableList<ISearchCondition> { this.Tag(1) };

		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: true, () => this.Tag(2));
		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: true, () => this.Tag(2));

		conditions.OfType<TagSearchCondition>().Select(x => x.TagId).ShouldBe([1, 2]);
	}

	/// <summary>
	/// 行指定（2 行目・新規 OR 行・全行）でタグを適用したとき、他行を壊さず期待通りに追加・置換されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithTarget_AppliesToSpecifiedRows() {
		var conditions = new ObservableList<ISearchCondition> {
			this.Tag(1),
			new OrSeparatorSearchCondition(),
			this.Tag(2),
		};

		// 2 行目だけを置換する（1 行目はそのまま）
		TagRepository.ApplyTagSelection(conditions, 3, addWithAnd: false, () => this.Tag(3), SearchConditionRowTarget.ForRow(1));
		var rows = SearchConditionRows.Split(conditions);
		rows[0].OfType<TagSearchCondition>().Select(x => x.TagId).ShouldBe([1]);
		rows[1].OfType<TagSearchCondition>().Select(x => x.TagId).ShouldBe([3]);

		// 新しい OR 行に追加する
		TagRepository.ApplyTagSelection(conditions, 4, addWithAnd: false, () => this.Tag(4), SearchConditionRowTarget.ForNewRow());
		SearchConditionRows.GetRowCount(conditions).ShouldBe(3);
		SearchConditionRows.Split(conditions)[2].OfType<TagSearchCondition>().Select(x => x.TagId).ShouldBe([4]);

		// すべての行へ AND で追加（行ごとに別インスタンス）
		TagRepository.ApplyTagSelection(conditions, 5, addWithAnd: true, () => this.Tag(5), SearchConditionRowTarget.ForAllRows());
		var allRows = SearchConditionRows.Split(conditions);
		allRows.Count.ShouldBe(3);
		var t0 = allRows[0].OfType<TagSearchCondition>().Single(x => x.TagId == 5);
		var t1 = allRows[1].OfType<TagSearchCondition>().Single(x => x.TagId == 5);
		var t2 = allRows[2].OfType<TagSearchCondition>().Single(x => x.TagId == 5);
		ReferenceEquals(t0, t1).ShouldBeFalse();
		ReferenceEquals(t1, t2).ShouldBeFalse();
	}

	/// <summary>
	/// カテゴリ名順（未分類は最後）、カテゴリ内は使用数の多い順・名前順に並び、絞り込みが効くことを検証します。
	/// </summary>
	[Fact]
	public void BuildGroups_OrdersCategoriesAndTagsAndFilters() {
		var people = CreateCategory(1, "People");
		var animals = CreateCategory(2, "Animals");
		var none = CreateCategory(null, "");
		var tags = new[] {
			CreateTag(1, "Bob", people, 3),
			CreateTag(2, "Alice", people, 3),
			CreateTag(3, "Carol", people, 10),
			CreateTag(4, "Cat", animals, 1),
			CreateTag(5, "Misc", none, 0)
		};
		static string Name(ITagCategoryModel? c) {
			return string.IsNullOrEmpty(c?.TagCategoryName) ? "(none)" : c.TagCategoryName;
		}

		var groups = TagRepositoryViewModel.BuildGroups(tags, "", Name);

		groups.Select(g => g.CategoryName).ShouldBe(["Animals", "People", "(none)"]);
		groups[1].CategoryId.ShouldBe(1);
		groups[2].CategoryId.ShouldBeNull();
		groups[1].Tags.Select(t => t.TagName).ShouldBe(["Carol", "Alice", "Bob"]);
		groups[1].Tags[0].UsageCount.ShouldBe(10);

		var filtered = TagRepositoryViewModel.BuildGroups(tags, " ca ", Name);
		filtered.Select(g => g.CategoryName).ShouldBe(["Animals", "People"]);
		filtered.SelectMany(g => g.Tags).Select(t => t.TagName).ShouldBe(["Cat", "Carol"]);
	}

	/// <summary>
	/// 名前順ソート時に <see cref="ITagModel.Ruby"/> があるタグは読み仮名を優先し、無いまたは空白のみのタグは <see cref="ITagModel.TagName"/> で並び、同じ読み仮名同士はタグ名・ID で決定的に並ぶことを検証します。
	/// </summary>
	[Fact]
	public void BuildGroups_NameSort_PrioritizesRubyWithDeterministicTieBreakers() {
		var people = CreateCategory(1, "People");
		var tags = new[] {
			CreateTag(10, "漢字B", people, 5, ruby: "あ"),
			CreateTag(5, "漢字A", people, 1, ruby: "あ"),
			CreateTag(2, "みかん", people, 10, ruby: "   "),
			CreateTag(3, "林檎", people, 2, ruby: "い"),
			CreateTag(4, "うさぎ", people, 8, ruby: null),
		};

		var groups = TagRepositoryViewModel.BuildGroups(tags, "", c => c?.TagCategoryName ?? "(none)", TagRepositorySortOrder.Name);

		groups.ShouldHaveSingleItem();
		groups[0].Tags.Select(t => t.TagName).ShouldBe(["漢字A", "漢字B", "林檎", "うさぎ", "みかん"]);
	}

	/// <summary>
	/// 使用数順ソートで同数のタグが並ぶ際のタイブレーカーにも <see cref="ITagModel.Ruby"/> 優先が効くことを検証します。
	/// </summary>
	[Fact]
	public void BuildGroups_CountSort_UsesRubyPriorityAsTieBreaker() {
		var people = CreateCategory(1, "People");
		var tags = new[] {
			CreateTag(1, "山", people, 5, ruby: "やま"),
			CreateTag(2, "桜", people, 5, ruby: "さくら"),
			CreateTag(3, "川", people, 10, ruby: "かわ"),
		};

		var groups = TagRepositoryViewModel.BuildGroups(tags, "", c => c?.TagCategoryName ?? "(none)", TagRepositorySortOrder.Count);

		groups.ShouldHaveSingleItem();
		groups[0].Tags.Select(t => t.TagName).ShouldBe(["川", "桜", "山"]);
	}

	/// <summary>
	/// グループ化しないフラット一覧（<see cref="TagRepositoryViewModel.BuildFlatItems"/>）で、カテゴリをまたいで使用数順・名前順（Ruby 優先）・絞り込みが効くことを検証します。
	/// </summary>
	[Fact]
	public void BuildFlatItems_OrdersAcrossCategoriesAndFilters() {
		var people = CreateCategory(1, "People");
		var animals = CreateCategory(2, "Animals");
		var tags = new[] {
			CreateTag(1, "桜", people, 3, ruby: "さくら"),
			CreateTag(2, "猫", animals, 10, ruby: "ねこ"),
			CreateTag(3, "犬", animals, 5, ruby: "いぬ"),
		};

		var byCount = TagRepositoryViewModel.BuildFlatItems(tags, "", TagRepositorySortOrder.Count);
		byCount.Select(t => t.TagName).ShouldBe(["猫", "犬", "桜"]);

		var byName = TagRepositoryViewModel.BuildFlatItems(tags, "", TagRepositorySortOrder.Name);
		byName.Select(t => t.TagName).ShouldBe(["犬", "桜", "猫"]);

		var filtered = TagRepositoryViewModel.BuildFlatItems(tags, "さくら", TagRepositorySortOrder.Count);
		filtered.Select(t => t.TagName).ShouldBe(["桜"]);
	}

	/// <summary>
	/// グループ数・カテゴリ名・タグ構成・並び順が一致するときだけ <see cref="TagRepositoryViewModel.TryUpdateUsageCountsInPlace"/> が <c>true</c> を返し、既存アイテムの <see cref="TagRepositoryItem.UsageCount"/> をインプレース更新することを検証します。
	/// </summary>
	[Fact]
	public void TryUpdateUsageCountsInPlace_UpdatesCountsOnlyWhenStructureMatches() {
		var category = CreateCategory(1, "People");
		var tagA = CreateTag(1, "Alice", category, 3);
		var tagB = CreateTag(2, "Bob", category, 1);
		var tagAOther = CreateTag(1, "Alice", category, 3);

		var itemA = new TagRepositoryItem(tagA, "Alice", 3);
		var itemB = new TagRepositoryItem(tagB, "Bob", 1);
		var baseGroups = new[] {
			new TagRepositoryGroup("People", [itemA, itemB], 1)
		};
		var notifiedProperties = new List<string?>();
		itemA.PropertyChanged += (_, e) => notifiedProperties.Add(e.PropertyName);

		TagRepositoryViewModel.TryUpdateUsageCountsInPlace([], []).ShouldBeTrue();

		// 同一構成・同一使用数では true を返すが PropertyChanged は発火しない
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			], 1)
		]).ShouldBeTrue();
		notifiedProperties.ShouldBeEmpty();

		// 構成不一致のケースでは false を返し、既存の UsageCount を書き換えない
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, []).ShouldBeFalse();
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("Other", [
				new TagRepositoryItem(tagA, "Alice", 9),
				new TagRepositoryItem(tagB, "Bob", 1)
			], 1)
		]).ShouldBeFalse();
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 9)
			], 1)
		]).ShouldBeFalse();
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice2", 9),
				new TagRepositoryItem(tagB, "Bob", 1)
			], 1)
		]).ShouldBeFalse();
		// 並び順違い
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagB, "Bob", 1),
				new TagRepositoryItem(tagA, "Alice", 9)
			], 1)
		]).ShouldBeFalse();
		// 別 ITagModel インスタンス
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagAOther, "Alice", 9),
				new TagRepositoryItem(tagB, "Bob", 1)
			], 1)
		]).ShouldBeFalse();
		itemA.UsageCount.ShouldBe(3);
		notifiedProperties.ShouldBeEmpty();

		// 同一構成で使用数のみ変化したときはインプレース更新し PropertyChanged を発火する
		TagRepositoryViewModel.TryUpdateUsageCountsInPlace(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 4),
				new TagRepositoryItem(tagB, "Bob", 1)
			], 1)
		]).ShouldBeTrue();
		itemA.UsageCount.ShouldBe(4);
		itemB.UsageCount.ShouldBe(1);
		notifiedProperties.ShouldBe([nameof(TagRepositoryItem.UsageCount)]);
	}

	/// <summary>
	/// フラット一覧の <see cref="TagRepositoryViewModel.TryUpdateFlatUsageCountsInPlace"/> が構成一致時のみインプレース更新することを検証します。
	/// </summary>
	[Fact]
	public void TryUpdateFlatUsageCountsInPlace_UpdatesCountsOnlyWhenStructureMatches() {
		var category = CreateCategory(1, "People");
		var tagA = CreateTag(1, "Alice", category, 3);
		var tagB = CreateTag(2, "Bob", category, 1);

		var itemA = new TagRepositoryItem(tagA, "Alice", 3);
		var itemB = new TagRepositoryItem(tagB, "Bob", 1);
		var baseItems = new[] { itemA, itemB };
		var notifiedProperties = new List<string?>();
		itemA.PropertyChanged += (_, e) => notifiedProperties.Add(e.PropertyName);

		TagRepositoryViewModel.TryUpdateFlatUsageCountsInPlace([], []).ShouldBeTrue();
		TagRepositoryViewModel.TryUpdateFlatUsageCountsInPlace(baseItems, [new TagRepositoryItem(tagA, "Alice", 3)]).ShouldBeFalse();
		TagRepositoryViewModel.TryUpdateFlatUsageCountsInPlace(baseItems, [
			new TagRepositoryItem(tagB, "Bob", 1),
			new TagRepositoryItem(tagA, "Alice", 8)
		]).ShouldBeFalse();
		itemA.UsageCount.ShouldBe(3);

		TagRepositoryViewModel.TryUpdateFlatUsageCountsInPlace(baseItems, [
			new TagRepositoryItem(tagA, "Alice", 7),
			new TagRepositoryItem(tagB, "Bob", 1)
		]).ShouldBeTrue();
		itemA.UsageCount.ShouldBe(7);
		notifiedProperties.ShouldBe([nameof(TagRepositoryItem.UsageCount)]);
	}

	/// <summary>
	/// スクリーンリーダー等の項目名とグループ件数文字列として <see cref="TagRepositoryItem.ToString"/>、<see cref="TagRepositoryGroup.ToString"/>、<see cref="TagRepositoryGroup.TagCountText"/> が期待値を返すことを検証します。
	/// </summary>
	[Fact]
	public void ToStringAndTagCountText_ReturnFormattedDisplayValues() {
		var category = CreateCategory(1, "People");
		var tag = CreateTag(1, "Alice", category, 3);
		var items = Enumerable.Range(0, 1200)
			.Select(_ => new TagRepositoryItem(tag, "Alice", 3))
			.ToArray();
		var group = new TagRepositoryGroup("People", items, 1);

		items[0].ToString().ShouldBe("Alice");
		group.ToString().ShouldBe("People");
		group.TagCountText.ShouldBe($"{1200:N0}");
	}

	/// <summary>
	/// <see cref="TagRepositoryViewModel"/> が <see cref="TabStateModel"/> とソート順・グループ化設定を双方向同期し、ガイドのアクティブグループと表示状態を正しく更新することを検証します。
	/// </summary>
	[Fact]
	public void ViewModel_SyncsSortAndGroupingWithTabStateAndManagesJumpGuide() {
		var people = CreateCategory(1, "People");
		var animals = CreateCategory(2, "Animals");
		var tags = new ObservableList<ITagModel> {
			CreateTag(1, "犬", animals, 2, ruby: "いぬ"),
			CreateTag(2, "猫", animals, 10, ruby: "ねこ"),
			CreateTag(3, "桜", people, 5, ruby: "さくら"),
		};
		using var tagChanged = new Subject<ITagModel>();
		var tabState = CreateTabState();
		using var vm = CreateViewModel(tags, tagChanged, tabState);

		var listChangedCount = 0;
		using var listChangedSub = vm.ListChanged.Subscribe(_ => listChangedCount++);

		// 初期状態: グループ化 ON、使用数順
		vm.IsGrouped.Value.ShouldBeTrue();
		vm.SortOrder.Value.ShouldBe(TagRepositorySortOrder.Count);
		vm.IsEmpty.Value.ShouldBeFalse();
		vm.ShowGroupJumpButton.Value.ShouldBeTrue();
		vm.Groups.Value.Select(g => g.CategoryName).ShouldBe(["Animals", "People"]);
		vm.Groups.Value[0].Tags.Select(t => t.TagName).ShouldBe(["猫", "犬"]);
		vm.ActiveGroup.Value.ShouldBeSameAs(vm.Groups.Value[0]);
		vm.SortOrderToolTip.Value.ShouldBe("TagRepository_SortButtonToolTipFormat");

		// UpdateActiveGroupForItem でアクティブグループが切り替わる
		var peopleItem = vm.Groups.Value[1].Tags[0];
		vm.UpdateActiveGroupForItem(peopleItem);
		vm.ActiveGroup.Value.ShouldBeSameAs(vm.Groups.Value[1]);
		vm.FindGroupForItem(peopleItem).ShouldBeSameAs(vm.Groups.Value[1]);

		// 名前順へ変更: TabState に同期され、Ruby 順で再構築され、ActiveGroup（People）は維持される
		vm.SortOrder.Value = TagRepositorySortOrder.Name;
		tabState.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Name);
		vm.Groups.Value[0].Tags.Select(t => t.TagName).ShouldBe(["犬", "猫"]);
		vm.ActiveGroup.Value.ShouldNotBeNull();
		vm.ActiveGroup.Value.CategoryName.ShouldBe("People");
		listChangedCount.ShouldBe(1);

		// グループ化 OFF: フラット一覧になり、Groups / ActiveGroup / ShowGroupJumpButton がクリアされる
		vm.IsGrouped.Value = false;
		tabState.IsTagRepositoryGrouped.Value.ShouldBeFalse();
		vm.Groups.Value.ShouldBeEmpty();
		vm.ActiveGroup.Value.ShouldBeNull();
		vm.ShowGroupJumpButton.Value.ShouldBeFalse();
		vm.FlatItems.Value.Select(t => t.TagName).ShouldBe(["犬", "桜", "猫"]);
		vm.FindGroupForItem(vm.FlatItems.Value[0]).ShouldBeNull();
		listChangedCount.ShouldBe(2);

		// グループ化を再有効化: Groups が再構築され先頭グループが ActiveGroup になる
		vm.IsGrouped.Value = true;
		vm.ShowGroupJumpButton.Value.ShouldBeTrue();
		vm.Groups.Value.Select(g => g.CategoryName).ShouldBe(["Animals", "People"]);
		vm.ActiveGroup.Value.ShouldBeSameAs(vm.Groups.Value[0]);
	}

	/// <summary>
	/// タグが 0 件の空状態でもグループ化 ON/OFF 切り替え時に <see cref="TagRepositoryViewModel.IsEmpty"/> や <see cref="TagRepositoryViewModel.ShowGroupJumpButton"/> が破綻しないことを検証します。
	/// </summary>
	[Fact]
	public void ViewModel_WhenEmpty_HandlesGroupToggleSafely() {
		var tags = new ObservableList<ITagModel>();
		using var tagChanged = new Subject<ITagModel>();
		var tabState = CreateTabState();
		using var vm = CreateViewModel(tags, tagChanged, tabState);

		var listChangedCount = 0;
		using var listChangedSub = vm.ListChanged.Subscribe(_ => listChangedCount++);

		vm.IsEmpty.Value.ShouldBeTrue();
		vm.ShowGroupJumpButton.Value.ShouldBeFalse();
		vm.ActiveGroup.Value.ShouldBeNull();

		vm.IsGrouped.Value = false;
		vm.IsEmpty.Value.ShouldBeTrue();
		vm.ShowGroupJumpButton.Value.ShouldBeFalse();
		vm.ActiveGroup.Value.ShouldBeNull();
		listChangedCount.ShouldBe(1);

		vm.IsGrouped.Value = true;
		vm.IsEmpty.Value.ShouldBeTrue();
		vm.ShowGroupJumpButton.Value.ShouldBeFalse();
		listChangedCount.ShouldBe(2);
	}

	/// <summary>
	/// タグ管理を開く要求メソッドが <see cref="TagRepositoryViewModel.OpenTagManagerRequested"/> へ期待通りのリクエストを通知することを検証します。
	/// </summary>
	[Fact]
	public void ViewModel_RequestOpenTagManager_EmitsExpectedRequests() {
		var category = CreateCategory(3, "People");
		var tag = CreateTag(42, "Alice", category, 5);
		var tags = new ObservableList<ITagModel> { tag };
		using var tagChanged = new Subject<ITagModel>();
		var tabState = CreateTabState();
		using var vm = CreateViewModel(tags, tagChanged, tabState);

		var received = new List<TagManagerOpenRequest>();
		using var sub = vm.OpenTagManagerRequested.Subscribe(received.Add);

		vm.RequestOpenTagManager();
		vm.RequestOpenTagManagerForTag(new TagRepositoryItem(tag, "Alice", 5));
		vm.RequestOpenTagManagerForTag(null);
		vm.RequestOpenTagManagerForCategory(new TagRepositoryGroup("People", [], 3));
		vm.RequestOpenTagManagerForCategory(new TagRepositoryGroup("Unassigned", [], null));
		vm.RequestOpenTagManagerForCategory(null);

		received.ShouldBe([
			TagManagerOpenRequest.Default,
			TagManagerOpenRequest.ForTag(42),
			TagManagerOpenRequest.Default,
			TagManagerOpenRequest.ForCategory(3),
			TagManagerOpenRequest.ForCategory(null),
			TagManagerOpenRequest.Default,
		]);
	}

	private static TabStateModel CreateTabState() {
		return new TabStateModel(new Mock<IServiceProvider>().Object, new SearchStateModel(), new ViewerStateModel());
	}

	private static TagRepositoryViewModel CreateViewModel(
		ObservableList<ITagModel> tags,
		Subject<ITagModel> tagChanged,
		TabStateModel tabState) {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(tags);
		tagsManager.SetupGet(x => x.TagChanged).Returns(tagChanged);
		tagsManager.SetupGet(x => x.TagCategoryChanged).Returns(Observable.Never<ITagCategoryModel>());
		tagsManager.SetupGet(x => x.UsageCountChanged).Returns(Observable.Never<Unit>());
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>().Object;
		var dummyLibrary = (MediaContentLibrary)RuntimeHelpers.GetUninitializedObject(typeof(MediaContentLibrary));
		var repository = new TagRepository(tagsManager.Object, dispatcher, dummyLibrary);
		return new TagRepositoryViewModel(repository, tabState, new StubStringProvider());
	}

	private static ITagCategoryModel CreateCategory(int? id, string name) {
		var category = new Mock<ITagCategoryModel>();
		category.SetupGet(x => x.TagCategoryId).Returns(id);
		category.SetupGet(x => x.TagCategoryName).Returns(name);
		return category.Object;
	}

	private static ITagModel CreateTag(int id, string name, ITagCategoryModel category, int usageCount, string? ruby = null) {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(id);
		tag.SetupGet(x => x.TagName).Returns(name);
		tag.SetupGet(x => x.Ruby).Returns(ruby);
		tag.SetupGet(x => x.TagCategory).Returns(category);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(usageCount));
		tag.SetupGet(x => x.Romaji).Returns(string.Empty);
		tag.SetupGet(x => x.TagAliases).Returns([]);
		return tag.Object;
	}

	/// <summary>
	/// テスト内で UI スレッド同期（<see cref="SynchronizationContext.Current"/>）を即時実行するための同期コンテキスト。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}