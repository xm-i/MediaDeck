namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// サイドバーの「タグ」タブに並べるカテゴリ 1 件と、そのタグ。
/// </summary>
/// <param name="CategoryName">表示するカテゴリ名。</param>
/// <param name="Tags">カテゴリ内のタグ。</param>
/// <param name="CategoryId">カテゴリ ID（未分類の場合は <c>null</c>）。</param>
public sealed record TagRepositoryGroup(string CategoryName, IReadOnlyList<TagRepositoryItem> Tags, int? CategoryId = null) {
	/// <summary>
	/// カテゴリ内のタグ件数を桁区切りで表示する文字列を取得します。
	/// </summary>
	public string TagCountText {
		get {
			return $"{this.Tags.Count:N0}";
		}
	}

	/// <summary>
	/// スクリーンリーダー等のグループ見出し名としてカテゴリ名を返します。
	/// </summary>
	/// <returns>カテゴリ名。</returns>
	public override string ToString() {
		return this.CategoryName;
	}
}