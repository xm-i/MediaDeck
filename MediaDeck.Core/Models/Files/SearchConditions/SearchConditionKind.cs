namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索条件の種類。検索欄のトークンやサジェストでアイコンを出し分けるために使う。
/// </summary>
public enum SearchConditionKind {
	/// <summary>単語</summary>
	Word,
	/// <summary>タグ</summary>
	Tag,
	/// <summary>フォルダ</summary>
	Folder,
	/// <summary>アルバム</summary>
	Album,
	/// <summary>場所（住所）</summary>
	Address,
	/// <summary>地図の範囲</summary>
	GeoBounds,
	/// <summary>カレンダーの期間</summary>
	CalendarPeriod,
	/// <summary>プロパティ比較</summary>
	Property,
	/// <summary>カスタムプロパティ</summary>
	CustomProperty,
	/// <summary>メタデータ</summary>
	Metadata,
	/// <summary>その他</summary>
	Other,
}