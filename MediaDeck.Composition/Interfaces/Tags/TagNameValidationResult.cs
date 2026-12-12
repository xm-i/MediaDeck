namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// タグ名の検証結果を表します。
/// </summary>
public enum TagNameValidationResult {
	/// <summary>
	/// 使用できる名前
	/// </summary>
	Valid,

	/// <summary>
	/// 空、または空白のみの名前
	/// </summary>
	Empty,

	/// <summary>
	/// 他のタグと同じ名前
	/// </summary>
	Duplicate
}