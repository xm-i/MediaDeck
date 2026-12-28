using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアアイテムのお気に入りをまとめて変更するクラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MediaItemFavoriteEditor {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;

	/// <summary>
	/// <see cref="MediaItemFavoriteEditor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	public MediaItemFavoriteEditor(IDbContextFactory<MediaDeckDbContext> dbFactory, IDatabaseWriteCoordinator databaseWriteCoordinator) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 指定したファイルすべてを、お気に入りに追加するか、お気に入りから外します。途中で失敗した場合は、どのファイルも変わりません。
	/// </summary>
	/// <param name="files">対象のファイル。DB への保存が終わってから値を書き換え、変更を通知します。</param>
	/// <param name="isFavorite">お気に入りに追加する場合は <c>true</c>、外す場合は <c>false</c></param>
	/// <returns>保存と画面への反映の完了を表すタスク</returns>
	public async Task SetFavoriteAsync(IReadOnlyCollection<IMediaItemModel> files, bool isFavorite) {
		ArgumentNullException.ThrowIfNull(files);
		if (files.Count == 0) {
			return;
		}

		var ids = files.Select(x => x.Id).ToArray();
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで保存する。
		// モデルの変更通知は画面が直接受け取るので、保存のあとは呼び出し元のコンテキストに戻る
		await Task.Run(() => this.SaveAsync(ids, isFavorite));

		// 通知を受けた側が集計し直しても途中の値にならないよう、すべて書き換えてから通知する
		foreach (var file in files) {
			file.IsFavorite = isFavorite;
		}
		foreach (var file in files) {
			file.NotifyChanged();
		}
		FileNotifications.FavoritesUpdated.OnNext(files);
	}

	/// <summary>
	/// お気に入りかどうかを 1 つのトランザクションで DB に保存します。
	/// </summary>
	/// <param name="ids">対象のメディアアイテムの ID 一覧</param>
	/// <param name="isFavorite">お気に入りかどうか</param>
	/// <returns>保存の完了を表すタスク</returns>
	private async Task SaveAsync(long[] ids, bool isFavorite) {
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId))
					.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsFavorite, isFavorite), ct);
			}
			await transaction.CommitAsync(ct);
		});
	}
}