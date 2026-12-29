namespace MediaDeck.Composition.Enum;

/// <summary>
/// カスタムプロパティの検索に使う演算子。検索条件に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum CustomPropertySearchOperator {
	/// <summary>と等しい</summary>
	Equal = 0,

	/// <summary>より大きい（日付はより後）</summary>
	GreaterThan = 1,

	/// <summary>以上（日付は以降）</summary>
	GreaterThanOrEqual = 2,

	/// <summary>以下（日付は以前）</summary>
	LessThanOrEqual = 3,

	/// <summary>より小さい（日付はより前）</summary>
	LessThan = 4,

	/// <summary>を含む</summary>
	Contains = 5,

	/// <summary>値が入っている</summary>
	HasValue = 6,

	/// <summary>値が入っていない</summary>
	HasNoValue = 7
}