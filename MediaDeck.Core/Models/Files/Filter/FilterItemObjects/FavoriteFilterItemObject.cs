using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// お気に入りかどうかのフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("favorite")]
[Inject(InjectServiceLifetime.Transient)]
public class FavoriteFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return this.IsFavorite ? "Is a favorite" : "Is not a favorite";
		}
	}

	/// <summary>
	/// お気に入りのファイルに絞り込むか、お気に入りでないファイルに絞り込むか
	/// </summary>
	public bool IsFavorite {
		get;
		set;
	}
}