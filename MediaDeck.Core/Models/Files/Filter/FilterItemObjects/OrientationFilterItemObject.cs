using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 画像や動画の向きのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("orientation")]
[Inject(InjectServiceLifetime.Transient)]
public class OrientationFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"Orientation is {this.Orientation}";
		}
	}

	/// <summary>
	/// 向き
	/// </summary>
	public MediaOrientation Orientation {
		get;
		set;
	}
}