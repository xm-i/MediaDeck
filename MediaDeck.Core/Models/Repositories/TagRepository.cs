using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// 左サイドバーの「タグ」タブ用のリポジトリ。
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
	/// <param name="addWithAnd">
	/// true のときは今のタグ条件を残して AND で追加します（同じタグが既にあれば何もしません）。
	/// false のときはフォルダを選んだときと同じく、今のタグ条件をこのタグだけに切り替えます。
	/// </param>
	public void SelectTag(ITagModel tag, bool addWithAnd) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions => ApplyTagSelection(conditions, tag.TagId, addWithAnd, () => new TagSearchCondition(this.TagsManager) { TagId = tag.TagId }));
	}

	/// <summary>
	/// 検索条件の一覧にタグの選択を反映します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="tagId">選んだタグの ID。</param>
	/// <param name="addWithAnd">true のときは既存のタグ条件を残して追加し、false のときは置き換えます。</param>
	/// <param name="createCondition">追加するタグ条件を作る関数。</param>
	public static void ApplyTagSelection(ObservableList<ISearchCondition> conditions, int tagId, bool addWithAnd, Func<ISearchCondition> createCondition) {
		// OR の行がある場合も、サイドバーからの操作は先頭の行のタグ条件だけを対象にする
		if (!addWithAnd) {
			conditions.RemoveRange(SearchConditionRows.FirstRow(conditions, c => c is TagSearchCondition t && (t.TagId != tagId || t.IsExcluded)).ToArray());
		}
		if (SearchConditionRows.FirstRow(conditions, c => c is TagSearchCondition { IsExcluded: false } t && t.TagId == tagId).Any()) {
			return;
		}
		SearchConditionRows.AddToRow(conditions, 0, createCondition());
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