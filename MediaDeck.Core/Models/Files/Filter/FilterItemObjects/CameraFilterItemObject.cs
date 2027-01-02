using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 撮影したカメラやレンズのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("camera")]
[Inject(InjectServiceLifetime.Transient)]
public class CameraFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"{this.Target} {(this.SearchType == SearchTypeInclude.Include ? "contains" : "does not contain")} {this.Text}";
		}
	}

	/// <summary>
	/// 調べる機材
	/// </summary>
	public CameraFilterTarget Target {
		get;
		set;
	}

	/// <summary>
	/// 機材の名前に含まれる文字列
	/// </summary>
	public string Text {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// <see cref="Text"/> を含むものに絞り込むか、含まないものに絞り込むか
	/// </summary>
	public SearchTypeInclude SearchType {
		get;
		set;
	}
}