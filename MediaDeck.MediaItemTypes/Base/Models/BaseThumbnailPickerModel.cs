using System.IO;
using System.Threading.Tasks;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// サムネイルの読み込みと差し替え（ファイル保存と DB 更新）を行うモデルです。
/// </summary>
/// <param name="dbFactory">データベースコンテキストファクトリー</param>
/// <param name="logger">ロガー</param>
/// <param name="filePathService">ファイルパスサービス</param>
/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
[Inject(InjectServiceLifetime.Transient)]
public class BaseThumbnailPickerModel(IDbContextFactory<MediaDeckDbContext> dbFactory, ILogger<BaseThumbnailPickerModel> logger, IFilePathService filePathService, IDatabaseWriteCoordinator databaseWriteCoordinator) {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;
	private readonly IFilePathService _filePathService = filePathService;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator = databaseWriteCoordinator;

	/// <summary>
	/// サムネイルファイルと DB レコードを更新します。
	/// </summary>
	/// <param name="fileModel">更新対象のメディアアイテムモデル。</param>
	/// <param name="thumbnail">小さいサムネイルのバイナリデータ。</param>
	/// <param name="size">小さいサムネイルサイズ。</param>
	/// <param name="largeThumbnail">大きいサムネイルのバイナリデータ（未生成または不要時は null）。</param>
	/// <param name="largeSize">大きいサムネイルサイズ（未生成または不要時は null）。</param>
	public async Task UpdateThumbnailAsync(IMediaItemModel fileModel, byte[] thumbnail, int size, byte[]? largeThumbnail = null, int? largeSize = null) {
		var oldThumbPath = fileModel.ThumbnailFilePath;
		var oldLargeThumbPath = fileModel.LargeThumbnailFilePath;
		string thumbRelativePath;
		if (fileModel.ThumbnailFilePath != null) {
			var smallRoot = this._filePathService.GetThumbnailAbsoluteFilePath(string.Empty, fileModel.ThumbnailSize);
			var rel = Path.GetRelativePath(smallRoot, fileModel.ThumbnailFilePath);
			thumbRelativePath = (!Path.IsPathRooted(rel) && !rel.StartsWith("..", StringComparison.Ordinal))
				? rel
				: this._filePathService.GetThumbnailRelativeFilePath();
		} else {
			thumbRelativePath = this._filePathService.GetThumbnailRelativeFilePath();
		}

		var thumbPath = this._filePathService.GetThumbnailAbsoluteFilePath(thumbRelativePath, size);
		new FileInfo(thumbPath).Directory?.Create();
		await SafeFileUtility.WriteAllBytesAtomicAsync(thumbPath, thumbnail);

		string? largeThumbPath = null;
		int? effectiveLargeSize = null;
		if (largeThumbnail != null && largeSize is { } ls) {
			largeThumbPath = this._filePathService.GetLargeThumbnailAbsoluteFilePath(thumbRelativePath, ls);
			new FileInfo(largeThumbPath).Directory?.Create();
			await SafeFileUtility.WriteAllBytesAtomicAsync(largeThumbPath, largeThumbnail);
			effectiveLargeSize = ls;
		}

		fileModel.ThumbnailSize = size;
		fileModel.ThumbnailFilePath = thumbPath;
		fileModel.LargeThumbnailSize = effectiveLargeSize;
		fileModel.LargeThumbnailFilePath = largeThumbPath;

		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var mf = await db.MediaItems.FirstAsync(x => x.MediaItemId == fileModel.Id, ct);
			mf.ThumbnailFileName = thumbRelativePath;
			mf.ThumbnailSize = size;
			mf.LargeThumbnailSize = effectiveLargeSize;
			db.MediaItems.Update(mf);

			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
		});

		// サイズの変更や大きいサムネイルの無効化で参照されなくなった古いファイルを削除する
		this.DeleteIfReplaced(oldThumbPath, thumbPath);
		this.DeleteIfReplaced(oldLargeThumbPath, largeThumbPath);
	}

	/// <summary>
	/// 古いサムネイルファイルが新しいファイルと異なる場合に削除します。削除できない場合は警告ログを出力して続行します。
	/// </summary>
	/// <param name="oldPath">更新前のサムネイルファイルパス。</param>
	/// <param name="newPath">更新後のサムネイルファイルパス（なくなった場合は null）。</param>
	private void DeleteIfReplaced(string? oldPath, string? newPath) {
		if (oldPath == null || (newPath != null && string.Equals(Path.GetFullPath(oldPath), Path.GetFullPath(newPath), StringComparison.OrdinalIgnoreCase))) {
			return;
		}
		try {
			File.Delete(oldPath);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			logger.LogWarning(ex, "Failed to delete old thumbnail file {ThumbnailPath}", oldPath);
		}
	}

	/// <summary>
	/// 現在のサムネイル画像バイト配列を読み込みます。
	/// 大きいサムネイルが存在する場合はそれを優先し、未作成または読み込み失敗時は小さいサムネイルへフォールバックします。
	/// </summary>
	/// <param name="fileModel">対象のメディアアイテムモデル。</param>
	/// <returns>読み込んだサムネイル画像のバイト配列。存在しないか読み込みに失敗した場合は null。</returns>
	public async Task<byte[]?> LoadThumbnailAsync(IMediaItemModel fileModel) {
		if (fileModel.LargeThumbnailFilePath is { } largePath && File.Exists(largePath)) {
			try {
				return await File.ReadAllBytesAsync(largePath);
			} catch (Exception ex) {
				logger.LogWarning(ex, "Failed to load large thumbnail for file {FileId} at path {ThumbnailPath}", fileModel.Id, largePath);
			}
		}

		if (fileModel.ThumbnailFilePath is not { } path) {
			return null;
		}
		try {
			return await File.ReadAllBytesAsync(path);
		} catch (Exception ex) {
			logger.LogError(ex, "Failed to load thumbnail for file {FileId} at path {ThumbnailPath}", fileModel.Id, path);
			return null;
		}
	}
}