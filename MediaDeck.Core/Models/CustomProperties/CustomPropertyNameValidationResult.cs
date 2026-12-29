namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティや選択肢の名前を調べた結果
/// </summary>
public enum CustomPropertyNameValidationResult {
	/// <summary>
	/// 使える
	/// </summary>
	Valid,

	/// <summary>
	/// 空
	/// </summary>
	Empty,

	/// <summary>
	/// 同じ名前がある
	/// </summary>
	Duplicate,
}