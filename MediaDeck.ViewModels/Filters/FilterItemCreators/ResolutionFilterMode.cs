namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 解像度フィルター作成時に、どの条件で絞り込むかの種類。
/// </summary>
public enum ResolutionFilterMode {
	/// <summary>
	/// 幅と高さ
	/// </summary>
	Size,

	/// <summary>
	/// 向き（横長・縦長・正方形）
	/// </summary>
	Orientation
}