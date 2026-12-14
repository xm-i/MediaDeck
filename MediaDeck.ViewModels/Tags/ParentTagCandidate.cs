using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// 親タグ選択の候補。
/// </summary>
/// <param name="Model">候補のタグ</param>
/// <param name="PathText">候補の祖先のパス（「動物 › 哺乳類」）。祖先がない場合は空文字列</param>
public record ParentTagCandidate(ITagModel Model, string PathText) {
	/// <summary>
	/// 候補のタグ名
	/// </summary>
	public string TagName {
		get {
			return this.Model.TagName;
		}
	}

	/// <summary>
	/// 祖先のパスを表示するかどうか
	/// </summary>
	public bool HasPathText {
		get {
			return this.PathText.Length > 0;
		}
	}
}