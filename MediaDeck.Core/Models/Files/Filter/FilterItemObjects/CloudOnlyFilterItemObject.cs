using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// クラウドのみのファイルかどうかのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("cloudOnly")]
[Inject(InjectServiceLifetime.Transient)]
public class CloudOnlyFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return this.IsCloudOnly ? "Is only in the cloud" : "Is on this PC";
		}
	}

	/// <summary>
	/// クラウドにしかないファイルに絞り込むか、PC にあるファイルに絞り込むか
	/// </summary>
	public bool IsCloudOnly {
		get;
		set;
	}
}