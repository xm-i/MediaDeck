using MediaDeck.Composition.Database;
using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアアイテムのメタデータを 1 件ずつ DB から読み込むクラス。
/// </summary>
/// <param name="dbFactory">データベースコンテキストファクトリー</param>
[Inject(InjectServiceLifetime.Transient)]
public class MediaItemMetadataReader(IDbContextFactory<MediaDeckDbContext> dbFactory) {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;

	/// <summary>
	/// 指定したメディアアイテムのメタデータを読み込みます。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>メタデータ。登録されていない場合やメタデータがない場合は null</returns>
	public async Task<MediaMetadata?> ReadAsync(long mediaItemId, CancellationToken cancellationToken = default) {
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで読む
		return await Task.Run(async () => {
			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
			return await db.MediaItems
				.AsNoTracking()
				.Where(x => x.MediaItemId == mediaItemId)
				.Select(x => x.Metadata)
				.FirstOrDefaultAsync(cancellationToken);
		}, cancellationToken);
	}
}