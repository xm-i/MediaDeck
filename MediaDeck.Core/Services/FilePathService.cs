using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Utils;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services;

[Inject(InjectServiceLifetime.Singleton, typeof(IFilePathService))]
public class FilePathService : IFilePathService {
	private readonly ConfigModel _config;
	private readonly IAppPathProvider _appPathProvider;
	private readonly ILogger<FilePathService> _logger;

	/// <summary>
	/// <see cref="FilePathService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">設定</param>
	/// <param name="appPathProvider">データの保存先</param>
	/// <param name="logger">ロガー</param>
	public FilePathService(ConfigModel config, IAppPathProvider appPathProvider, ILogger<FilePathService> logger) {
		this._config = config;
		this._appPathProvider = appPathProvider;
		this._logger = logger;
	}

	/// <inheritdoc/>
	public string GetThumbnailRelativeFilePath(byte[] thumbnail) {
		var uuid = Guid.NewGuid().ToString("N");
		return @$"{uuid[..2]}\{uuid[2..]}{ThumbnailFileName.GetSuffix(thumbnail)}";
	}

	/// <inheritdoc/>
	public string GetThumbnailAbsoluteFilePath(string thumbRelativePath) {
		return this.GetThumbnailAbsoluteFilePath(thumbRelativePath, this._config.ThumbnailConfig.ThumbnailSize.Value);
	}

	/// <inheritdoc/>
	public string GetThumbnailAbsoluteFilePath(string thumbRelativePath, int size) {
		return Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, size.ToString(), thumbRelativePath);
	}

	/// <inheritdoc/>
	public string GetLargeThumbnailAbsoluteFilePath(string thumbRelativePath) {
		return this.GetLargeThumbnailAbsoluteFilePath(thumbRelativePath, this._config.ThumbnailConfig.LargeThumbnailSize.Value);
	}

	/// <inheritdoc/>
	public string GetLargeThumbnailAbsoluteFilePath(string thumbRelativePath, int size) {
		return Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, FilePathConstants.LargeThumbnailFolderName, size.ToString(), thumbRelativePath);
	}

	/// <inheritdoc/>
	public void DeleteThumbnailFiles(string? thumbRelativePath, int size, int? largeSize) {
		if (string.IsNullOrEmpty(thumbRelativePath)) {
			return;
		}

		this.TryDeleteFile(this.GetThumbnailAbsoluteFilePath(thumbRelativePath, size));
		if (largeSize is { } ls) {
			this.TryDeleteFile(this.GetLargeThumbnailAbsoluteFilePath(thumbRelativePath, ls));
		}
	}

	/// <inheritdoc/>
	public string GetThumbnailSourceRelativeFilePath(string originalFileName) {
		var uuid = Guid.NewGuid().ToString("N");
		return @$"{uuid[..2]}\{uuid[2..]}{Path.GetExtension(originalFileName).ToLowerInvariant()}";
	}

	/// <inheritdoc/>
	public string GetThumbnailSourceAbsoluteFilePath(string sourceRelativePath) {
		return Path.Combine(this._appPathProvider.BaseDirectory, FilePathConstants.ThumbnailSourceFolderName, sourceRelativePath);
	}

	/// <inheritdoc/>
	public void DeleteThumbnailSourceFile(string? sourceRelativePath) {
		if (!string.IsNullOrEmpty(sourceRelativePath)) {
			this.TryDeleteFile(this.GetThumbnailSourceAbsoluteFilePath(sourceRelativePath));
		}
	}

	/// <summary>
	/// ファイルを削除します。削除できない場合は警告ログを出力して続行します。
	/// </summary>
	/// <param name="path">削除するファイルのパス</param>
	private void TryDeleteFile(string path) {
		try {
			// File.Delete はファイルが存在しない場合は何もしない
			File.Delete(path);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Failed to delete thumbnail file {Path}", path);
		}
	}
}