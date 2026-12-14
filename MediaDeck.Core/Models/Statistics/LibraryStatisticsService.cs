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

		var mediaTypes = (await items
				.GroupBy(x => x.MediaType)
				.Select(g => new { MediaType = g.Key, Count = g.LongCount(), FileSize = g.Sum(x => x.FileSize) })
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false))
			.Select(x => new MediaTypeStatistics(x.MediaType, x.Count, x.FileSize))
			.OrderByDescending(x => x.Count)
			.ThenBy(x => x.MediaType)
			.ToArray();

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
		var unratedCount = await items.LongCountAsync(x => x.Rate == 0, cancellationToken).ConfigureAwait(false);
		var missingCount = await items.LongCountAsync(x => !x.IsExists, cancellationToken).ConfigureAwait(false);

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
}