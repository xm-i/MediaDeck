using MediaDeck.Composition.Database;

namespace MediaDeck.Core.Models.Files.ViewHistory;

/// <summary>
/// 最近開いたファイルを、開いた記録の ID の降順（新しい順）に読み込むクエリ。
/// </summary>
internal static class RecentlyViewedFileQuery {
	/// <summary>
	/// 最近開いたファイルを読み込みます。同じファイルを何度も開いた場合は、最後の記録の 1 件だけを返します。
	/// </summary>
	/// <remarks>
	/// 記録を主キーの順に新しいほうからたどり、必要な数が見つかったところで読むのをやめるため、続きを読むときも全件は読みません。
	/// 件数ではなく ID を目印にするので、続きを読むまでに記録が増えても、重複や抜けは起きません。
	/// </remarks>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="beforeViewHistoryId">この記録より古いものを読み込みます。先頭から読み込む場合は <c>null</c>。</param>
	/// <param name="maxCount">読み込むファイルの数の上限。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>最近開いたファイル。</returns>
	public static async Task<IReadOnlyList<RecentlyViewedFile>> ReadAsync(MediaDeckDbContext db, long? beforeViewHistoryId, int maxCount, CancellationToken cancellationToken) {
		var views = db.MediaItemViewHistories.AsNoTracking();
		if (beforeViewHistoryId is { } beforeId) {
			views = views.Where(x => x.MediaItemViewHistoryId < beforeId);
		}
		return await views
			.Where(x => !db.MediaItemViewHistories.Any(newer => newer.MediaItemId == x.MediaItemId && newer.MediaItemViewHistoryId > x.MediaItemViewHistoryId))
			.OrderByDescending(x => x.MediaItemViewHistoryId)
			.Take(maxCount)
			.Select(x => new RecentlyViewedFile(x.MediaItemViewHistoryId, x.MediaItemId, x.MediaItem.FilePath, x.ViewedTime, x.MediaItem.ThumbnailFileName, x.MediaItem.ThumbnailSize))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}
}