namespace MediaDeck.Composition.Enum;

/// <summary>
/// タグリポジトリのタグ一覧の並び順を表します。
/// </summary>
public enum TagRepositorySortOrder {
	/// <summary>
	/// 使用数の多い順（同数の場合は名前順）。
	/// </summary>
	Count = 0,

	/// <summary>
	/// 名前順（読み仮名がある場合は読み仮名を優先）。
	/// </summary>
	Name = 1,
}