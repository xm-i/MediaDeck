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
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
		this.FilterText
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);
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
		this.Groups.Value = BuildGroups(
			this._tagRepository.TagsManager.Tags,
			this.FilterText.Value,
			category => TagDetailGroupViewModel.ResolveCategoryName(category, this._stringProvider));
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