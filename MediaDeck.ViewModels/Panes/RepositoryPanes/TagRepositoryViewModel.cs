using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Tags;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// タグリポジトリからタグ管理画面を開く際の初期選択リクエストを表します。
/// </summary>
/// <param name="TagId">初期選択するタグ ID（未指定の場合は <c>null</c>）。</param>
/// <param name="CategoryId">初期選択するカテゴリ ID（未分類カテゴリを選択する場合は <c>null</c>）。</param>
/// <param name="SelectCategory">カテゴリ選択を行う場合は <c>true</c>。</param>
public sealed record TagManagerOpenRequest(int? TagId = null, int? CategoryId = null, bool SelectCategory = false) {
	/// <summary>
	/// 初期選択を指定せずにタグ管理画面を開くリクエストを取得します。
	/// </summary>
	public static TagManagerOpenRequest Default {
		get {
			return new();
		}
	}

	/// <summary>
	/// 指定したタグを初期選択してタグ管理画面を開くリクエストを生成します。
	/// </summary>
	/// <param name="tagId">タグ ID。</param>
	/// <returns>生成されたリクエスト。</returns>
	public static TagManagerOpenRequest ForTag(int tagId) {
		return new(TagId: tagId);
	}

	/// <summary>
	/// 指定したカテゴリを初期選択してタグ管理画面を開くリクエストを生成します。
	/// </summary>
	/// <param name="categoryId">カテゴリ ID（未分類の場合は <c>null</c>）。</param>
	/// <returns>生成されたリクエスト。</returns>
	public static TagManagerOpenRequest ForCategory(int? categoryId) {
		return new(CategoryId: categoryId, SelectCategory: true);
	}
}

