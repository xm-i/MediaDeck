using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 説明のフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("description")]
[Inject(InjectServiceLifetime.Transient)]
public class DescriptionFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			if (this.Text is { } text) {
				return $"Description {(this.SearchType == SearchTypeInclude.Include ? "contains" : "does not contain")} {text}";
			}
			return this.SearchType == SearchTypeInclude.Include ? "Has a description" : "Has no description";
		}
	}

	/// <summary>
	/// 説明に含まれる文字列。<c>null</c> の場合は、説明が入っているかどうかで絞り込む
	/// </summary>
	public string? Text {
		get;
		set;
	}

	/// <summary>
	/// <see cref="Text"/> を含む（説明が入っている）ものに絞り込むか、含まない（入っていない）ものに絞り込むか
	/// </summary>
	public SearchTypeInclude SearchType {
		get;
		set;
	}
}