using MediaDeck.Composition.Database;

namespace MediaDeck.Core.Models.Statistics;

/// <summary>
/// ライブラリの統計（種類別の件数と容量、撮影年別の件数、タグの使用回数、整理が済んでいないアイテム数）を集計するクラス。
/// </summary>
/// <param name="dbFactory">DB コンテキストファクトリー。</param>
[Inject(InjectServiceLifetime.Transient)]
public class LibraryStatisticsService(IDbContextFactory<MediaDeckDbContext> dbFactory) {
	/// <summary>
	/// 使用回数ランキングに出すタグの数。
	/// </summary>
	public const int TopTagCount = 30;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;

	/// <summary>
	/// 統計を集計します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>統計。</returns>
	public async Task<LibraryStatistics> GetAsync(CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var items = db.MediaItems.AsNoTracking();

		var (mediaTypes, missingCount) = await GetMediaTypeBreakdownAsync(db, cancellationToken).ConfigureAwait(false);

		var takenYears = (await items
				.Where(x => x.TakenTime != null)
				.GroupBy(x => x.TakenTime!.Value.Year)
				.Select(g => new { Year = g.Key, Count = g.LongCount() })
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false))
			.Select(x => new YearStatistics(x.Year, x.Count))
			.OrderByDescending(x => x.Year)
			.ToArray();
		var noTakenTimeCount = await items.LongCountAsync(x => x.TakenTime == null, cancellationToken).ConfigureAwait(false);

		var topTags = (await db.Tags.AsNoTracking()
				.Select(t => new { t.TagId, t.TagName, Count = t.MediaItemTags.LongCount() })
				.Where(x => x.Count > 0)
				.OrderByDescending(x => x.Count)
				.ThenBy(x => x.TagName)
				.Take(TopTagCount)
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false))
			.Select(x => new TagUsageStatistics(x.TagId, x.TagName, x.Count))
			.ToArray();

		var untaggedCount = await items.LongCountAsync(x => !x.MediaItemTags.Any(), cancellationToken).ConfigureAwait(false);
		// 未評価は -1 で保存され、0 のものもあるため、1 未満をすべて未評価とする（RateDisplayUtility.IsUnrated と同じ判定）
		var unratedCount = await items.LongCountAsync(x => x.Rate < 1, cancellationToken).ConfigureAwait(false);

		return new LibraryStatistics(
			mediaTypes.Sum(x => x.Count),
			mediaTypes.Sum(x => x.FileSize),
			mediaTypes,
			takenYears,
			noTakenTimeCount,
			topTags,
			untaggedCount,
			unratedCount,
			missingCount);
	}

	/// <summary>
	/// プライバシーに配慮したライブラリ概要統計（数値のみ）を軽量なクエリで集計します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ライブラリ概要統計。</returns>
	public async Task<LibraryOverviewStatistics> GetOverviewAsync(CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		var (mediaTypes, missingCount) = await GetMediaTypeBreakdownAsync(db, cancellationToken).ConfigureAwait(false);
		var tagCount = await db.Tags.AsNoTracking().LongCountAsync(cancellationToken).ConfigureAwait(false);
		var tagCategoryCount = await db.TagCategories.AsNoTracking().LongCountAsync(cancellationToken).ConfigureAwait(false);
		var albumCounts = await db.Albums.AsNoTracking()
			.GroupBy(x => x.SmartSearchConditionJson != null)
			.Select(g => new { IsSmart = g.Key, Count = g.LongCount() })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var albumCount = albumCounts.Sum(x => x.Count);
		var smartAlbumCount = albumCounts.Where(x => x.IsSmart).Sum(x => x.Count);

		return new LibraryOverviewStatistics(
			mediaTypes.Sum(x => x.Count),
			mediaTypes.Sum(x => x.FileSize),
			mediaTypes,
			missingCount,
			tagCount,
			tagCategoryCount,
			albumCount,
			smartAlbumCount);
	}

	/// <summary>
	/// メディア種別ごとの件数・合計容量と、実ファイルが見つからないアイテム数を 1 クエリで集計します。
	/// </summary>
	/// <param name="db">DB コンテキスト。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>種類別の統計配列と、実ファイル欠損件数。</returns>
	private static async Task<(MediaTypeStatistics[] MediaTypes, long MissingCount)> GetMediaTypeBreakdownAsync(
		MediaDeckDbContext db,
		CancellationToken cancellationToken) {
		var rows = await db.MediaItems.AsNoTracking()
			.GroupBy(x => x.MediaType)
			.Select(g => new {
				MediaType = g.Key,
				Count = g.LongCount(),
				FileSize = g.Sum(x => x.FileSize),
				MissingCount = g.Sum(x => x.IsExists ? 0L : 1L),
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var mediaTypes = rows
			.Select(x => new MediaTypeStatistics(x.MediaType, x.Count, x.FileSize))
			.OrderByDescending(x => x.Count)
			.ThenBy(x => x.MediaType)
			.ToArray();
		var missingCount = rows.Sum(x => x.MissingCount);

		return (mediaTypes, missingCount);
	}
}