using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.FileChangeMonitor;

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
	private readonly IFilePathService _filePathService;
	private readonly TagUsageCountUpdater _tagUsageCountUpdater;

	/// <summary>
	/// FilesManagerクラスの新しいインスタンスを初期化
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	/// <param name="filePathService">ファイルパスサービス（サムネイルファイルの削除に使用）</param>
	/// <param name="tagUsageCountUpdater">削除したファイルに付いていたタグの使用回数を更新するクラス</param>
	public FilesManager(IDbContextFactory<MediaDeckDbContext> dbFactory, AppNotificationDispatcher notificationDispatcher, IDatabaseWriteCoordinator databaseWriteCoordinator, IStringProvider stringProvider, IFilePathService filePathService, TagUsageCountUpdater tagUsageCountUpdater) {
		this._tagUsageCountUpdater = tagUsageCountUpdater;
		this._stringProvider = stringProvider;
		this._filePathService = filePathService;
		this._dbFactory = dbFactory;
		this._notificationDispatcher = notificationDispatcher;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 指定されたファイルをデータベースから削除し、そのサムネイルファイルも削除して、完了通知を発行
	/// </summary>
	/// <param name="fileModels">削除するファイルモデルのコレクション</param>
	public async Task RemoveFilesAsync(IEnumerable<IMediaItemModel> fileModels) {
		var removedCount = await this.RemoveFromDatabaseAsync(fileModels.Select(x => x.Id).ToArray());
		if (removedCount == 0) {
			return;
		}

		var message = removedCount == 1
			? this._stringProvider.GetString("FilesManager_RemovedSingle")
			: this._stringProvider.GetPluralString("FilesManager_RemovedMultiple", removedCount);
		this._notificationDispatcher.Notify.OnNext(AppNotification.Success(message));
	}

	/// <summary>
	/// 指定した ID のメディアアイテムをデータベースから削除し、使われなくなったサムネイルファイルも削除します。通知は行いません。
	/// フォルダグループを削除した場合は、配下アイテムのフォルダグループ所属フラグも更新します。
	/// </summary>
	/// <param name="ids">削除するメディアアイテムの ID 一覧。</param>
	/// <returns>実際に削除した件数。</returns>
	public async Task<int> RemoveFromDatabaseAsync(IReadOnlyCollection<long> ids) {
		if (ids.Count == 0) {
			return 0;
		}
		var removedTagCounts = new Dictionary<int, int>();
		var removedItems = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var idChunks = ids.Chunk(DatabaseQueryLimits.IdChunkSize).ToArray();
			var targetFiles = new List<MediaItem>();
			foreach (var chunk in idChunks) {
				targetFiles.AddRange(await db.MediaItems.Where(x => chunk.Contains(x.MediaItemId)).ToListAsync(ct));
			}

			if (targetFiles.Count == 0) {
				return targetFiles;
			}

			removedTagCounts = await TagUsageCountUpdater.CountAsync(db, targetFiles.Select(x => x.MediaItemId), ct);
			foreach (var chunk in idChunks) {
				await db.MediaItems.Where(x => chunk.Contains(x.MediaItemId)).ExecuteDeleteAsync(ct);
			}

			var folderGroups = targetFiles.Where(x => x.MediaType == MediaType.FolderGroup).Select(fg => fg.FilePath).ToArray();
			if (folderGroups.Length > 0) {
				var targets = await db.MediaItems.Where(x => folderGroups.Any(fg => fg == x.DirectoryPath || x.DirectoryPath.StartsWith(fg + Path.DirectorySeparatorChar))).ToArrayAsync(ct);
				// 配下アイテムごとに DB へ問い合わせると N+1 になるため、残っているフォルダグループを一度だけ読み込んで判定する。
				// 判定対象もフォルダグループに限定する（以前は全アイテムのパスと比較していた）
				var remainingFolderGroups = await db.MediaItems
					.Where(x => x.MediaType == MediaType.FolderGroup)
					.Select(x => x.FilePath)
					.ToListAsync(ct);
				foreach (var target in targets) {
					target.IsUnderFolderGroup = remainingFolderGroups.Any(fg => FileChangePathUtility.IsSelfOrDescendant(target.DirectoryPath, fg));
				}
			}

			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return targetFiles;
		});

		// DB から削除したアイテムのサムネイルは参照されなくなるため、コミット後に削除する
		foreach (var item in removedItems) {
			this._filePathService.DeleteThumbnailFiles(item.ThumbnailFileName, item.ThumbnailSize, item.LargeThumbnailSize);
			this._filePathService.DeleteThumbnailSourceFile(item.ThumbnailSourceFileName);
		}
		await this._tagUsageCountUpdater.SubtractAsync(removedTagCounts);
		return removedItems.Count;
	}
}