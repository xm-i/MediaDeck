using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// タグが 1 つでも付いているかどうかのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("tagPresence")]
[Inject(InjectServiceLifetime.Transient)]
public class TagPresenceFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return this.HasTags ? "Has tags" : "Has no tags";
		}
	}

	/// <summary>
	/// タグが付いているファイルに絞り込むか、1 つも付いていないファイルに絞り込むか
	/// </summary>
	public bool HasTags {
		get;
		set;
	}
}