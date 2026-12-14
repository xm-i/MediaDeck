using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Tags;
using MediaDeck.ViewModels.Panes.DetailPanes;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 左サイドバーの「タグ」タブの ViewModel。カテゴリ別のタグ一覧と、名前による絞り込みを提供します。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TagRepositoryViewModel : RepositoryViewModelBase {
	private readonly TagRepository _tagRepository;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="TagRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagRepository">タグリポジトリ。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public TagRepositoryViewModel(TagRepository tagRepository, IStringProvider stringProvider) : base(RepositoryType.Tag, "Tag", tagRepository) {
		this._tagRepository = tagRepository;
		this._stringProvider = stringProvider;
		this.FilterText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Groups = new BindableReactiveProperty<TagRepositoryGroup[]>([]).AddTo(this.CompositeDisposable);
		this.IsEmpty = this.Groups.Select(x => x.Length == 0).ToBindableReactiveProperty(true).AddTo(this.CompositeDisposable);

		var tagsManager = tagRepository.TagsManager;
		Observable.Merge(
				tagsManager.Tags.ObserveChanged().Select(_ => Unit.Default),
				tagsManager.TagChanged.Select(_ => Unit.Default))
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
		this.Refresh();
	}

	/// <summary>
	/// タグ名の絞り込み文字列を取得します。空のときはすべてのタグを表示します。
	/// </summary>
	public BindableReactiveProperty<string> FilterText {
		get;
	}

	/// <summary>
	/// 表示するカテゴリとタグの一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<TagRepositoryGroup[]> Groups {
		get;
	}

	/// <summary>
	/// 表示するタグが 1 件もないかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// タグ一覧と使用数を作り直します。
	/// </summary>
	public void Refresh() {
		var next = BuildGroups(
			this._tagRepository.TagsManager.Tags,
			this.FilterText.Value,
			category => TagDetailGroupViewModel.ResolveCategoryName(category, this._stringProvider));
		if (!TryUpdateUsageCountsInPlace(this.Groups.Value, next)) {
			this.Groups.Value = next;
		}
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
	/// タグを検索条件にします。
	/// </summary>
	/// <param name="item">選んだタグ。</param>
	/// <param name="addWithAnd">true のときは今のタグ条件に AND で追加し、false のときは切り替えます。</param>
	public void SelectTag(TagRepositoryItem item, bool addWithAnd) {
		this._tagRepository.SelectTag(item.Model, addWithAnd);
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
	/// タグをカテゴリごとにまとめた表示用の一覧を作ります。
	/// </summary>
	/// <param name="tags">すべてのタグ。</param>
	/// <param name="filterText">絞り込み文字列。空のときはすべてのタグを対象にします。</param>
	/// <param name="resolveCategoryName">カテゴリの表示名を返す関数。</param>
	/// <returns>カテゴリ名順（未分類は最後）に並べ、各カテゴリ内は使用数の多い順・名前順に並べた一覧。タグのないカテゴリは含めません。</returns>
	public static TagRepositoryGroup[] BuildGroups(IEnumerable<ITagModel> tags, string? filterText, Func<ITagCategoryModel?, string> resolveCategoryName) {
		var filter = filterText?.Trim() ?? string.Empty;
		return [
			.. tags
				.Where(tag => filter.Length == 0 || tag.MatchesFilter(filter, out _))
				.GroupBy(tag => tag.TagCategory?.TagCategoryId)
				.Select(group => (
					Category: group.First().TagCategory,
					Tags: (IReadOnlyList<TagRepositoryItem>)[
						.. group
							.OrderByDescending(tag => tag.UsageCount.Value)
							.ThenBy(tag => tag.TagName, StringComparer.CurrentCultureIgnoreCase)
							.Select(tag => new TagRepositoryItem(tag, tag.TagName, tag.UsageCount.Value))
					]))
				.OrderBy(x => x.Category?.TagCategoryId is null)
				.ThenBy(x => resolveCategoryName(x.Category), StringComparer.CurrentCultureIgnoreCase)
				.Select(x => new TagRepositoryGroup(resolveCategoryName(x.Category), x.Tags))
		];
	}
}