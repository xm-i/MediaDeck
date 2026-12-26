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
	/// 一覧に出すファイルの数の上限。
	/// </summary>
	public const int MaxCount = 500;

	/// <summary>
	/// 一覧は「履歴」タブを表示したときに読み込むため、ここでは何もしません。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>完了済みのタスク。</returns>
	public override Task Load(CancellationToken cancellationToken = default) {
		return Task.CompletedTask;
	}

	/// <summary>
	/// 最近開いたファイルを、新しい順に <see cref="MaxCount"/> 件まで読み込みます。
	/// SQLite の処理は呼び出したスレッドで行われるため、スレッドプールで実行します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>最近開いたファイル。</returns>
	public Task<IReadOnlyList<RecentlyViewedFile>> ReadRecentFilesAsync(CancellationToken cancellationToken = default) {
		return Task.Run(async () => {
			await using var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
			return await RecentlyViewedFileQuery.ReadAsync(db, MaxCount, cancellationToken).ConfigureAwait(false);
		}, cancellationToken);
	}
}