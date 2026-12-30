namespace MediaDeck.ViewModels;

/// <summary>
/// 検索バー（検索欄の横）に出すボタン。
/// </summary>
/// <param name="HasSort">並べ替えのボタンを出すかどうか。</param>
/// <param name="HasGroup">グループのボタンを出すかどうか。</param>
/// <param name="HasFilter">フィルターのボタンを出すかどうか。</param>
public sealed record SearchBarLayout(bool HasSort, bool HasGroup, bool HasFilter) {
	/// <summary>
	/// ボタンを 1 つでも出すかどうかを取得します。
	/// </summary>
	public bool HasItems {
		get {
			return this.HasSort || this.HasGroup || this.HasFilter;
		}
	}
}