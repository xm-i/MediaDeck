namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// ファイル存在フィルター作成時に、どの条件で絞り込むかの種類。
/// </summary>
public enum ExistsFilterMode {
	/// <summary>
	/// ファイルが存在するかどうか
	/// </summary>
	Existence,

	/// <summary>
	/// ファイルを読み込めたかどうか
	/// </summary>
	HealthStatus
}