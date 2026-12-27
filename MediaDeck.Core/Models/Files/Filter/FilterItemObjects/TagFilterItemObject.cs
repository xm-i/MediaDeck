using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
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
	/// タグ名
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
	/// タグの名前の変更を、保存されているフィルター条件に反映します。
	/// フィルターはタグを名前で持つため、変更前の名前が残ると、どのファイルにも一致しなくなるため。
	/// </summary>
	/// <param name="filterObjects">フィルター条件</param>
	/// <param name="oldName">変更前のタグ名</param>
	/// <param name="newName">変更後のタグ名</param>
	public static void ApplyTagRename(IEnumerable<FilterObject> filterObjects, string oldName, string newName) {
		foreach (var items in filterObjects.Select(x => x.FilterItemObjects)) {
			for (var i = 0; i < items.Count; i++) {
				if (items[i] is TagFilterItemObject item && SqliteNoCaseComparer.Instance.Equals(item.TagName, oldName)) {
					// 表示中のフィルターと一覧にも伝わるよう、値を書き換えずに要素ごと置き換える
					items[i] = new TagFilterItemObject { TagName = newName, SearchType = item.SearchType };
				}
			}
		}
	}
}