using MediaDeck.Composition.Database;
using MediaDeck.Core.Models.Files.ViewHistory;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// 左ペインの「履歴」タブ用のリポジトリ。最近開いたファイルを読み込みます。
/// </summary>
/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
[Inject(InjectServiceLifetime.Scoped)]
public class ViewHistoryRepository(IDbContextFactory<MediaDeckDbContext> dbFactory) : RepositoryBase {
	/// <summary>
	/// 一覧は「履歴」タブを表示したときに読み込むため、ここでは何もしません。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>完了済みのタスク。</returns>
	public override Task Load(CancellationToken cancellationToken = default) {
		return Task.CompletedTask;
	}

	/// <summary>
	/// 最近開いたファイルを、新しい順に読み込みます。
	/// SQLite の処理は呼び出したスレッドで行われるため、スレッドプールで実行します。
	/// </summary>
	/// <param name="beforeViewHistoryId">この記録より古いものを読み込みます。先頭から読み込む場合は <c>null</c>。</param>
	/// <param name="maxCount">読み込むファイルの数の上限。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>最近開いたファイル。</returns>
	public Task<IReadOnlyList<RecentlyViewedFile>> ReadRecentFilesAsync(long? beforeViewHistoryId, int maxCount, CancellationToken cancellationToken = default) {
		return Task.Run(async () => {
			await using var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
			return await RecentlyViewedFileQuery.ReadAsync(db, beforeViewHistoryId, maxCount, cancellationToken).ConfigureAwait(false);
		}, cancellationToken);
	}
}