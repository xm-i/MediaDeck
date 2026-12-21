namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 位置情報フィルター作成時に、どの条件で絞り込むかの種類。
/// </summary>
public enum LocationFilterMode {
	/// <summary>
	/// 位置情報（座標）を含むか含まないか
	/// </summary>
	Contains,

	/// <summary>
	/// 緯度・経度の範囲
	/// </summary>
	Range
}