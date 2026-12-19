using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// Web ビューア向けにメディアアイテムを検索・取得するリポジトリ
/// </summary>
/// <remarks>
/// キーワード検索はアプリ本体と同じ <see cref="WordSearchCondition"/> を使い、一覧表示に必要な列だけを読み込みます。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerMediaRepository {
	/// <summary>
	/// 1 回に取得できる件数の上限
	/// </summary>
	public const int MaxTake = 200;

	/// <summary>
	/// キーワードとして扱う語の数の上限
	/// </summary>
	public const int MaxKeywordCount = 10;

	/// <summary>
	/// キーワード 1 語の長さの上限
	/// </summary>
	public const int MaxKeywordLength = 100;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;

	/// <summary>
	/// <see cref="WebViewerMediaRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	public WebViewerMediaRepository(IDbContextFactory<MediaDeckDbContext> dbFactory) {
		this._dbFactory = dbFactory;
	}

	/// <summary>
	/// 条件に一致するメディアアイテムを、登録日時の新しい順に取得します。
	/// </summary>
	/// <remarks>
	/// ブラウザで開けないフォルダグループと、存在しないファイルは対象外にします。
	/// </remarks>
	/// <param name="request">検索条件</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>検索結果</returns>
	public async Task<WebViewerSearchResult> SearchAsync(WebViewerSearchRequest request, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		var maxMediaItemId = request.MaxMediaItemId
			?? await db.MediaItems.AsNoTracking().MaxAsync(x => (long?)x.MediaItemId, cancellationToken).ConfigureAwait(false);
		if (maxMediaItemId is not { } maxId) {
			return new(0, null, []);
		}

		var query = db.MediaItems
			.AsNoTracking()
			.Where(CreateKeywordConditions(request.Keyword))
			.Where(x => x.IsExists && x.MediaType != MediaType.FolderGroup && x.MediaItemId <= maxId);
		if (request.MediaType is { } mediaType) {
			query = query.Where(x => x.MediaType == mediaType);
		}

		var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
		var items = await SelectRecords(query
				.OrderByDescending(x => x.RegisteredTime)
				.ThenByDescending(x => x.MediaItemId)
				.Skip(Math.Max(0, request.Skip))
				.Take(Math.Clamp(request.Take, 1, MaxTake)))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		return new(totalCount, maxId, items);
	}

	/// <summary>
	/// 指定した ID のメディアアイテムを取得します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>メディアアイテム。見つからない場合は <c>null</c></returns>
	public async Task<WebViewerMediaRecord?> FindAsync(long mediaItemId, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await SelectRecords(db.MediaItems.AsNoTracking().Where(x => x.MediaItemId == mediaItemId))
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <summary>
	/// キーワードを空白で区切り、語ごとの検索条件（AND）を生成します。
	/// </summary>
	/// <param name="keyword">キーワード</param>
	/// <returns>検索条件。キーワードがない場合は空</returns>
	internal static ISearchCondition[] CreateKeywordConditions(string? keyword) {
		if (string.IsNullOrWhiteSpace(keyword)) {
			return [];
		}
		return keyword
			.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Where(x => x.Length <= MaxKeywordLength)
			.Distinct(StringComparer.Ordinal)
			.Take(MaxKeywordCount)
			.Select(ISearchCondition (x) => new WordSearchCondition { Word = x })
			.ToArray();
	}

	/// <summary>
	/// 一覧表示に必要な列だけを読み込むよう射影します。
	/// </summary>
	/// <param name="query">メディアアイテムのクエリ</param>
	/// <returns>射影したクエリ</returns>
	private static IQueryable<WebViewerMediaRecord> SelectRecords(IQueryable<MediaItem> query) {
		return query.Select(x => new WebViewerMediaRecord(
			x.MediaItemId,
			x.MediaType,
			x.FilePath,
			x.Width,
			x.Height,
			x.FileSize,
			x.VideoFile != null ? x.VideoFile.Duration : null,
			x.ModifiedTime,
			x.ThumbnailFileName,
			x.ThumbnailSize,
			x.LargeThumbnailSize));
	}
}