using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 拡張子のフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("extension")]
[Inject(InjectServiceLifetime.Transient)]
public class ExtensionFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"Extension is {(this.SearchType == SearchTypeInclude.Include ? "one of" : "none of")} {string.Join(", ", this.Extensions)}";
		}
	}

	/// <summary>
	/// 拡張子（先頭の「.」は付けない）
	/// </summary>
	public ObservableList<string> Extensions {
		get;
	} = [];

	/// <summary>
	/// いずれかの拡張子のファイルに絞り込むか、どの拡張子でもないファイルに絞り込むか
	/// </summary>
	public SearchTypeInclude SearchType {
		get;
		set;
	}
}