using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 絞り込みに使うタグなどの一覧を返すリポジトリ
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerLibraryRepository {
	private readonly ITagsManager _tagsManager;

	/// <summary>
	/// <see cref="WebViewerLibraryRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	public WebViewerLibraryRepository(ITagsManager tagsManager) {
		this._tagsManager = tagsManager;
	}

	/// <summary>
	/// すべてのタグを名前の順に取得します。
	/// </summary>
	/// <returns>タグの一覧</returns>
	public IReadOnlyList<WebViewerTag> GetTags() {
		// アプリ本体の UI スレッドで変更される一覧のため、先に複製してから読む
		return [.. this._tagsManager.Tags.ToArray()
			.OrderBy(x => x.TagName, StringComparer.CurrentCultureIgnoreCase)
			.Select(x => new WebViewerTag(x.TagId, x.TagName, x.ParentTagId, x.UsageCount.Value))];
	}
}