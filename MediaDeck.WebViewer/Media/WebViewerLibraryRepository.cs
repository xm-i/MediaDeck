using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 絞り込みに使うタグやアルバムの一覧を返すリポジトリ
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerLibraryRepository {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ITagsManager _tagsManager;

	/// <summary>
	/// <see cref="WebViewerLibraryRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	/// <param name="tagsManager">タグマネージャー</param>
	public WebViewerLibraryRepository(IDbContextFactory<MediaDeckDbContext> dbFactory, ITagsManager tagsManager) {
		this._dbFactory = dbFactory;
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

	/// <summary>
	/// すべてのアルバムをパスの順に取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>アルバムの一覧</returns>
	public async Task<IReadOnlyList<WebViewerAlbum>> GetAlbumsAsync(CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var albums = await db.Albums
			.AsNoTracking()
			.Select(x => new WebViewerAlbum(
				x.Path,
				x.MediaItemAlbums.Count(m => m.MediaItem.IsExists && m.MediaItem.MediaType != MediaType.FolderGroup),
				x.SmartSearchConditionJson != null))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return [.. albums.OrderBy(x => x.Path, StringComparer.CurrentCultureIgnoreCase)];
	}
}