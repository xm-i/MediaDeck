using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// キーワードから付けられるタグ。今あるタグか、新しく作るタグを表します。
/// </summary>
/// <param name="name">タグ名</param>
/// <param name="existingTag">今あるタグ。新しく作る場合は <c>null</c></param>
/// <remarks>
/// 1 回の取り込みの中では、キーワードやファイルが違っても、同じタグには同じインスタンスを使う。
/// </remarks>
public sealed class AnnotationTag(string name, ITagModel? existingTag) {
	/// <summary>
	/// タグ名
	/// </summary>
	public string Name {
		get;
	} = name;

	/// <summary>
	/// 今あるタグ。新しく作る場合は <c>null</c>
	/// </summary>
	public ITagModel? ExistingTag {
		get;
	} = existingTag;

	/// <summary>
	/// 新しく作るタグの親にするタグ。今あるタグの親は変えないため、今あるタグの場合は <c>null</c>
	/// </summary>
	public AnnotationTag? Parent {
		get;
		internal set;
	}

	/// <summary>
	/// 新しく作るタグを数えます。一緒に作る上の階層のタグも含みます。
	/// </summary>
	/// <param name="tags">付けることにしたタグ</param>
	/// <returns>タグの数</returns>
	public static int CountNewTags(IEnumerable<AnnotationTag> tags) {
		ArgumentNullException.ThrowIfNull(tags);
		var newTags = new HashSet<AnnotationTag>();
		foreach (var tag in tags) {
			for (var current = tag; current is { ExistingTag: null } && newTags.Add(current); current = current.Parent) {
			}
		}
		return newTags.Count;
	}
}