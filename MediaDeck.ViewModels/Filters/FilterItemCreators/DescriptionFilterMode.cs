namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 説明フィルター作成時に、どの条件で絞り込むかの種類。
/// </summary>
public enum DescriptionFilterMode {
	/// <summary>
	/// 説明に含まれる文字列
	/// </summary>
	Text,

	/// <summary>
	/// 説明が入っているかどうか
	/// </summary>
	Presence
}