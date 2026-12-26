using System.Runtime.CompilerServices;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Files.Sort;

namespace MediaDeck.Core.Models.Files.Loaders;

/// <summary>
/// 検索・フィルター・ソート条件に基づき、メディアファイルを読み込むローダークラス
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FilesLoader : DisposableBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	protected FilterSelector? FilterSetter {
		get;
	}
	protected SortSelector? SortSelector {
		get;
	}

	protected GroupSelector? GroupSelector {
		get;
	}

	/// <summary>
	/// フォルダグループ配下のファイルの表示切り替え。<c>null</c> の場合は配下のファイルを除外しない。
	/// </summary>
	protected FolderGroupContentsSelector? FolderGroupContentsSelector {
		get;
	}

	/// <summary>
	/// <see cref="FilesLoader"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FilesLoader(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		SortSelector? sortSelector,
		FilterSelector? filterSetter,
		IMediaItemTypeService mediaItemTypeService)
		: this(dbFactory, sortSelector, filterSetter, mediaItemTypeService, null) {
	}

	/// <summary>
	/// <see cref="FilesLoader"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FilesLoader(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		SortSelector? sortSelector,
		FilterSelector? filterSetter,
		IMediaItemTypeService mediaItemTypeService,
		GroupSelector? groupSelector,
		FolderGroupContentsSelector? folderGroupContentsSelector = null) {
		this._dbFactory = dbFactory;
		this.SortSelector = sortSelector;
		this.FilterSetter = filterSetter;
		this._mediaItemTypeService = mediaItemTypeService;
		this.GroupSelector = groupSelector;
		this.FolderGroupContentsSelector = folderGroupContentsSelector;
	}

	/// <summary>
	/// 検索条件に基づき、IAsyncEnumerable でストリーミング形式でファイルを取得します。
	/// 列挙中のみ DbContext が維持されます。
	/// </summary>
	/// <param name="searchConditions">検索条件</param>
	/// <param name="skip">スキップ件数</param>
	/// <param name="take">取得件数</param>
	/// <param name="maxMediaItemId">
	/// 対象とするメディアアイテム ID の上限。検索開始時点の <see cref="GetMaxMediaItemIdAsync"/> を渡すと、
	/// 追加読み込みの間に登録されたファイルで OFFSET がずれて重複・取りこぼしが起きるのを防げる。
	/// </param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>IMediaItemModelのストリーム</returns>
	public virtual async IAsyncEnumerable<IMediaItemModel> GetFilesStreamAsync(
		IEnumerable<ISearchCondition> searchConditions,
		int? skip = null,
		int? take = null,
		long? maxMediaItemId = null,
		[EnumeratorCancellation] CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var conditions = searchConditions.ToArray();
		var hideFolderGroupContents = await this.ShouldHideFolderGroupContentsAsync(db, conditions, cancellationToken).ConfigureAwait(false);
		var query = this.BuildQuery(db, conditions, maxMediaItemId, hideFolderGroupContents);

		if (skip.HasValue) {
			query = query.Skip(skip.Value);
		}
		if (take.HasValue) {
			query = query.Take(take.Value);
		}

		await foreach (var item in MediaItemListQuery.StreamListItemsAsync(db, query, cancellationToken).ConfigureAwait(false)) {
			yield return this._mediaItemTypeService.CreateMediaItemModelFromRecord(item);
		}
	}

	/// <summary>
	/// 指定したファイルを読み込みます。フィルターは適用しません。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ファイルのモデル。登録されていない場合は <c>null</c></returns>
	public virtual async Task<IMediaItemModel?> GetFileAsync(long mediaItemId, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var query = db.MediaItems.AsNoTracking().Where(x => x.MediaItemId == mediaItemId);
		await foreach (var item in MediaItemListQuery.StreamListItemsAsync(db, query, cancellationToken).ConfigureAwait(false)) {
			return this._mediaItemTypeService.CreateMediaItemModelFromRecord(item);
		}
		return null;
	}

	/// <summary>
	/// 検索条件に基づき、全件数を取得します。
	/// </summary>
	/// <param name="searchConditions">検索条件</param>
	/// <param name="maxMediaItemId">対象とするメディアアイテム ID の上限（<see cref="GetFilesStreamAsync"/> と同じ値を渡す）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>全件数</returns>
	public virtual async Task<int> GetTotalCountAsync(IEnumerable<ISearchCondition> searchConditions, long? maxMediaItemId = null, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var conditions = searchConditions.ToArray();
		var hideFolderGroupContents = await this.ShouldHideFolderGroupContentsAsync(db, conditions, cancellationToken).ConfigureAwait(false);
		return await this.BuildFilteredQuery(db, conditions, maxMediaItemId, hideFolderGroupContents).CountAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 検索条件に基づき、日ごとの件数を集計します。フィルターも適用します。
	/// </summary>
	/// <param name="searchConditions">検索条件</param>
	/// <param name="basis">日付の基準</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>日ごとの件数</returns>
	public virtual async Task<MediaCalendar> GetCalendarAsync(IEnumerable<ISearchCondition> searchConditions, CalendarDateBasis basis, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var conditions = searchConditions.ToArray();
		var hideFolderGroupContents = await this.ShouldHideFolderGroupContentsAsync(db, conditions, cancellationToken).ConfigureAwait(false);
		return await MediaCalendarQuery.ReadAsync(this.BuildFilteredQuery(db, conditions, null, hideFolderGroupContents), basis, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// カレンダーの日に出すサムネイルを取得します。
	/// </summary>
	/// <param name="mediaItemIds">メディアアイテムの ID（1 か月の日数まで）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ID ごとのサムネイル。サムネイルのないファイルは含みません</returns>
	public virtual async Task<IReadOnlyDictionary<long, CalendarThumbnail>> GetCalendarThumbnailsAsync(IReadOnlyCollection<long> mediaItemIds, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await MediaCalendarQuery.ReadThumbnailsAsync(db, mediaItemIds, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 現時点で登録されているメディアアイテム ID の最大値を取得します。
	/// 検索開始時に取得しておき、以降の読み込みの上限にすることで、検索結果を検索開始時点のスナップショットに固定します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ID の最大値。1 件も登録されていない場合は null</returns>
	public virtual async Task<long?> GetMaxMediaItemIdAsync(CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await db.MediaItems.AsNoTracking().MaxAsync(x => (long?)x.MediaItemId, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// フォルダグループ配下のファイルを検索結果から除外するかどうかを判定します。
	/// </summary>
	private Task<bool> ShouldHideFolderGroupContentsAsync(MediaDeckDbContext db, IEnumerable<ISearchCondition> searchConditions, CancellationToken cancellationToken) {
		return this.FolderGroupContentsSelector?.ShouldHideContentsAsync(db, searchConditions, cancellationToken) ?? Task.FromResult(false);
	}

	/// <summary>
	/// 検索条件・フィルター・ID 上限を適用した（並び替え前の）クエリを構築する
	/// </summary>
	private IQueryable<MediaItem> BuildFilteredQuery(MediaDeckDbContext db, IEnumerable<ISearchCondition> searchConditions, long? maxMediaItemId, bool hideFolderGroupContents) {
		IQueryable<MediaItem> query = db
			.MediaItems
			.AsNoTracking()
			.Where(searchConditions);

		if (this.FilterSetter != null) {
			query = query.Where(this.FilterSetter);
		}
		if (hideFolderGroupContents) {
			query = FolderGroupContentsSelector.ExcludeContents(query);
		}
		if (maxMediaItemId is { } maxId) {
			query = query.Where(x => x.MediaItemId <= maxId);
		}
		return query;
	}

	/// <summary>
	/// 検索・フィルター・ソートを適用した IQueryable パイプラインを構築する
	/// </summary>
	private IQueryable<MediaItem> BuildQuery(MediaDeckDbContext db, IEnumerable<ISearchCondition> searchConditions, long? maxMediaItemId, bool hideFolderGroupContents) {
		var query = this.BuildFilteredQuery(db, searchConditions, maxMediaItemId, hideFolderGroupContents);

		IOrderedQueryable<MediaItem>? orderedQuery;
		var groupedQuery = this.GroupSelector?.ApplyGroupOrder(query);
		if (groupedQuery != null) {
			orderedQuery = this.SortSelector != null
				? this.SortSelector.AppendSortConditions(groupedQuery)
				: groupedQuery;
		} else {
			orderedQuery = this.SortSelector?.SetSortConditions(query);
		}

		// ソートキーが同値の行の順序は SQLite では不定のため、ID で順序を確定させる。
		// 確定させないと OFFSET による追加読み込みで同じファイルの重複や取りこぼしが起きる。
		return orderedQuery?.ThenBy(x => x.MediaItemId) ?? query.OrderBy(x => x.MediaItemId);
	}
}