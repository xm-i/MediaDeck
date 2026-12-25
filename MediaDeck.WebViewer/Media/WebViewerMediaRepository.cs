using System.Linq.Expressions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.Core.Models.Tags;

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

	/// <summary>
	/// 絞り込みに使うタグの数の上限
	/// </summary>
	public const int MaxTagCount = 10;

	/// <summary>
	/// 並べ替えのキーの数の上限
	/// </summary>
	public const int MaxSortKeyCount = 10;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ISearchConditionSerializer _searchConditionSerializer;

	/// <summary>
	/// <see cref="WebViewerMediaRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	/// <param name="searchConditionSerializer">スマートアルバムの検索条件を読むサービス</param>
	public WebViewerMediaRepository(IDbContextFactory<MediaDeckDbContext> dbFactory, ISearchConditionSerializer searchConditionSerializer) {
		this._dbFactory = dbFactory;
		this._searchConditionSerializer = searchConditionSerializer;
	}

	/// <summary>
	/// 条件に一致するメディアアイテムを、指定した並べ替えの順（既定は登録日時の新しい順）に取得します。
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
		if (!string.IsNullOrEmpty(request.FolderPath)) {
			query = query.Where(new FolderSearchCondition { FolderPath = request.FolderPath, IncludeSubDirectories = true }.WherePredicate!);
		}
		if (!string.IsNullOrEmpty(request.AlbumPath)
			&& await this.CreateAlbumPredicateAsync(db, request.AlbumPath, cancellationToken).ConfigureAwait(false) is { } albumPredicate) {
			query = query.Where(albumPredicate);
		}
		if (request.MinRate > 0) {
			query = query.Where(x => x.Rate >= request.MinRate);
		}
		foreach (var condition in request.FilterConditions) {
			query = query.Where(condition);
		}
		foreach (var tagIds in await GetTagConditionsAsync(db, request.TagIds, cancellationToken).ConfigureAwait(false)) {
			query = query.Where(x => x.MediaItemTags.Any(t => tagIds.Contains(t.TagId)));
		}

		var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
		var items = await SelectRecords(ApplySort(query, request)
				.Skip(Math.Max(0, request.Skip))
				.Take(Math.Clamp(request.Take, 1, MaxTake)))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		return new(totalCount, maxId, items);
	}

	/// <summary>
	/// アルバムで絞り込む条件式を作ります。スマートアルバムは、アプリ本体と同じく保存した検索条件で探します。
	/// </summary>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="albumPath">アルバムのパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>条件式。スマートアルバムに絞り込む条件がない場合は <c>null</c></returns>
	private async Task<Expression<Func<MediaItem, bool>>?> CreateAlbumPredicateAsync(MediaDeckDbContext db, string albumPath, CancellationToken cancellationToken) {
		var smartConditionJson = await db.Albums
			.AsNoTracking()
			.Where(x => x.Path == albumPath)
			.Select(x => x.SmartSearchConditionJson)
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		return smartConditionJson == null
			? new AlbumSearchCondition { AlbumPath = albumPath, IncludeSubAlbums = true }.WherePredicate
			: SearchConditionRows.BuildPredicate(this._searchConditionSerializer.Deserialize(smartConditionJson));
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
	/// 指定した ID のメディアアイテムの詳しい情報を取得します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>詳しい情報。見つからない場合は <c>null</c></returns>
	public async Task<WebViewerMediaInfo?> FindInfoAsync(long mediaItemId, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var item = await db.MediaItems
			.AsNoTracking()
			.Where(x => x.MediaItemId == mediaItemId)
			.Select(x => new {
				x.DirectoryPath,
				x.TakenTime,
				x.ModifiedTime,
				x.CameraMake,
				x.CameraModel,
				x.LensModel,
				x.Rate,
				Tags = x.MediaItemTags.Select(t => t.Tag.TagName).ToList()
			})
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		if (item == null) {
			return null;
		}
		return new WebViewerMediaInfo(
			item.DirectoryPath,
			item.TakenTime,
			item.ModifiedTime,
			CreateCameraName(item.CameraMake, item.CameraModel),
			string.IsNullOrWhiteSpace(item.LensModel) ? null : item.LensModel.Trim(),
			Math.Max(0, item.Rate),
			[.. item.Tags.Order(StringComparer.CurrentCultureIgnoreCase)]);
	}

	/// <summary>
	/// 指定した ID の動画の、保存済みの再生位置を取得します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>再生位置。見つからない場合や動画でない場合は <c>null</c></returns>
	public async Task<WebViewerStoredPlayback?> FindPlaybackAsync(long mediaItemId, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await db.MediaItems
			.AsNoTracking()
			.Where(x => x.MediaItemId == mediaItemId && x.MediaType == MediaType.Video)
			.Select(x => new WebViewerStoredPlayback(
				x.VideoFile != null ? x.VideoFile.ResumeTime : null,
				x.VideoFile != null ? x.VideoFile.Duration : null))
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <summary>
	/// カメラのメーカーと機種から表示名を作ります。機種にメーカー名が含まれている場合は重ねて書きません。
	/// </summary>
	/// <param name="make">メーカー</param>
	/// <param name="model">機種</param>
	/// <returns>表示名。どちらも分からない場合は <c>null</c></returns>
	internal static string? CreateCameraName(string? make, string? model) {
		var trimmedMake = make?.Trim() ?? string.Empty;
		var trimmedModel = model?.Trim() ?? string.Empty;
		var name = trimmedModel.StartsWith(trimmedMake, StringComparison.OrdinalIgnoreCase)
			? trimmedModel
			: $"{trimmedMake} {trimmedModel}".Trim();
		return name.Length > 0 ? name : null;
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
	/// 絞り込むタグごとに、そのタグ自身と子孫タグの ID の一覧を求めます。
	/// </summary>
	/// <remarks>
	/// アプリ本体のタグ検索と同じく、子孫タグ（子・孫…）が付いたものも対象にします。
	/// </remarks>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="tagIds">絞り込むタグの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>タグごとの ID の一覧（AND で結ぶ）</returns>
	private static async Task<List<int[]>> GetTagConditionsAsync(MediaDeckDbContext db, IReadOnlyList<int> tagIds, CancellationToken cancellationToken) {
		var targets = tagIds.Distinct().Take(MaxTagCount).ToArray();
		if (targets.Length == 0) {
			return [];
		}
		var parentIds = await db.Tags
			.AsNoTracking()
			.Select(x => new { x.TagId, x.ParentTagId })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var pairs = parentIds.Select(x => (x.TagId, x.ParentTagId)).ToArray();
		return [.. targets.Select(x => TagHierarchy.GetSelfAndDescendantIds(pairs, x).ToArray())];
	}

	/// <summary>
	/// 並べ替えを適用します。最後にメディアアイテム ID で並べ、同じ値どうしでもページをまたいで並びが変わらないようにします。
	/// </summary>
	/// <param name="query">メディアアイテムのクエリ</param>
	/// <param name="request">検索条件</param>
	/// <returns>並べ替えたクエリ</returns>
	internal static IOrderedQueryable<MediaItem> ApplySort(IQueryable<MediaItem> query, WebViewerSearchRequest request) {
		var reverse = request.Reverse;
		var sortItems = request.Sort
			.Take(MaxSortKeyCount)
			.Select(x => SortItemFactory.Create(new SortItemObject { SortItemKey = x.Key, Direction = x.Direction }, request.Seed))
			.ToArray();
		if (sortItems.Length == 0) {
			return reverse
				? query.OrderBy(x => x.RegisteredTime).ThenBy(x => x.MediaItemId)
				: query.OrderByDescending(x => x.RegisteredTime).ThenByDescending(x => x.MediaItemId);
		}
		var ordered = sortItems[0].ApplySort(query, reverse);
		foreach (var sortItem in sortItems.Skip(1)) {
			ordered = sortItem.ApplyThenBySort(ordered, reverse);
		}
		return reverse ? ordered.ThenByDescending(x => x.MediaItemId) : ordered.ThenBy(x => x.MediaItemId);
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