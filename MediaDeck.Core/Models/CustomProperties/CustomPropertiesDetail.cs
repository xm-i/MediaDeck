namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// 選択中のファイルに入っている、カスタムプロパティの値の集計
/// </summary>
/// <param name="MediaItemIds">選択中のファイルの ID</param>
/// <param name="Properties">カスタムプロパティごとの集計（並び順）。値の入っていないものも含む</param>
public sealed record CustomPropertiesDetail(IReadOnlyList<long> MediaItemIds, IReadOnlyList<CustomPropertyDetail> Properties) {
	/// <summary>
	/// 何も選択していない状態
	/// </summary>
	public static CustomPropertiesDetail Empty {
		get;
	} = new([], []);
}