using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Pdf.Models;

/// <summary>
/// PDFメディアアイテムの操作クラス
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public partial class PdfMediaItemOperator : BaseMediaItemOperator {
	/// <summary>
	/// 登録時に既定でサムネイルにするページの番号（1 始まり）。
	/// </summary>
	public const int DefaultThumbnailPage = 1;

	private readonly IFilePathService _filePathService;
	private readonly ILogger<PdfMediaItemOperator> _logger;
	private readonly IPdfDocumentOperator _pdfDocumentOperator;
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
	/// <param name="pdfDocumentOperator">PDFドキュメント操作</param>
	/// <param name="config">設定モデル</param>
	public PdfMediaItemOperator(
		IFilePathService filePathService,
		ILogger<PdfMediaItemOperator> logger,
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService updateFileHashBackgroundService,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IPdfDocumentOperator pdfDocumentOperator,
		ConfigModel config)
		: base(dbFactory, updateFileHashBackgroundService, databaseWriteCoordinator, MediaType.Pdf) {
		this._filePathService = filePathService;
		this._logger = logger;
		this._pdfDocumentOperator = pdfDocumentOperator;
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
			throw new FileNotFoundException("PDF file not found.", filePath);
		}
		using (File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read)) {
		}

		string? thumbRelativePath = null;
		int? largeThumbSize = null;
		Exception? thumbError = null;
		if (createThumbnail) {
			try {
				var candidateRelativePath = this._filePathService.GetThumbnailRelativeFilePath();
				var thumbPath = this._filePathService.GetThumbnailAbsoluteFilePath(candidateRelativePath);
				int? largeSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
					? this._config.ThumbnailConfig.LargeThumbnailSize.Value
					: null;
				var thumbnails = await this._pdfDocumentOperator.CreateThumbnailsAsync(filePath, this._config.ThumbnailConfig.ThumbnailSize.Value, largeSize, DefaultThumbnailPage);
				new FileInfo(thumbPath).Directory?.Create();
				await SafeFileUtility.WriteAllBytesAtomicAsync(thumbPath, thumbnails.Small, cancellationToken);
				if (thumbnails.Large != null && largeSize is { } ls) {
					var largeThumbPath = this._filePathService.GetLargeThumbnailAbsoluteFilePath(candidateRelativePath);
					new FileInfo(largeThumbPath).Directory?.Create();
					await SafeFileUtility.WriteAllBytesAtomicAsync(largeThumbPath, thumbnails.Large, cancellationToken);
					largeThumbSize = ls;
				}
				thumbRelativePath = candidateRelativePath;
			} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
				throw;
			} catch (FileNotFoundException) {
				throw;
			} catch (Exception ex) when (FileLockUtility.IsSharingViolation(ex)) {
				throw;
			} catch (Exception ex) {
				this._logger.LogError(ex, "Failed to create pdf thumbnail for file {FilePath}", filePath);
				thumbRelativePath = null;
				largeThumbSize = null;
				thumbError = ex;
			}
		}

		PdfProperties? pdfDocument = null;
		Exception? propError = null;
		try {
			pdfDocument = await this._pdfDocumentOperator.GetPdfPropertiesAsync(filePath);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (FileNotFoundException) {
			throw;
		} catch (Exception ex) when (FileLockUtility.IsSharingViolation(ex)) {
			throw;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Failed to read pdf properties for file {FilePath}", filePath);
			propError = ex;
		}

		// サムネイル生成とプロパティ取得の両方に失敗した場合は破損・読み込み不可として例外を送出する
		if (thumbRelativePath == null && pdfDocument == null) {
			var failure = thumbError ?? propError;
			if (failure != null) {
				ExceptionDispatchInfo.Capture(failure).Throw();
			}
		}

		return new MediaItemAnalysisResult {
			ThumbnailFileName = thumbRelativePath,
			ThumbnailSize = createThumbnail ? this._config.ThumbnailConfig.ThumbnailSize.Value : 0,
			LargeThumbnailSize = largeThumbSize,
			IsAutoGeneratedThumbnail = true,
			Width = (int)(pdfDocument?.Width ?? 0),
			Height = (int)(pdfDocument?.Height ?? 0),
			Metadata = pdfDocument == null ? null : CreateMetadata(pdfDocument),
			// 登録時は 1 ページ目をサムネイルにする。作れなかった場合はページを記録しない
			PdfFile = createThumbnail
				? new PdfFile {
					ThumbnailPage = thumbRelativePath != null ? DefaultThumbnailPage : null
				}
				: null
		};
	}

	/// <summary>
	/// PDF ファイルのプロパティを読み直してメタデータを更新します。
	/// </summary>
	/// <param name="mediaItem">更新対象のメディアアイテム</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	public override async Task UpdateMetadata(MediaItem mediaItem, CancellationToken cancellationToken = default) {
		try {
			var pdfDocument = await this._pdfDocumentOperator.GetPdfPropertiesAsync(mediaItem.FilePath);
			mediaItem.Metadata = CreateMetadata(pdfDocument);
		} catch (FileNotFoundException ex) {
			// 一括更新はバックグラウンドで多数のファイルを処理するため、1 件ごとには通知しない。
			// 消えたファイル自体はファイル変更の監視で検出され、未処理の変更として利用者に提示される
			this._logger.LogWarning(ex, "File not found while updating metadata: {FilePath}", mediaItem.FilePath);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			// パスワード付きや破損した PDF は読めないため、既存のメタデータを残す
			this._logger.LogWarning(ex, "Failed to update pdf metadata for file {FilePath}", mediaItem.FilePath);
		}
	}

	/// <summary>
	/// PDF プロパティからメタデータを作成します。
	/// </summary>
	/// <param name="pdfDocument">PDF プロパティ</param>
	/// <returns>メタデータ</returns>
	private static MediaMetadata CreateMetadata(PdfProperties pdfDocument) {
		return new() {
			Entries = [new() { Key = "PageCount", Value = pdfDocument.PageCount.ToString(CultureInfo.InvariantCulture) }]
		};
	}
}