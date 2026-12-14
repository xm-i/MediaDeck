using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索条件の並びを OR の行に区切る印。それ自体は絞り込みを行いません。
/// </summary>
/// <remarks>
/// 検索条件の一覧で、この印より前の条件と後ろの条件はそれぞれ別の行になり、行同士は OR で結ばれます。
/// 組み立ての規則は <see cref="SearchConditionRows"/> を参照してください。
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("or")]
[Inject(InjectServiceLifetime.Transient)]
public class OrSeparatorSearchCondition : ISearchCondition {
	/// <inheritdoc />
	public string DisplayText {
		get {
			return "OR";
		}
	}

	/// <inheritdoc />
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			return null;
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		return false;
	}
}