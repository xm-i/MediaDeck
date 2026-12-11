using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// ファイルの管理を行うクラス
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FilesManager {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// FilesManagerクラスの新しいインスタンスを初期化
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	public FilesManager(IDbContextFactory<MediaDeckDbContext> dbFactory, AppNotificationDispatcher notificationDispatcher, IDatabaseWriteCoordinator databaseWriteCoordinator, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this._dbFactory = dbFactory;
		this._notificationDispatcher = notificationDispatcher;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 指定されたファイルをデータベースから削除し、完了通知を発行
	/// </summary>
	/// <param name="fileModels">削除するファイルモデルのコレクション</param>
	public async Task RemoveFilesAsync(IEnumerable<IMediaItemModel> fileModels) {
		var ids = fileModels.Select(x => x.Id).ToArray();
		var removedCount = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var deleteQuery = db
					.MediaItems
					.Where(x => ids.Contains(x.MediaItemId));
			var targetFiles = await deleteQuery.ToListAsync(ct);

			if (targetFiles.Count == 0) {
				return 0;
			}

			await deleteQuery.ExecuteDeleteAsync(ct);

			var folderGroups = targetFiles.Where(x => x.MediaType == MediaType.FolderGroup).Select(fg => fg.FilePath).ToArray();
			if (folderGroups.Length > 0) {
				var targets = await db.MediaItems.Where(x => folderGroups.Any(fg => fg == x.DirectoryPath || x.DirectoryPath.StartsWith(fg + Path.DirectorySeparatorChar))).ToArrayAsync(ct);
				foreach (var target in targets) {
					target.IsUnderFolderGroup = await db.MediaItems.AnyAsync(fg => target.DirectoryPath == fg.FilePath || target.DirectoryPath.StartsWith(fg.FilePath + Path.DirectorySeparatorChar), ct);
				}
				db.UpdateRange(targets);
			}

			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return targetFiles.Count;
		});

		if (removedCount == 0) {
			return;
		}

		var message = removedCount == 1
			? this._stringProvider.GetString("FilesManager_RemovedSingle")
			: this._stringProvider.GetString("FilesManager_RemovedMultiple", removedCount);
		this._notificationDispatcher.Notify.OnNext(AppNotification.Success(message));
	}
}