using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model.Objects;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// タグフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("tagFilter")]
[Inject(InjectServiceLifetime.Transient)]
public class TagFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"{this.TagName} tag {(this.SearchType == SearchTypeInclude.Include ? "included" : "not included")}";
		}
	}

	/// <summary>
	/// タグの ID。v2.0.0 以前に保存された設定で、まだ <see cref="SyncWithTags"/> で移行していないか、その名前のタグが無い場合は <c>null</c>。
	/// </summary>
	public int? TagId {
		get;
		set;
	}

	/// <summary>
	/// タグ名。画面の表示に使います。絞り込みは <see cref="TagId"/> で行います。
	/// </summary>
	public string TagName {
		get {
			return field ?? throw new InvalidOperationException($"{nameof(this.TagName)} is not initialized.");
		}
		set {
			field = value;
		}
	}

	/// <summary>
	/// 検索タイプ
	/// </summary>
	public SearchTypeInclude SearchType {
		get;
		set;
	}

	public TagFilterItemObject() {
	}

	/// <summary>
	/// 保存されているフィルター条件の中のタグの名前を、今のタグに合わせます。
	/// 名前だけで保存された以前の設定には、名前からタグを探して ID を付けます。
	/// </summary>
	/// <param name="filterObjects">フィルター条件</param>
	/// <param name="tags">今あるすべてのタグ</param>
	public static void SyncWithTags(IEnumerable<FilterObject> filterObjects, IReadOnlyCollection<ITagModel> tags) {
		foreach (var items in filterObjects.Select(x => x.FilterItemObjects)) {
			for (var i = 0; i < items.Count; i++) {
				if (items[i] is not TagFilterItemObject item) {
					continue;
				}
				// 名前で探すのは移行期間だけの処理で、いずれ削除する（#608）
				var tag = item.TagId is { } tagId
					? tags.FirstOrDefault(x => x.TagId == tagId)
					: tags.FirstOrDefault(x => SqliteNoCaseComparer.Instance.Equals(x.TagName, item.TagName));
				if (tag == null || (item.TagId == tag.TagId && string.Equals(item.TagName, tag.TagName, StringComparison.Ordinal))) {
					continue;
				}
				// 表示中のフィルターと一覧にも伝わるよう、値を書き換えずに要素ごと置き換える
				items[i] = new TagFilterItemObject { TagId = tag.TagId, TagName = tag.TagName, SearchType = item.SearchType };
			}
		}
	}

	/// <summary>
	/// 保存されているフィルター条件の、統合されて消えるタグを、統合先のタグに付け替えます。
	/// 同じ条件が 1 つのフィルターの中に重なる場合は 1 つにまとめます。
	/// </summary>
	/// <param name="filterObjects">フィルター条件</param>
	/// <param name="sourceTagId">統合されて消えるタグの ID</param>
	/// <param name="target">統合先のタグ</param>
	public static void ReplaceMergedTag(IEnumerable<FilterObject> filterObjects, int sourceTagId, ITagModel target) {
		foreach (var items in filterObjects.Select(x => x.FilterItemObjects)) {
			for (var i = items.Count - 1; i >= 0; i--) {
				if (items[i] is not TagFilterItemObject item || item.TagId != sourceTagId) {
					continue;
				}
				if (items.OfType<TagFilterItemObject>().Any(x => x.TagId == target.TagId && x.SearchType == item.SearchType)) {
					items.RemoveAt(i);
				} else {
					items[i] = new TagFilterItemObject { TagId = target.TagId, TagName = target.TagName, SearchType = item.SearchType };
				}
			}
		}
	}
}