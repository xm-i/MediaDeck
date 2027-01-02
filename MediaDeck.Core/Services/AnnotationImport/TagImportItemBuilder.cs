using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// 付けることにしたタグから、保存する内容を作るクラス。
/// </summary>
/// <remarks>
/// 調べてから取り込むまでの間にタグが変わっていることがあるため、今あるタグと照合し直す。
/// </remarks>
internal sealed class TagImportItemBuilder {
	private readonly HashSet<int> _tagIds;
	private readonly KeywordMatcher _matcher;
	private readonly Dictionary<int, TagImportItem> _existingItems = [];
	private readonly Dictionary<AnnotationTag, TagImportItem> _newItems = [];

	/// <summary>
	/// <see cref="TagImportItemBuilder"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tags">今あるタグ</param>
	public TagImportItemBuilder(IReadOnlyCollection<ITagModel> tags) {
		this._tagIds = [.. tags.Select(x => x.TagId)];
		this._matcher = new KeywordMatcher(tags);
	}

	/// <summary>
	/// 保存する内容を作ります。
	/// </summary>
	/// <param name="selections">ファイルごとに取り込むことにした内容</param>
	/// <returns>付けるタグ。新しく作る親タグも含む</returns>
	public IReadOnlyCollection<TagImportItem> Build(IEnumerable<AnnotationImportSelection> selections) {
		foreach (var selection in selections) {
			foreach (var tag in selection.Tags) {
				var item = tag.ExistingTag is { } existing ? this.FindExistingItem(existing) : this.GetNewItem(tag);
				item?.MediaItemIds.Add(selection.MediaItemId);
			}
		}
		return [.. this._existingItems.Values, .. this._newItems.Values.Where(x => x.ExistingTag is null)];
	}

	/// <summary>
	/// 今あるタグの保存する内容を取得します。
	/// </summary>
	/// <param name="tag">調べたときにあったタグ</param>
	/// <returns>保存する内容。ほかのタグに統合されていれば統合先のもの。削除されていれば <c>null</c></returns>
	private TagImportItem? FindExistingItem(ITagModel tag) {
		var current = tag.GetSurvivingTag();
		if (!this._tagIds.Contains(current.TagId)) {
			return null;
		}
		if (!this._existingItems.TryGetValue(current.TagId, out var item)) {
			item = new TagImportItem(current.TagName, current);
			this._existingItems.Add(current.TagId, item);
		}
		return item;
	}

	/// <summary>
	/// 新しく作るタグの保存する内容を、上の階層も含めて取得します。
	/// </summary>
	/// <param name="tag">新しく作るタグ</param>
	/// <returns>保存する内容。調べたあとに同じ名前のタグができていれば、そのタグのもの</returns>
	private TagImportItem GetNewItem(AnnotationTag tag) {
		if (this._newItems.TryGetValue(tag, out var item)) {
			return item;
		}
		item = this.FindItemByName(tag.Name) ?? new TagImportItem(tag.Name, null);
		this._newItems.Add(tag, item);
		if (item.ExistingTag is null && tag.Parent is { } parent) {
			item.Parent = (parent.ExistingTag is { } parentTag ? this.FindExistingItem(parentTag) : null)
				?? this.GetNewItem(parent);
		}
		return item;
	}

	/// <summary>
	/// 名前に当てはまる今あるタグの、保存する内容を取得します。
	/// </summary>
	/// <param name="name">新しく作るタグの名前</param>
	/// <returns>保存する内容。当てはまるタグがない場合は <c>null</c></returns>
	private TagImportItem? FindItemByName(string name) {
		return this._matcher.Find(name) is [{ ExistingTag: { } tag }, ..] ? this.FindExistingItem(tag) : null;
	}
}