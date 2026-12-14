namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// サイドバーの「タグ」タブに並べるカテゴリ 1 件と、そのタグ。
/// </summary>
/// <param name="CategoryName">表示するカテゴリ名。</param>
/// <param name="Tags">カテゴリ内のタグ（使用数の多い順）。</param>
public sealed record TagRepositoryGroup(string CategoryName, IReadOnlyList<TagRepositoryItem> Tags) {
	/// <summary>
	/// スクリーンリーダー等のグループ見出し名としてカテゴリ名を返します。
	/// </summary>
	/// <returns>カテゴリ名。</returns>
	public override string ToString() {
		return this.CategoryName;
	}
}