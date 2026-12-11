using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Tables;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// メディアアイテム操作の基底クラス
/// </summary>
public abstract class BaseMediaItemOperator : IMediaItemOperator {
	protected readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	protected readonly IFileHashUpdaterService _updateFileHashBackgroundService;
	protected readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="dbFactory">DbContextファクトリ</param>
	/// <param name="updateFileHashBackgroundService">ハッシュ更新サービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込みコーディネーター</param>
	/// <param name="targetMediaType">対象メディア種別</param>
	protected BaseMediaItemOperator(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService updateFileHashBackgroundService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		MediaType targetMediaType) {
		this._dbFactory = dbFactory;
		this._updateFileHashBackgroundService = updateFileHashBackgroundService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this.TargetMediaType = targetMediaType;
	}

	/// <summary>
	/// 評価値を更新します。
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	/// <param name="rate">評価値</param>
	/// <returns>更新されたメディアアイテム</returns>
	public virtual async Task<MediaItem?> UpdateRateAsync(long MediaItemId, int rate) {
		return await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			using var transaction = await db.Database.BeginTransactionAsync(ct);
			var file = await db.MediaItems.FirstOrDefaultAsync(x => x.MediaItemId == MediaItemId, ct);
			if (file is not { } mediaItem) {
				return null;
			}
			mediaItem.Rate = rate;
			db.Update(mediaItem);
			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return mediaItem;
		});
	}

	/// <summary>
	/// 使用回数をインクリメントします。
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	/// <returns>更新されたメディアアイテム</returns>
	public virtual async Task<MediaItem?> IncrementUsageCountAsync(long MediaItemId) {
		return await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			using var transaction = await db.Database.BeginTransactionAsync(ct);
			var file = await db.MediaItems.FirstOrDefaultAsync(x => x.MediaItemId == MediaItemId, ct);
			if (file is not { } mediaItem) {
				return null;
			}
			mediaItem.UsageCount++;
			db.Update(mediaItem);
			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return mediaItem;
		});
	}

	/// <summary>
	/// 説明文を更新します。
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	/// <param name="description">説明文</param>
	/// <returns>更新されたメディアアイテム</returns>
	public virtual async Task<MediaItem?> UpdateDescriptionAsync(long MediaItemId, string description) {
		return await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			using var transaction = await db.Database.BeginTransactionAsync(ct);
			var file = await db.MediaItems.FirstOrDefaultAsync(x => x.MediaItemId == MediaItemId, ct);
			if (file is not { } mediaItem) {
				return null;
			}
			mediaItem.Description = description;
			db.Update(mediaItem);
			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return mediaItem;
		});
	}

	public virtual Task UpdateMetadata(MediaItem mediaItem) {
		return Task.CompletedTask;
	}

	public MediaType TargetMediaType {
		get;
	}

	protected async Task<bool> GetIsUnderFolderGroup(MediaDeckDbContext dbContext, string directoryPath) {
		return await dbContext.MediaItems.AnyAsync(x => directoryPath == x.FilePath || directoryPath.StartsWith(x.FilePath + Path.DirectorySeparatorChar));
	}

	/// <summary>
	/// 指定されたパスのメディアアイテムが登録済みかどうかを判定します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>登録済みの場合は <c>true</c></returns>
	protected async Task<bool> IsRegisteredAsync(string filePath, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
		return await db.MediaItems.AnyAsync(x => x.FilePath == filePath, cancellationToken);
	}

	/// <summary>
	/// 作成済みのメディアアイテムを DB に追加します（各メディア種別の登録処理の共通部分）。
	/// 同じパスが既に登録されていた場合や、追加に失敗した場合は、登録のために作成したサムネイルファイルを削除します。
	/// </summary>
	/// <param name="mediaItem">追加するメディアアイテム</param>
	/// <param name="filePathService">サムネイルファイルの削除に使用するファイルパスサービス</param>
	/// <param name="beforeSave">メディアアイテムの保存前に同じトランザクション内で行う処理（位置情報の追加など）</param>
	/// <param name="afterSave">メディアアイテムの保存後、コミット前に同じトランザクション内で行う処理</param>
	/// <param name="enqueueHashUpdate">登録後にハッシュ計算を予約するかどうか</param>
	/// <returns>追加されたメディアアイテム。既に登録されていた場合は <c>null</c></returns>
	protected async Task<MediaItem?> InsertMediaItemAsync(
		MediaItem mediaItem,
		IFilePathService filePathService,
		Func<MediaDeckDbContext, CancellationToken, Task>? beforeSave = null,
		Func<MediaDeckDbContext, CancellationToken, Task>? afterSave = null,
		bool enqueueHashUpdate = true) {
		MediaItem? registeredItem;
		try {
			registeredItem = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
				await using var db = await this._dbFactory.CreateDbContextAsync(ct);
				using var transaction = await db.Database.BeginTransactionAsync(ct);

				if (await db.MediaItems.AnyAsync(x => x.FilePath == mediaItem.FilePath, ct)) {
					return null;
				}

				mediaItem.IsUnderFolderGroup = await this.GetIsUnderFolderGroup(db, mediaItem.DirectoryPath);
				if (beforeSave != null) {
					await beforeSave(db, ct);
				}

				await db.MediaItems.AddAsync(mediaItem, ct);
				await db.SaveChangesAsync(ct);
				if (afterSave != null) {
					await afterSave(db, ct);
				}
				await transaction.CommitAsync(ct);

				return mediaItem;
			});
		} catch {
			DeleteCreatedThumbnails(mediaItem, filePathService);
			throw;
		}

		if (registeredItem == null) {
			// 並行して同じパスが登録された場合、このアイテム用に作成したサムネイルは参照されない
			DeleteCreatedThumbnails(mediaItem, filePathService);
			return null;
		}

		if (enqueueHashUpdate) {
			this._updateFileHashBackgroundService.EnqueueHashUpdate(registeredItem.MediaItemId);
		}
		return registeredItem;
	}

	/// <summary>
	/// 登録のために作成したサムネイルファイルを削除します。
	/// </summary>
	/// <param name="mediaItem">登録しようとしたメディアアイテム</param>
	/// <param name="filePathService">ファイルパスサービス</param>
	private static void DeleteCreatedThumbnails(MediaItem mediaItem, IFilePathService filePathService) {
		filePathService.DeleteThumbnailFiles(mediaItem.ThumbnailFileName, mediaItem.ThumbnailSize, mediaItem.LargeThumbnailSize);
	}

	/// <inheritdoc />
	public abstract Task<MediaItem?> RegisterMediaItemAsync(string filePath, CancellationToken cancellationToken = default);
}