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
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public void SelectTag(ITagModel tag, bool addWithAnd, SearchConditionRowTarget? target = null) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions => ApplyTagSelection(conditions, tag.TagId, addWithAnd, () => new TagSearchCondition(this.TagsManager) { TagId = tag.TagId }, target));
	}

	/// <summary>
	/// 検索条件の一覧にタグの選択を反映します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="tagId">選んだタグの ID。</param>
	/// <param name="addWithAnd">true のときは既存のタグ条件を残して追加し、false のときは置き換えます。</param>
	/// <param name="createCondition">追加するタグ条件を作る関数。</param>
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public static void ApplyTagSelection(ObservableList<ISearchCondition> conditions, int tagId, bool addWithAnd, Func<ISearchCondition> createCondition, SearchConditionRowTarget? target = null) {
		var resolvedTarget = target ?? SearchConditionRowTarget.FirstRow;
		switch (resolvedTarget.Kind) {
			case SearchConditionRowTargetKind.Row:
				ApplyTagSelectionToRow(conditions, resolvedTarget.RowIndex, tagId, addWithAnd, createCondition);
				break;
			case SearchConditionRowTargetKind.NewRow:
				var newIndex = resolvedTarget.RowIndex >= 0 ? resolvedTarget.RowIndex : SearchConditionRows.GetRowCount(conditions);
				SearchConditionRows.AddToRow(conditions, newIndex, createCondition());
				break;
			case SearchConditionRowTargetKind.AllRows:
				var count = Math.Max(SearchConditionRows.GetRowCount(conditions), resolvedTarget.RowIndex);
				for (var row = 0; row < count; row++) {
					ApplyTagSelectionToRow(conditions, row, tagId, addWithAnd, createCondition);
				}
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(target));
		}
	}

	/// <summary>
	/// 指定した行にタグの選択を反映します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <param name="rowIndex">行番号（0 始まり）。</param>
	/// <param name="tagId">選んだタグの ID。</param>
	/// <param name="addWithAnd">true のときは既存のタグ条件を残して追加し、false のときは置き換えます。</param>
	/// <param name="createCondition">追加するタグ条件を作る関数。</param>
	private static void ApplyTagSelectionToRow(ObservableList<ISearchCondition> conditions, int rowIndex, int tagId, bool addWithAnd, Func<ISearchCondition> createCondition) {
		if (rowIndex >= SearchConditionRows.GetRowCount(conditions)) {
			SearchConditionRows.AddToRow(conditions, rowIndex, createCondition());
			return;
		}
		var (start, length) = SearchConditionRows.GetRowRange(conditions, rowIndex);
		if (!addWithAnd) {
			for (var i = start + length - 1; i >= start; i--) {
				if (conditions[i] is TagSearchCondition t && (t.TagId != tagId || t.IsExcluded)) {
					conditions.RemoveAt(i);
					length--;
				}
			}
		}
		for (var i = start; i < start + length; i++) {
			if (conditions[i] is TagSearchCondition { IsExcluded: false } t && t.TagId == tagId) {
				return;
			}
		}
		conditions.Insert(start + length, createCondition());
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