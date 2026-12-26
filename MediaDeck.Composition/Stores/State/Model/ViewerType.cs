namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// ビューワーの種類
/// </summary>
public enum ViewerType {
	/// <summary>
	/// グリッド表示
	/// </summary>
	Wrap,

	/// <summary>
	/// リスト表示
	/// </summary>
	List,

	/// <summary>
	/// 詳細表示
	/// </summary>
	Detail,

	/// <summary>
	/// マップ表示
	/// </summary>
	Map,

	/// <summary>
	/// カレンダー表示
	/// </summary>
	Calendar
}