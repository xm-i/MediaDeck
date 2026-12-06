using System.IO;
using System.Threading.Tasks;

using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Base.Models;

[Inject(InjectServiceLifetime.Transient)]
public class BaseThumbnailPickerModel(IDbContextFactory<MediaDeckDbContext> dbFactory, ILogger<BaseThumbnailPickerModel> logger, IFilePathService filePathService) {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;
	private readonly IFilePathService _filePathService = filePathService;

	/// <summary>
	/// サムネイルファイルと DB レコードを更新します。
	/// </summary>
	/// <param name="fileModel">更新対象のメディアアイテムモデル。</param>
	/// <param name="thumbnail">小さいサムネイルのバイナリデータ。</param>
	/// <param name="size">小さいサムネイルサイズ。</param>
	/// <param name="largeThumbnail">大きいサムネイルのバイナリデータ（未生成または不要時は null）。</param>
	/// <param name="largeSize">大きいサムネイルサイズ（未生成または不要時は null）。</param>
	public async Task UpdateThumbnailAsync(IMediaItemModel fileModel, byte[] thumbnail, int size, byte[]? largeThumbnail = null, int? largeSize = null) {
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
		await File.WriteAllBytesAsync(thumbPath, thumbnail);

		string? largeThumbPath = null;
		int? effectiveLargeSize = null;
		if (largeThumbnail != null && largeSize is { } ls) {
			largeThumbPath = this._filePathService.GetLargeThumbnailAbsoluteFilePath(thumbRelativePath, ls);
			new FileInfo(largeThumbPath).Directory?.Create();
			await File.WriteAllBytesAsync(largeThumbPath, largeThumbnail);
			effectiveLargeSize = ls;
		}

		fileModel.ThumbnailSize = size;
		fileModel.ThumbnailFilePath = thumbPath;
		fileModel.LargeThumbnailSize = effectiveLargeSize;
		fileModel.LargeThumbnailFilePath = largeThumbPath;

		await using var db = await this._dbFactory.CreateDbContextAsync();
		using var transaction = await db.Database.BeginTransactionAsync();
		var mf = await db.MediaItems.FirstAsync(x => x.MediaItemId == fileModel.Id);
		mf.ThumbnailFileName = thumbRelativePath;
		mf.ThumbnailSize = size;
		mf.LargeThumbnailSize = effectiveLargeSize;
		db.MediaItems.Update(mf);

		await db.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	public async Task<byte[]?> LoadThumbnailAsync(IMediaItemModel fileModel) {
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