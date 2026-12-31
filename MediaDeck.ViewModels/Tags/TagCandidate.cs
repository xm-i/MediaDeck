using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// 入力した文字からタグを 1 つ選ぶ欄（親タグ、統合先のタグ）に出す候補。
/// </summary>
/// <param name="Model">候補のタグ</param>
/// <param name="PathText">候補の祖先のパス（「動物 › 哺乳類」）。祖先がない場合は空文字列</param>
public record TagCandidate(ITagModel Model, string PathText) {
	/// <summary>
	/// 一度に出す候補の最大件数
	/// </summary>
	private const int MaxCount = 20;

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

	/// <summary>
	/// 名前・読み・エイリアスが入力した文字に一致するタグを、よく使われている順に候補として取得します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="text">入力した文字。空の場合はすべてのタグに一致する</param>
	/// <param name="predicate">候補にできるタグかどうか</param>
	/// <returns>候補のタグ</returns>
	public static IReadOnlyList<TagCandidate> Find(ITagsManager tagsManager, string? text, Func<ITagModel, bool> predicate) {
		ArgumentNullException.ThrowIfNull(tagsManager);
		ArgumentNullException.ThrowIfNull(predicate);
		var filter = text?.Trim() ?? string.Empty;
		return [.. tagsManager.Tags
			.Where(x => filter.Length == 0 || x.MatchesFilter(filter, out _))
			.Where(predicate)
			.OrderByDescending(x => x.UsageCount.Value)
			.Take(MaxCount)
			.Select(x => new TagCandidate(x, string.Join(" › ", tagsManager.GetAncestorTags(x).Reverse().Select(a => a.TagName))))];
	}
}