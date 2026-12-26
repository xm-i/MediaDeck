using MediaDeck.Composition.Database;

namespace MediaDeck.Core.Models.Files.ViewHistory;

/// <summary>
/// 最近開いたファイルを、開いた日時の新しい順に読み込むクエリ。
/// </summary>
internal static class RecentlyViewedFileQuery {
	/// <summary>
	/// 最近開いたファイルを読み込みます。同じファイルを何度も開いた場合は、最後に開いた日時の 1 件だけを返します。
	/// </summary>
	/// <remarks>
	/// ファイルの表には最後に開いた日時の索引がなく、並べ替えると全件を読むことになります。
	/// 代わりに、開いた記録を索引の順に新しいほうからたどり、必要な数のファイルが見つかったところで読むのをやめます。
	/// </remarks>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="maxCount">読み込むファイルの数の上限。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>最近開いたファイル。</returns>
	public static async Task<IReadOnlyList<RecentlyViewedFile>> ReadAsync(MediaDeckDbContext db, int maxCount, CancellationToken cancellationToken) {
		var views = await ReadLatestViewsAsync(db, maxCount, cancellationToken).ConfigureAwait(false);
		var ids = views.Select(x => x.MediaItemId).ToArray();
		var files = await db.MediaItems
			.AsNoTracking()
			.Where(x => ids.Contains(x.MediaItemId))
			.Select(x => new { x.MediaItemId, x.FilePath, x.ThumbnailFileName, x.ThumbnailSize })
			.ToDictionaryAsync(x => x.MediaItemId, cancellationToken)
			.ConfigureAwait(false);

		var result = new List<RecentlyViewedFile>(views.Count);
		foreach (var (mediaItemId, viewedTime) in views) {
			// 記録を読んだあとに登録が削除されたファイルは出さない
			if (files.TryGetValue(mediaItemId, out var file)) {
				result.Add(new RecentlyViewedFile(mediaItemId, file.FilePath, viewedTime, file.ThumbnailFileName, file.ThumbnailSize));
			}
		}
		return result;
	}

	/// <summary>
	/// ファイルごとに最後に開いた日時を、新しい順に読み込みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="maxCount">読み込むファイルの数の上限。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ファイルの ID と、最後に開いた日時。</returns>
	private static async Task<List<(long MediaItemId, DateTime ViewedTime)>> ReadLatestViewsAsync(MediaDeckDbContext db, int maxCount, CancellationToken cancellationToken) {
		var latestViews = new List<(long MediaItemId, DateTime ViewedTime)>();
		var foundIds = new HashSet<long>();
		var views = db.MediaItemViewHistories
			.AsNoTracking()
			.OrderByDescending(x => x.ViewedTime)
			.ThenByDescending(x => x.MediaItemId)
			.Select(x => new { x.MediaItemId, x.ViewedTime })
			.AsAsyncEnumerable();
		await foreach (var view in views.WithCancellation(cancellationToken).ConfigureAwait(false)) {
			if (!foundIds.Add(view.MediaItemId)) {
				continue;
			}
			latestViews.Add((view.MediaItemId, view.ViewedTime));
			if (latestViews.Count == maxCount) {
				break;
			}
		}
		return latestViews;
	}
}