/// <summary>
/// 左サイドバーの「タグ」タブの ViewModel。カテゴリ別/フラットなタグ一覧、並び順切り替え、名前による絞り込みを提供します。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TagRepositoryViewModel : RepositoryViewModelBase {
	private readonly TagRepository _tagRepository;
	private readonly IStringProvider _stringProvider;
	private readonly SearchConditionManagerViewModel? _searchConditionManagerViewModel;
	private readonly Subject<Unit> _listChanged = new();
	private readonly Subject<TagManagerOpenRequest> _openTagManagerRequested = new();
	private Dictionary<TagRepositoryItem, TagRepositoryGroup> _itemGroupMap = new(ReferenceEqualityComparer.Instance);
	private bool? _lastRenderedIsGrouped;

	/// <summary>
	/// <see cref="TagRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagRepository">タグリポジトリ。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	public TagRepositoryViewModel(
		TagRepository tagRepository,
		TabStateModel tabState,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) : base(RepositoryType.Tag, stringProvider.GetString("Repository_Tab_Tag"), tagRepository) {
		this._tagRepository = tagRepository;
		this._stringProvider = stringProvider;
		this._searchConditionManagerViewModel = searchConditionManagerViewModel;
		this._listChanged.AddTo(this.CompositeDisposable);
		this._openTagManagerRequested.AddTo(this.CompositeDisposable);

		this.FilterText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SortOrder = tabState.TagRepositorySortOrder
			.ToTwoWayBindableReactiveProperty(tabState.TagRepositorySortOrder.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.IsGrouped = tabState.IsTagRepositoryGrouped
			.ToTwoWayBindableReactiveProperty(tabState.IsTagRepositoryGrouped.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.SortOrderToolTip = this.SortOrder
			.Select(order => this._stringProvider.GetString("TagRepository_SortButtonToolTipFormat", this.GetSortOrderDisplayName(order)))
			.ToBindableReactiveProperty(this._stringProvider.GetString("TagRepository_SortButtonToolTipFormat", this.GetSortOrderDisplayName(this.SortOrder.Value)))
			.AddTo(this.CompositeDisposable);
		this.Groups = new BindableReactiveProperty<TagRepositoryGroup[]>([]).AddTo(this.CompositeDisposable);
		this.FlatItems = new BindableReactiveProperty<TagRepositoryItem[]>([]).AddTo(this.CompositeDisposable);
		this.ActiveGroup = new BindableReactiveProperty<TagRepositoryGroup?>(null).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.ShowGroupJumpButton = this.IsGrouped
			.CombineLatest(this.Groups, (isGrouped, groups) => isGrouped && groups.Length > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		var tagsManager = tagRepository.TagsManager;
		Observable.Merge(
				tagsManager.Tags.ObserveChanged().Select(_ => Unit.Default),
				tagsManager.TagChanged.Select(_ => Unit.Default),
				tagsManager.TagCategoryChanged.Select(_ => Unit.Default),
				tagsManager.UsageCountChanged)
			.Debounce(TimeSpan.FromMilliseconds(100))
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
		this.FilterText
			.Skip(1)
			.Debounce(TimeSpan.FromMilliseconds(150))
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
		this.SortOrder
			.Skip(1)
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
		this.IsGrouped
			.Skip(1)
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);

		this.Refresh();
	}

	/// <summary>
	/// タグ名の絞り込み文字列を取得します。空のときはすべてのタグを表示します。
	/// </summary>
	public BindableReactiveProperty<string> FilterText {
		get;
	}

	/// <summary>
	/// タグ一覧の並び順を取得します。
	/// </summary>
	public BindableReactiveProperty<TagRepositorySortOrder> SortOrder {
		get;
	}

	/// <summary>
	/// カテゴリでグループ化して表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsGrouped {
		get;
	}

	/// <summary>
	/// 並び順切り替えボタンのツールチップ文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SortOrderToolTip {
		get;
	}

	/// <summary>
	/// 表示するカテゴリとタグの一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<TagRepositoryGroup[]> Groups {
		get;
	}

	/// <summary>
	/// グループ化しない場合に表示するフラットなタグ一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<TagRepositoryItem[]> FlatItems {
		get;
	}

	/// <summary>
	/// 現在一覧の先頭付近に表示されているアクティブなカテゴリグループを取得します。
	/// </summary>
	public BindableReactiveProperty<TagRepositoryGroup?> ActiveGroup {
		get;
	}

	/// <summary>
	/// 表示するタグが 1 件もないかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// グループ化遷移ガイドのドロップダウンボタンを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowGroupJumpButton {
		get;
	}

	/// <summary>
	/// 表示一覧の構造や並び順が再構築されたことを通知するストリームを取得します。
	/// </summary>
	public Observable<Unit> ListChanged {
		get {
			return this._listChanged;
		}
	}

	/// <summary>
	/// タグ管理ウィンドウを開くリクエストを通知するストリームを取得します。
	/// </summary>
	public Observable<TagManagerOpenRequest> OpenTagManagerRequested {
		get {
			return this._openTagManagerRequested;
		}
	}

	/// <summary>
	/// 並び順の表示名を取得します。
	/// </summary>
	/// <param name="sortOrder">並び順。</param>
	/// <returns>表示用の並び順名。</returns>
	public string GetSortOrderDisplayName(TagRepositorySortOrder sortOrder) {
		return sortOrder switch {
			TagRepositorySortOrder.Name => this._stringProvider.GetString("TagRepository_SortOrder_Name"),
			_ => this._stringProvider.GetString("TagRepository_SortOrder_Count"),
		};
	}

	/// <summary>
	/// 指定したタグアイテムが属するグループを O(1) で取得します。
	/// </summary>
	/// <param name="item">対象のタグアイテム。</param>
	/// <returns>属するグループ。グループ化が無効または該当しない場合は <c>null</c>。</returns>
	public TagRepositoryGroup? FindGroupForItem(TagRepositoryItem? item) {
		if (item is null || !this.IsGrouped.Value) {
			return null;
		}
		return this._itemGroupMap.TryGetValue(item, out var group) ? group : null;
	}

	/// <summary>
	/// 指定したタグアイテムが属するグループを <see cref="ActiveGroup"/> に設定します。
	/// </summary>
	/// <param name="item">先頭付近に表示されているタグアイテム。</param>
	public void UpdateActiveGroupForItem(TagRepositoryItem? item) {
		var group = this.FindGroupForItem(item);
		if (group is not null && !ReferenceEquals(this.ActiveGroup.Value, group)) {
			this.ActiveGroup.Value = group;
		}
	}

	/// <summary>
	/// タグ一覧と使用数を作り直します。
	/// </summary>
	public void Refresh() {
		var isGrouped = this.IsGrouped.Value;
		if (isGrouped) {
			var nextGroups = BuildGroups(
				this._tagRepository.TagsManager.Tags,
				this.FilterText.Value,
				category => TagDetailGroupViewModel.ResolveCategoryName(category, this._stringProvider),
				this.SortOrder.Value);
			if (this._lastRenderedIsGrouped == true && TryUpdateUsageCountsInPlace(this.Groups.Value, nextGroups)) {
				return;
			}
			this._lastRenderedIsGrouped = true;

			var nextMap = new Dictionary<TagRepositoryItem, TagRepositoryGroup>(ReferenceEqualityComparer.Instance);
			foreach (var group in nextGroups) {
				foreach (var tag in group.Tags) {
					nextMap[tag] = group;
				}
			}
			this._itemGroupMap = nextMap;
			this.FlatItems.Value = [];
			this.Groups.Value = nextGroups;
			this.IsEmpty.Value = nextGroups.Length == 0;
			this.ActiveGroup.Value = ResolveActiveGroup(this.ActiveGroup.Value, nextGroups);
			this._listChanged.OnNext(Unit.Default);
			return;
		}

		var nextItems = BuildFlatItems(
			this._tagRepository.TagsManager.Tags,
			this.FilterText.Value,
			this.SortOrder.Value);
		if (this._lastRenderedIsGrouped == false && TryUpdateFlatUsageCountsInPlace(this.FlatItems.Value, nextItems)) {
			return;
		}
		this._lastRenderedIsGrouped = false;
		this._itemGroupMap = new(ReferenceEqualityComparer.Instance);
		this.Groups.Value = [];
		this.ActiveGroup.Value = null;
		this.FlatItems.Value = nextItems;
		this.IsEmpty.Value = nextItems.Length == 0;
		this._listChanged.OnNext(Unit.Default);
	}

	/// <summary>
	/// グループ構成・並び順・タグ名が一致している場合に、既存の <see cref="TagRepositoryItem.UsageCount"/> のみをインプレースで更新します。
	/// </summary>
	/// <param name="current">現在表示中のグループ一覧。</param>
	/// <param name="next">新しく構築したグループ一覧。</param>
	/// <returns>構成・並び順が一致し、配列を差し替えずに更新できた場合は <c>true</c>。</returns>
	public static bool TryUpdateUsageCountsInPlace(TagRepositoryGroup[] current, TagRepositoryGroup[] next) {
		if (current.Length != next.Length) {
			return false;
		}
		for (var i = 0; i < current.Length; i++) {
			var curGroup = current[i];
			var nextGroup = next[i];
			if (!string.Equals(curGroup.CategoryName, nextGroup.CategoryName, StringComparison.Ordinal)
				|| curGroup.Tags.Count != nextGroup.Tags.Count) {
				return false;
			}
			for (var j = 0; j < curGroup.Tags.Count; j++) {
				var curTag = curGroup.Tags[j];
				var nextTag = nextGroup.Tags[j];
				if (!ReferenceEquals(curTag.Model, nextTag.Model)
					|| !string.Equals(curTag.TagName, nextTag.TagName, StringComparison.Ordinal)) {
					return false;
				}
			}
		}
		for (var i = 0; i < current.Length; i++) {
			var curTags = current[i].Tags;
			var nextTags = next[i].Tags;
			for (var j = 0; j < curTags.Count; j++) {
				curTags[j].UsageCount = nextTags[j].UsageCount;
			}
		}
		return true;
	}

	/// <summary>
	/// フラット一覧の構成・並び順・タグ名が一致している場合に、既存の <see cref="TagRepositoryItem.UsageCount"/> のみをインプレースで更新します。
	/// </summary>
	/// <param name="current">現在表示中のタグ一覧。</param>
	/// <param name="next">新しく構築したタグ一覧。</param>
	/// <returns>構成・並び順が一致し、配列を差し替えずに更新できた場合は <c>true</c>。</returns>
	public static bool TryUpdateFlatUsageCountsInPlace(TagRepositoryItem[] current, TagRepositoryItem[] next) {
		if (current.Length != next.Length) {
			return false;
		}
		for (var i = 0; i < current.Length; i++) {
			var curTag = current[i];
			var nextTag = next[i];
			if (!ReferenceEquals(curTag.Model, nextTag.Model)
				|| !string.Equals(curTag.TagName, nextTag.TagName, StringComparison.Ordinal)) {
				return false;
			}
		}
		for (var i = 0; i < current.Length; i++) {
			current[i].UsageCount = next[i].UsageCount;
		}
		return true;
	}

	/// <summary>
	/// 検索行が 2 行以上あるかどうかを取得します。
	/// </summary>
	public bool HasMultipleSearchRows {
		get {
			return this._searchConditionManagerViewModel?.HasMultipleRows == true;
		}
	}

	/// <summary>
	/// 複数行時に表示する適用先行の選択肢一覧を取得します。
	/// </summary>
	/// <returns>選択肢一覧。</returns>
	public IReadOnlyList<SearchConditionRowOption> GetSearchRowOptions() {
		return this._searchConditionManagerViewModel?.GetRowTargetOptions() ?? [];
	}

	/// <summary>
	/// タグを検索条件にします。
	/// </summary>
	/// <param name="item">選んだタグ。</param>
	/// <param name="addWithAnd">true のときは今のタグ条件を残して AND で追加し、false のときは切り替えます。</param>
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public void SelectTag(TagRepositoryItem item, bool addWithAnd, SearchConditionRowTarget? target = null) {
		this._tagRepository.SelectTag(item.Model, addWithAnd, target);
	}

	/// <summary>
	/// ドロップされたアイテムにタグを付け、使用数の表示を更新します。
	/// </summary>
	/// <param name="item">付けるタグ。</param>
	/// <param name="mediaItemIds">ドロップされたアイテムの ID。</param>
	/// <returns>非同期タスク。</returns>
	public async Task AddTagToItemsAsync(TagRepositoryItem item, IReadOnlyCollection<long> mediaItemIds) {
		var count = await this._tagRepository.AddTagToItemsAsync(item.Model, mediaItemIds);
		if (count > 0) {
			this.Refresh();
		}
	}

	/// <summary>
	/// 指定した初期選択リクエストでタグ管理ウィンドウを開くよう通知します。
	/// </summary>
	/// <param name="request">初期選択リクエスト（省略時は指定なし）。</param>
	public void RequestOpenTagManager(TagManagerOpenRequest? request = null) {
		this._openTagManagerRequested.OnNext(request ?? TagManagerOpenRequest.Default);
	}

	/// <summary>
	/// 指定したタグを初期選択した状態でタグ管理ウィンドウを開くよう通知します。
	/// </summary>
	/// <param name="item">初期選択するタグ（<c>null</c> の場合は指定なし）。</param>
	public void RequestOpenTagManagerForTag(TagRepositoryItem? item) {
		if (item is not null) {
			this.RequestOpenTagManager(TagManagerOpenRequest.ForTag(item.Model.TagId));
		} else {
			this.RequestOpenTagManager();
		}
	}

	/// <summary>
	/// 指定したカテゴリを初期選択した状態でタグ管理ウィンドウを開くよう通知します。
	/// </summary>
	/// <param name="group">初期選択するカテゴリ（<c>null</c> の場合は指定なし）。</param>
	public void RequestOpenTagManagerForCategory(TagRepositoryGroup? group) {
		if (group is not null) {
			this.RequestOpenTagManager(TagManagerOpenRequest.ForCategory(group.CategoryId));
		} else {
			this.RequestOpenTagManager();
		}
	}

	/// <summary>
	/// タグをカテゴリごとにまとめた表示用の一覧を作ります。
	/// </summary>
	/// <param name="tags">すべてのタグ。</param>
	/// <param name="filterText">絞り込み文字列。空のときはすべてのタグを対象にします。</param>
	/// <param name="resolveCategoryName">カテゴリの表示名を返す関数。</param>
	/// <param name="sortOrder">カテゴリ内のタグの並び順。</param>
	/// <returns>カテゴリ名順（未分類は最後）に並べ、各カテゴリ内を指定された並び順で並べた一覧。タグのないカテゴリは含めません。</returns>
	public static TagRepositoryGroup[] BuildGroups(
		IEnumerable<ITagModel> tags,
		string? filterText,
		Func<ITagCategoryModel?, string> resolveCategoryName,
		TagRepositorySortOrder sortOrder = TagRepositorySortOrder.Count) {
		var filter = filterText?.Trim() ?? string.Empty;
		return [
			.. tags
				.Where(tag => filter.Length == 0 || tag.MatchesFilter(filter, out _))
				.GroupBy(tag => tag.TagCategory?.TagCategoryId)
				.Select(group => (
					Category: group.First().TagCategory,
					Tags: (IReadOnlyList<TagRepositoryItem>)[
						.. OrderTags(group, sortOrder)
							.Select(tag => new TagRepositoryItem(tag, tag.TagName, tag.UsageCount.Value))
					]))
				.OrderBy(x => x.Category?.TagCategoryId is null)
				.ThenBy(x => resolveCategoryName(x.Category), StringComparer.CurrentCultureIgnoreCase)
				.Select(x => new TagRepositoryGroup(resolveCategoryName(x.Category), x.Tags, x.Category?.TagCategoryId))
		];
	}

	/// <summary>
	/// カテゴリで分けずに、すべてのタグを指定された並び順で並べたフラットな一覧を作ります。
	/// </summary>
	/// <param name="tags">すべてのタグ。</param>
	/// <param name="filterText">絞り込み文字列。空のときはすべてのタグを対象にします。</param>
	/// <param name="sortOrder">タグの並び順。</param>
	/// <returns>指定された並び順で並べたタグの一覧。</returns>
	public static TagRepositoryItem[] BuildFlatItems(
		IEnumerable<ITagModel> tags,
		string? filterText,
		TagRepositorySortOrder sortOrder = TagRepositorySortOrder.Count) {
		var filter = filterText?.Trim() ?? string.Empty;
		var filtered = tags.Where(tag => filter.Length == 0 || tag.MatchesFilter(filter, out _));
		return [
			.. OrderTags(filtered, sortOrder)
				.Select(tag => new TagRepositoryItem(tag, tag.TagName, tag.UsageCount.Value))
		];
	}

	/// <summary>
	/// 名前順比較用のキー（読み仮名がある場合は読み仮名、無い場合はタグ名）を返します。
	/// </summary>
	/// <param name="tag">対象のタグ。</param>
	/// <returns>比較用文字列。</returns>
	private static string GetNameSortKey(ITagModel tag) {
		return !string.IsNullOrWhiteSpace(tag.Ruby) ? tag.Ruby : tag.TagName;
	}

	/// <summary>
	/// 指定された並び順でタグを並べ替えます。
	/// </summary>
	/// <param name="tags">並べ替えるタグ列。</param>
	/// <param name="sortOrder">並び順。</param>
	/// <returns>並べ替え後のタグ列。</returns>
	private static IOrderedEnumerable<ITagModel> OrderTags(IEnumerable<ITagModel> tags, TagRepositorySortOrder sortOrder) {
		return sortOrder switch {
			TagRepositorySortOrder.Name => tags
				.OrderBy(GetNameSortKey, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(tag => tag.TagName, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(tag => tag.TagId),
			_ => tags
				.OrderByDescending(tag => tag.UsageCount.Value)
				.ThenBy(GetNameSortKey, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(tag => tag.TagName, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(tag => tag.TagId),
		};
	}

	/// <summary>
	/// 再構築後のグループ一覧から、アクティブグループとして維持またはフォールバックするグループを解決します。
	/// </summary>
	/// <param name="current">現在アクティブなグループ。</param>
	/// <param name="nextGroups">再構築後のグループ一覧。</param>
	/// <returns>解決されたアクティブグループ。一覧が空の場合は <c>null</c>。</returns>
	private static TagRepositoryGroup? ResolveActiveGroup(TagRepositoryGroup? current, TagRepositoryGroup[] nextGroups) {
		if (nextGroups.Length == 0) {
			return null;
		}
		if (current is not null) {
			foreach (var group in nextGroups) {
				if (group.CategoryId == current.CategoryId
					&& string.Equals(group.CategoryName, current.CategoryName, StringComparison.Ordinal)) {
					return group;
				}
			}
		}
		return nextGroups[0];
	}
}