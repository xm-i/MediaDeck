using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Image.Utils;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブメディアアイテムの操作クラス
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public partial class ArchiveMediaItemOperator : BaseMediaItemOperator {
	private IMediaItemTypeService _mediaItemTypeService {
		get {
			return field ??= this._serviceProvider.GetRequiredService<IMediaItemTypeService>();
		}
	}
	private readonly IFilePathService _filePathService;
	private readonly ILogger<ArchiveMediaItemOperator> _logger;
	private readonly IServiceProvider _serviceProvider;
	private readonly ConfigModel _config;

	/// <inheritdoc />
	protected override IFilePathService? FilePathService {
		get {
			return this._filePathService;
		}
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="filePathService">ファイルパスサービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="dbFactory">DbContextファクトリ</param>
	/// <param name="updateFileHashBackgroundService">ハッシュ更新サービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込みコーディネーター</param>
	/// <param name="serviceProvider">サービスプロバイダー</param>
	/// <param name="config">設定モデル</param>
	public ArchiveMediaItemOperator(
		IFilePathService filePathService,
		ILogger<ArchiveMediaItemOperator> logger,
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService updateFileHashBackgroundService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IServiceProvider serviceProvider,
		ConfigModel config)
		: base(dbFactory, updateFileHashBackgroundService, databaseWriteCoordinator, MediaType.Archive) {
		this._filePathService = filePathService;
		this._logger = logger;
		this._serviceProvider = serviceProvider;
		this._config = config;
	}

	/// <inheritdoc />
	protected override ILogger Logger {
		get {
			return this._logger;
		}
	}

	/// <summary>
	/// メディアアイテムをDBに登録します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>登録されたメディアアイテム</returns>
	public override async Task<MediaItem?> RegisterMediaItemAsync(string filePath, CancellationToken cancellationToken = default) {
		if (await this.IsRegisteredAsync(filePath, cancellationToken)) {
			return null;
		}

		var analysis = await this.AnalyzeMediaItemAsync(filePath, createThumbnail: true, cancellationToken);
		return analysis is null ? null : await this.RegisterFromAnalysisAsync(filePath, analysis);
	}

	/// <inheritdoc />
	protected override async Task<MediaItemAnalysisResult?> AnalyzeMediaItemAsync(string filePath, bool createThumbnail, CancellationToken cancellationToken) {
		if (!File.Exists(filePath)) {
			throw new FileNotFoundException("Archive file not found.", filePath);
		}

		// 開く時点でエントリ一覧まで読み込むため、破損・未対応形式の例外はここで送出される
		using var archiveFile = await Task.Run(() => ArchiveFileReader.Open(filePath), cancellationToken);
		var imageEntries = this.GetImageEntryNames(archiveFile);
		var first = imageEntries.FirstOrDefault();

		string? thumbRelativePath = null;
		int? largeThumbSize = null;
		if (createThumbnail && first != null) {
			var candidateRelativePath = this._filePathService.GetThumbnailRelativeFilePath();
			var thumbPath = this._filePathService.GetThumbnailAbsoluteFilePath(candidateRelativePath);
			uint? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
				? (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value
				: null;
			try {
				var thumbnails = this.CreateThumbnails(archiveFile, (uint)this._config.ThumbnailConfig.ThumbnailSize.Value, largeMaxSize, first);
				new FileInfo(thumbPath).Directory?.Create();
				await SafeFileUtility.WriteAllBytesAtomicAsync(thumbPath, thumbnails.Small, cancellationToken);
				if (thumbnails.Large != null && largeMaxSize is { } ls) {
					var largeThumbPath = this._filePathService.GetLargeThumbnailAbsoluteFilePath(candidateRelativePath);
					new FileInfo(largeThumbPath).Directory?.Create();
					await SafeFileUtility.WriteAllBytesAtomicAsync(largeThumbPath, thumbnails.Large, cancellationToken);
					largeThumbSize = (int)ls;
				}
				thumbRelativePath = candidateRelativePath;
			} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
				throw;
			} catch (Exception ex) {
				this._logger.LogError(ex, "Failed to create archive thumbnail for file {FilePath}", filePath);
				thumbRelativePath = null;
				largeThumbSize = null;
			}
		}

		var width = 0;
		var height = 0;
		if (first != null) {
			try {
				await using var stream = archiveFile.OpenEntry(first);
				using var ms = new MemoryStream();
				await stream.CopyToAsync(ms, cancellationToken);
				ms.Seek(0, SeekOrigin.Begin);
				using var meta = ImageMetadataFactory.Create(ms);
				width = meta.Width;
				height = meta.Height;
			} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
				throw;
			} catch (Exception ex) {
				this._logger.LogError(ex, "Failed to get image metadata for archive entry {EntryName} in file {FilePath}", first, filePath);
			}
		}

		return new MediaItemAnalysisResult {
			ThumbnailFileName = thumbRelativePath,
			ThumbnailSize = createThumbnail ? this._config.ThumbnailConfig.ThumbnailSize.Value : 0,
			LargeThumbnailSize = largeThumbSize,
			IsAutoGeneratedThumbnail = true,
			Width = width,
			Height = height,
			Metadata = new MediaMetadata { Entries = [new() { Key = "PageCount", Value = imageEntries.Count.ToString() }] },
			// 登録時は自然順で先頭の画像をサムネイルにする。作れなかった場合はエントリを記録しない
			ArchiveFile = createThumbnail
				? new ArchiveFile {
					ThumbnailEntry = thumbRelativePath != null ? first : null
				}
				: null
		};
	}

	/// <summary>
	/// メディアアイテムのメタデータを最新のファイル内容で更新します。
	/// </summary>
	/// <param name="mediaItem">更新対象のメディアアイテム。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>非同期操作を表すタスク。</returns>
	public override async Task UpdateMetadata(MediaItem mediaItem, CancellationToken cancellationToken = default) {
		try {
			using var archiveFile = await Task.Run(() => ArchiveFileReader.Open(mediaItem.FilePath), cancellationToken);

			mediaItem.Metadata = new() {
				Entries = [new() { Key = "PageCount", Value = this.GetImageEntryNames(archiveFile).Count.ToString() }]
			};
		} catch (FileNotFoundException ex) {
			// 一括更新はバックグラウンドで多数のファイルを処理するため、1 件ごとには通知しない。
			// 消えたファイル自体はファイル変更の監視で検出され、未処理の変更として利用者に提示される
			this._logger.LogWarning(ex, "File not found while updating metadata: {FilePath}", mediaItem.FilePath);
		}
	}

	/// <summary>
	/// アーカイブ内の画像エントリ名を自然順で取得します。
	/// </summary>
	/// <param name="archiveFile">アーカイブ。</param>
	/// <returns>画像エントリ名の一覧。</returns>
	private List<string> GetImageEntryNames(ArchiveFileReader archiveFile) {
		return archiveFile.GetEntryNames(x => this._mediaItemTypeService.IsTargetPath(x, MediaType.Image));
	}

	/// <summary>
	/// 小さいサムネイルおよび（指定時）大きいサムネイルを 1 回の展開で作成します。
	/// </summary>
	/// <param name="archiveFile">アーカイブ。</param>
	/// <param name="smallSize">小さいサムネイルの長辺サイズ。</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ。生成しない場合は null。</param>
	/// <param name="fileName">サムネイルにするエントリ名。</param>
	/// <returns>生成結果。</returns>
	public ThumbnailGenerationResult CreateThumbnails(ArchiveFileReader archiveFile, uint smallSize, uint? largeMaxSize, string fileName) {
		using var stream = archiveFile.OpenEntry(fileName);
		return ThumbnailImageUtility.CreateThumbnailsFromStream(stream, smallSize, largeMaxSize);
	}
}