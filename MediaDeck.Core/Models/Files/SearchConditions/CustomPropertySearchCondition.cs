using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// カスタムプロパティの値で検索する条件。
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("customProperty")]
[Inject(InjectServiceLifetime.Transient)]
public class CustomPropertySearchCondition : IExcludableSearchCondition {
	private readonly CustomPropertiesManager _customProperties;

	/// <summary>
	/// <see cref="CustomPropertySearchCondition"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public CustomPropertySearchCondition(CustomPropertiesManager customProperties) {
		this._customProperties = customProperties;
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

	/// <summary>
	/// 演算子と値が決まっているかどうか。検索欄の候補に出す間は <c>false</c>
	/// </summary>
	public bool IsConfigured {
		get;
		set;
	}

	/// <inheritdoc />
	public bool IsExcluded {
		get;
		set;
	}

	/// <summary>
	/// 検索するカスタムプロパティを取得します。
	/// </summary>
	/// <returns>カスタムプロパティの設定。削除されている場合は <c>null</c></returns>
	public CustomPropertyDefinition? FindDefinition() {
		return this._customProperties.Find(this.CustomPropertyId);
	}

	/// <summary>
	/// 検索に使えるかどうかを判定します。カスタムプロパティや選択肢が削除されると使えなくなります。
	/// </summary>
	/// <returns>使える場合は <c>true</c></returns>
	public bool IsAvailable() {
		return this.FindDefinition() is { } definition
			&& (!this.IsConfigured || CustomPropertySearch.Build(definition, this.Operator, this.Value) is not null);
	}

	/// <inheritdoc />
	public string DisplayText {
		get {
			return this.IsConfigured
				? $"{(this.IsExcluded ? "NOT " : string.Empty)}CustomPropertyId={this.CustomPropertyId} {this.Operator} {this.Value}"
				: $"CustomPropertyId={this.CustomPropertyId}";
		}
	}

	/// <inheritdoc />
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			if (!this.IsConfigured) {
				return null;
			}
			// 削除されたあとも条件が残るのはスマートアルバムだけ。中身が勝手に増えないよう、何も一致しない条件にする。
			// 除外する条件の場合は、除外するファイルがなくなる
			return this.FindDefinition() is { } definition
				? CustomPropertySearch.Build(definition, this.Operator, this.Value, this.IsExcluded) ?? (_ => false)
				: _ => false;
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		return this.FindDefinition() is { } definition
			&& (SearchTextNormalizer.Contains(definition.Name, searchWord)
				|| SearchTextNormalizer.Contains($"{PropertySearchCondition.Prefix}{definition.Name}", searchWord));
	}

	/// <summary>
	/// カスタムプロパティや選択肢が削除されて使えなくなった条件を取り除きます。
	/// </summary>
	/// <param name="conditions">検索条件</param>
	public static void RemoveUnavailable(IList<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (IsUnavailable(conditions[i])) {
				conditions.RemoveAt(i);
			}
		}
	}

	/// <summary>
	/// カスタムプロパティや選択肢が削除されて使えなくなった条件かどうかを判定します。
	/// </summary>
	/// <param name="condition">検索条件</param>
	/// <returns>使えなくなった条件の場合は <c>true</c></returns>
	public static bool IsUnavailable(ISearchCondition condition) {
		return condition is CustomPropertySearchCondition customProperty && !customProperty.IsAvailable();
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new CustomPropertySearchCondition(this._customProperties) {
			CustomPropertyId = this.CustomPropertyId,
			Operator = this.Operator,
			Value = this.Value,
			IsConfigured = this.IsConfigured,
			IsExcluded = isExcluded,
		};
	}

	/// <summary>
	/// 演算子と値を決めた条件を作成します。
	/// </summary>
	/// <param name="searchOperator">演算子</param>
	/// <param name="value">比べる値</param>
	/// <returns>決めた条件</returns>
	public CustomPropertySearchCondition Configure(CustomPropertySearchOperator searchOperator, string value) {
		return new CustomPropertySearchCondition(this._customProperties) {
			CustomPropertyId = this.CustomPropertyId,
			Operator = searchOperator,
			Value = value,
			IsConfigured = true,
			IsExcluded = this.IsExcluded,
		};
	}
}