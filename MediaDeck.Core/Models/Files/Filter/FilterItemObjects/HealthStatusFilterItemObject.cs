using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// ファイルを読み込めたかどうかのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("healthStatus")]
[Inject(InjectServiceLifetime.Transient)]
public class HealthStatusFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"Health status is {this.Status}";
		}
	}

	/// <summary>
	/// 読み込みの状態
	/// </summary>
	public FileHealthStatus Status {
		get;
		set;
	}
}