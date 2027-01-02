using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// 左ペインの「タグ」用のリポジトリ。
/// タグを選んだときの検索条件の切り替えと、ドロップされたアイテムへのタグ付けを扱います。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TagRepository : RepositoryBase {
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly MediaContentLibrary _mediaContentLibrary;

	/// <summary>
	/// <see cref="TagRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグ管理。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="mediaContentLibrary">このタブで表示中のアイテム一覧。</param>
	public TagRepository(
		ITagsManager tagsManager,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		MediaContentLibrary mediaContentLibrary) {
		this.TagsManager = tagsManager;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._mediaContentLibrary = mediaContentLibrary;
	}

	/// <summary>
	/// タグ管理を取得します。
	/// </summary>
	public ITagsManager TagsManager {
		get;
	}

	/// <summary>
	/// タグ一覧はタグ管理が保持しているため、ここでは読み込むものはありません。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>完了済みのタスク。</returns>
	public override Task Load(CancellationToken cancellationToken = default) {
		return Task.CompletedTask;
	}

	/// <summary>
	/// タグを検索条件にします。
	/// </summary>
	/// <param name="tag">選んだタグ。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外してこのタグだけにします。</param>
	public void SelectTag(ITagModel tag, SearchConditionRowTarget? addTo = null) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(x => SearchConditionRows.ApplyValue(
			x,
			addTo,
			() => [new TagSearchCondition(this.TagsManager) { TagId = tag.TagId }]));
	}

	/// <summary>
	/// ドロップされたアイテムにタグを付けます。このタブで表示中のアイテムのうち、ID が一致するものが対象です。
	/// </summary>
	/// <param name="tag">付けるタグ。</param>
	/// <param name="mediaItemIds">ドロップされたアイテムの ID。</param>
	/// <returns>タグ付けの対象にしたアイテム数（既に付いているものも含む）。</returns>
	public async Task<int> AddTagToItemsAsync(ITagModel tag, IReadOnlyCollection<long> mediaItemIds) {
		var ids = mediaItemIds.ToHashSet();
		var targets = this._mediaContentLibrary.Files.Where(x => ids.Contains(x.Id)).ToArray();
		if (targets.Length == 0) {
			return 0;
		}
		await this.TagsManager.AddTagAsync(targets, tag);
		return targets.Length;
	}
}