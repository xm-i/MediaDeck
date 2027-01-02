using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// カスタムプロパティの値のフィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("customProperty")]
[Inject(InjectServiceLifetime.Transient)]
public class CustomPropertyFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return $"CustomPropertyId={this.CustomPropertyId} {this.Operator} {this.Value}";
		}
	}

	/// <summary>
	/// カスタムプロパティの ID
	/// </summary>
	public int CustomPropertyId {
		get;
		set;
	}

	/// <summary>
	/// 演算子
	/// </summary>
	public CustomPropertySearchOperator Operator {
		get;
		set;
	}

	/// <summary>
	/// 比べる値。日付は <c>yyyy-MM-dd</c>、はい・いいえは 1 と 0、選択肢は ID で入れる
	/// </summary>
	public string Value {
		get;
		set;
	} = string.Empty;
}