namespace MediaDeck.Composition.Enum;

/// <summary>
/// 場所（住所）リポジトリのツリー表示の並び順を表します。
/// </summary>
public enum AddressRepositorySortOrder {
	/// <summary>
	/// 北から順（代表緯度の降順、同緯度の場合は代表経度の降順・名前順）。
	/// </summary>
	NorthToSouth = 0,

	/// <summary>
	/// 件数の多い順（同数の場合は北から順・名前順）。
	/// </summary>
	Count = 1,

	/// <summary>
	/// 名前順（現在のカルチャでの昇順）。
	/// </summary>
	Name = 2,
}