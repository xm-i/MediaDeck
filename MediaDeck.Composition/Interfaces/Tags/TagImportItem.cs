namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// まとめてファイルに付けるタグ 1 つ分の内容。
/// </summary>
/// <param name="tagName">タグ名</param>
/// <param name="existingTag">既にあるタグ。新しく作る場合は <c>null</c></param>
public sealed class TagImportItem(string tagName, ITagModel? existingTag) {
	/// <summary>
	/// タグ名
	/// </summary>
	public string TagName {
		get;
	} = tagName;

	/// <summary>
	/// 既にあるタグ。新しく作る場合は <c>null</c>
	/// </summary>
	public ITagModel? ExistingTag {
		get;
	} = existingTag;

	/// <summary>
	/// 新しく作るときの親タグ。既にあるタグの親は変えないため、使わない
	/// </summary>
	public TagImportItem? Parent {
		get;
		set;
	}

	/// <summary>
	/// タグを付けるファイルの ID。子タグの親としてだけ作る場合は空
	/// </summary>
	public HashSet<long> MediaItemIds {
		get;
	} = [];
}