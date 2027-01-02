namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// タグフィルター作成時に、どの条件で絞り込むかの種類。
/// </summary>
public enum TagFilterMode {
	/// <summary>
	/// 指定したタグ
	/// </summary>
	Tag,

	/// <summary>
	/// タグが 1 つでも付いているかどうか
	/// </summary>
	Presence
}