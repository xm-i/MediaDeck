using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.Update;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SharpCompress.Common;
using SharpCompress.Compressors.ZStandard;

namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// Cloudflare R2 等の配布サーバーからオフライン逆ジオコーディング用データベース（<c>geocoding.db</c>）を取得・検証・展開・配置・削除するサービスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IGeocodingDatabaseService))]
public sealed class GeocodingDatabaseService : ServiceBase, IGeocodingDatabaseService {
	private const int ExpectedSchemaVersion = 1;
	private const string ExpectedSchemaVersionText = "1";
	private const string ExpectedGeometryFormat = "MDPG1";
	private const int DefaultCoordScale = 100_000;
	private const string TempSubdirectoryName = "geocoding";
	private const int MaxManifestBytes = 1 * 1024 * 1024;
	private const long MaxDownloadBytes = 2L * 1024 * 1024 * 1024;
	private const long MaxUncompressedBytes = 4L * 1024 * 1024 * 1024;
	private const int DownloadBufferSize = 128 * 1024;
	private const int DecompressBufferSize = 256 * 1024;
	private const int ProgressIntervalMs = 100;
	private const double ProgressMinDelta = 0.01;
	private const int DeleteAttemptCount = 20;
	private static readonly TimeSpan DeleteRetryDelay = TimeSpan.FromMilliseconds(50);
	private static readonly TimeSpan DefaultManifestTimeout = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan DefaultReadIdleTimeout = TimeSpan.FromSeconds(60);

	private static readonly string[] RequiredTables = [
		"meta",
		"subtypes",
		"divisions",
		"division_names",
		"polygons",
		"polygons_rtree",
	];

	private readonly IAppPathProvider _appPathProvider;
	private readonly PathConfigModel _pathConfig;
	private readonly IReverseGeocodingService _reverseGeocodingService;
	private readonly ILogger<GeocodingDatabaseService> _logger;
	private readonly HttpClient _httpClient;
	private readonly Uri _manifestUri;
	private readonly TimeSpan _manifestTimeout;
	private readonly TimeSpan _readIdleTimeout;
	private readonly SemaphoreSlim _installLock;
	private readonly Lock _ctsSync = new();
	private readonly ReactiveProperty<GeocodingDatabaseTransferStage> _currentStage;
	private readonly ReactiveProperty<GeocodingDatabaseProgress> _progress;
	private readonly ReactiveProperty<GeocodingDatabaseFailureReason> _failureReason;
	private readonly ReactiveProperty<InstalledGeocodingDatabaseInfo?> _installedDatabase;
	private CancellationTokenSource? _activeTransferCts;

	/// <summary>
	/// <see cref="GeocodingDatabaseService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー。</param>
	/// <param name="pathConfig">パス設定。</param>
	/// <param name="reverseGeocodingService">逆ジオコーディングサービス。</param>
	/// <param name="appEnvironmentService">アプリケーション環境サービス。</param>
	/// <param name="logger">ロガー。</param>
	public GeocodingDatabaseService(
		IAppPathProvider appPathProvider,
		PathConfigModel pathConfig,
		IReverseGeocodingService reverseGeocodingService,
		IAppEnvironmentService appEnvironmentService,
		ILogger<GeocodingDatabaseService> logger)
		: this(
			appPathProvider,
			pathConfig,
			reverseGeocodingService,
			appEnvironmentService,
			logger,
			httpMessageHandler: null,
			AppLinkConstants.GeocodingManifestUrl,
			DefaultManifestTimeout,
			DefaultReadIdleTimeout) {
	}

	/// <summary>
	/// 単体テスト用に <see cref="HttpMessageHandler"/> やタイムアウトを指定して新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー。</param>
	/// <param name="pathConfig">パス設定。</param>
	/// <param name="reverseGeocodingService">逆ジオコーディングサービス。</param>
	/// <param name="appEnvironmentService">アプリケーション環境サービス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="httpMessageHandler">差し替え用 HTTP メッセージハンドラー。</param>
	/// <param name="manifestUrl">マニフェスト URL。</param>
	/// <param name="manifestTimeout">マニフェスト取得タイムアウト。</param>
	/// <param name="readIdleTimeout">ダウンロード時の無通信タイムアウト。</param>
	internal GeocodingDatabaseService(
		IAppPathProvider appPathProvider,
		PathConfigModel pathConfig,
		IReverseGeocodingService reverseGeocodingService,
		IAppEnvironmentService appEnvironmentService,
		ILogger<GeocodingDatabaseService> logger,
		HttpMessageHandler? httpMessageHandler,
		string manifestUrl = AppLinkConstants.GeocodingManifestUrl,
		TimeSpan? manifestTimeout = null,
		TimeSpan? readIdleTimeout = null) {
		if (!Uri.TryCreate(manifestUrl, UriKind.Absolute, out var manifestUri)
			|| !string.Equals(manifestUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) {
			throw new ArgumentException($"マニフェスト URL は絶対 HTTPS URL である必要があります: {manifestUrl}", nameof(manifestUrl));
		}

		this._appPathProvider = appPathProvider;
		this._pathConfig = pathConfig;
		this._reverseGeocodingService = reverseGeocodingService;
		this._logger = logger;
		this._manifestUri = manifestUri;
		this._manifestTimeout = manifestTimeout ?? DefaultManifestTimeout;
		this._readIdleTimeout = readIdleTimeout ?? DefaultReadIdleTimeout;
		this._httpClient = CreateHttpClient(appEnvironmentService.CurrentVersion, httpMessageHandler).AddTo(this.CompositeDisposable);
		this._installLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
		this._currentStage = new ReactiveProperty<GeocodingDatabaseTransferStage>(GeocodingDatabaseTransferStage.Idle).AddTo(this.CompositeDisposable);
		this._progress = new ReactiveProperty<GeocodingDatabaseProgress>(GeocodingDatabaseProgress.Idle).AddTo(this.CompositeDisposable);
		this._failureReason = new ReactiveProperty<GeocodingDatabaseFailureReason>(GeocodingDatabaseFailureReason.None).AddTo(this.CompositeDisposable);
		this._installedDatabase = new ReactiveProperty<InstalledGeocodingDatabaseInfo?>(null).AddTo(this.CompositeDisposable);
		this.CurrentStage = this._currentStage.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.Progress = this._progress.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.FailureReason = this._failureReason.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.InstalledDatabase = this._installedDatabase.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<GeocodingDatabaseTransferStage> CurrentStage {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<GeocodingDatabaseProgress> Progress {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<GeocodingDatabaseFailureReason> FailureReason {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<InstalledGeocodingDatabaseInfo?> InstalledDatabase {
		get;
	}

	/// <inheritdoc />
	public async Task<InstalledGeocodingDatabaseInfo?> RefreshInstalledInfoAsync(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return null;
		}

		var dbPath = this._appPathProvider.GeocodingDatabaseFilePath;
		var info = await Task
			.Run(() => this.ReadInstalledInfoCore(dbPath), cancellationToken)
			.ConfigureAwait(false);

		if (this.DisposeState == DisposeState.NotDisposed) {
			this._installedDatabase.Value = info;
		}
		return info;
	}

	/// <inheritdoc />
	public async Task<GeocodingManifestFetchResult> FetchManifestAsync(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.Unknown, ErrorMessage: "サービスは既に破棄されています。");
		}

		using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeoutCts.CancelAfter(this._manifestTimeout);

		try {
			using var request = new HttpRequestMessage(HttpMethod.Get, this._manifestUri);
			using var response = await this._httpClient
				.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
				.ConfigureAwait(false);

			if (!response.IsSuccessStatusCode) {
				var message = $"マニフェストの取得に失敗しました (HTTP {(int)response.StatusCode})。";
				this._logger.LogWarning("{Message} URL: {Url}", message, this._manifestUri);
				return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.Network, ErrorMessage: message);
			}

			if (response.RequestMessage?.RequestUri is { } finalUri
				&& !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) {
				return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.Network, ErrorMessage: "HTTPS 以外へのリダイレクトは許可されていません。");
			}

			if (response.Content.Headers.ContentLength is > MaxManifestBytes) {
				return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.InvalidManifest, ErrorMessage: "マニフェストのサイズが上限を超えています。");
			}

			var bytes = await ReadBoundedBytesAsync(response.Content, MaxManifestBytes, timeoutCts.Token).ConfigureAwait(false);
			var dto = JsonSerializer.Deserialize(bytes, GeocodingManifestJsonSerializerContext.Default.GeocodingManifestDto);
			var manifest = ValidateAndConvertManifest(dto, this._manifestUri);
			return new GeocodingManifestFetchResult(true, Manifest: manifest);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested) {
			this._logger.LogWarning("マニフェストの取得がタイムアウトしました: {Url}", this._manifestUri);
			return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.Network, ErrorMessage: "マニフェストの取得がタイムアウトしました。");
		} catch (JsonException ex) {
			this._logger.LogWarning(ex, "マニフェスト JSON の解析に失敗しました: {Url}", this._manifestUri);
			return new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.InvalidManifest, ErrorMessage: ex.Message);
		} catch (GeocodingTransferException ex) {
			this._logger.LogWarning(ex, "マニフェストの検証に失敗しました: {Message}", ex.Message);
			return new GeocodingManifestFetchResult(false, FailureReason: ex.FailureReason, ErrorMessage: ex.Message);
		} catch (Exception ex) {
			var reason = ClassifyFailure(ex);
			this._logger.LogWarning(ex, "マニフェスト取得中にエラーが発生しました。Reason: {Reason}", reason);
			return new GeocodingManifestFetchResult(false, FailureReason: reason, ErrorMessage: ex.Message);
		}
	}

	/// <inheritdoc />
	public Task<GeocodingDatabaseInstallResult> DownloadAndInstallPackAsync(
		GeocodingPackInfo pack,
		IProgress<GeocodingDatabaseProgress>? progress = null,
		CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(pack);
		return this.ExecuteInstallAsync(
			packId: null,
			explicitPack: pack,
			progress,
			cancellationToken);
	}

	/// <inheritdoc />
	public Task<GeocodingDatabaseInstallResult> DownloadAndInstallPackAsync(
		string packId,
		IProgress<GeocodingDatabaseProgress>? progress = null,
		CancellationToken cancellationToken = default) {
		ArgumentException.ThrowIfNullOrWhiteSpace(packId);
		return this.ExecuteInstallAsync(
			packId: packId,
			explicitPack: null,
			progress,
			cancellationToken);
	}

	/// <inheritdoc />
	public async Task<bool> DeleteInstalledDatabaseAsync(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return false;
		}

		if (!await this._installLock.WaitAsync(0, cancellationToken).ConfigureAwait(false)) {
			return false;
		}

		try {
			var dbPath = this._appPathProvider.GeocodingDatabaseFilePath;
			using (this._reverseGeocodingService.SuspendDatabaseAccess()) {
				await DeleteWithRetryAsync(dbPath, cancellationToken).ConfigureAwait(false);
				SafeFileUtility.TryDelete(dbPath + "-wal");
				SafeFileUtility.TryDelete(dbPath + "-shm");
			}

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._installedDatabase.Value = null;
			}
			return true;
		} finally {
			try {
				this._installLock.Release();
			} catch (ObjectDisposedException) {
				// 破棄済みの場合は無視する
			}
		}
	}

	/// <inheritdoc />
	public void CancelDownload() {
		lock (this._ctsSync) {
			try {
				this._activeTransferCts?.Cancel();
			} catch (ObjectDisposedException) {
				// 既に破棄されている場合は無視する
			}
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			lock (this._ctsSync) {
				if (this._activeTransferCts is not null) {
					try {
						this._activeTransferCts.Cancel();
					} catch (ObjectDisposedException) {
						// 既に破棄されている場合は無視する
					}
					this._activeTransferCts.Dispose();
					this._activeTransferCts = null;
				}
			}
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// 排他制御・キャンセル管理のもとでパックの取得から配置までを実行します。
	/// </summary>
	private async Task<GeocodingDatabaseInstallResult> ExecuteInstallAsync(
		string? packId,
		GeocodingPackInfo? explicitPack,
		IProgress<GeocodingDatabaseProgress>? progress,
		CancellationToken cancellationToken) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return new GeocodingDatabaseInstallResult(
				GeocodingDatabaseInstallStatus.Failed,
				FailureReason: GeocodingDatabaseFailureReason.Unknown,
				ErrorMessage: "サービスは既に破棄されています。");
		}

		if (!await this._installLock.WaitAsync(0, cancellationToken).ConfigureAwait(false)) {
			return new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.AlreadyInProgress);
		}

		using var transferCts = new CancellationTokenSource();
		lock (this._ctsSync) {
			this._activeTransferCts = transferCts;
		}

		string? downloadTempPath = null;
		string? decompressedTempPath = null;
		try {
			using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, transferCts.Token);
			var token = linkedCts.Token;

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._failureReason.Value = GeocodingDatabaseFailureReason.None;
			}

			GeocodingPackInfo targetPack;
			if (explicitPack is not null) {
				targetPack = explicitPack;
			} else {
				this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.FetchingManifest), progress);
				var fetchResult = await this.FetchManifestAsync(token).ConfigureAwait(false);
				if (!fetchResult.IsSuccess || fetchResult.Manifest is null) {
					return this.Fail(fetchResult.FailureReason, fetchResult.ErrorMessage, progress);
				}

				var matched = fetchResult.Manifest.Packs.FirstOrDefault(p => string.Equals(p.Id, packId, StringComparison.Ordinal));
				if (matched is null) {
					return this.Fail(
						GeocodingDatabaseFailureReason.InvalidManifest,
						$"指定されたパック識別子がマニフェストに存在しません: {packId}",
						progress);
				}
				targetPack = matched;
			}

			var packUri = ValidatePackInfo(targetPack, this._manifestUri);
			var normalizedCompression = targetPack.Compression.ToLowerInvariant();
			var normalizedDownloadSha = targetPack.DownloadSha256.ToLowerInvariant();
			var normalizedUncompressedSha = targetPack.UncompressedSha256.ToLowerInvariant();

			var tempDir = this.PrepareTemporaryDirectory();
			var runId = Guid.NewGuid().ToString("N");
			downloadTempPath = Path.Combine(tempDir, $"{runId}.download.tmp");
			decompressedTempPath = Path.Combine(tempDir, $"{runId}.db.tmp");

			// 1. ダウンロードと圧縮ファイル検証
			await this.DownloadPackToFileAsync(
				packUri,
				targetPack.DownloadBytes,
				normalizedDownloadSha,
				downloadTempPath,
				progress,
				token).ConfigureAwait(false);

			// 2. 展開と展開後サイズ・SHA-256 検証
			string candidateDbPath;
			if (string.Equals(normalizedCompression, "none", StringComparison.Ordinal)) {
				candidateDbPath = downloadTempPath;
			} else {
				this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Decompressing, 0, targetPack.UncompressedBytes), progress);
				await this.DecompressZstdAsync(
					downloadTempPath,
					decompressedTempPath,
					targetPack.UncompressedBytes,
					normalizedUncompressedSha,
					progress,
					token).ConfigureAwait(false);

				// 展開完了後はディスク空き容量確保のため圧縮一時ファイルを先に削除する
				SafeFileUtility.TryDelete(downloadTempPath);
				downloadTempPath = null;
				candidateDbPath = decompressedTempPath;
			}

			// 3. SQLite 構造と meta の検証
			this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.VerifyingDatabase, targetPack.UncompressedBytes, targetPack.UncompressedBytes), progress);
			var installedInfo = await Task
				.Run(() => ValidateAndReadDatabaseInfo(candidateDbPath, targetPack.Id, targetPack.UncompressedBytes), token)
				.ConfigureAwait(false);

			// 4. 配置先ディレクトリの作成と排他的な置き換え
			token.ThrowIfCancellationRequested();
			this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Installing, targetPack.UncompressedBytes, targetPack.UncompressedBytes), progress);

			var destinationPath = this._appPathProvider.GeocodingDatabaseFilePath;
			var destinationDirectory = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
			if (!string.IsNullOrEmpty(destinationDirectory)) {
				Directory.CreateDirectory(destinationDirectory);
			}

			using (this._reverseGeocodingService.SuspendDatabaseAccess()) {
				await SafeFileUtility.MoveWithRetryAsync(candidateDbPath, destinationPath, overwrite: true, CancellationToken.None).ConfigureAwait(false);
				SafeFileUtility.TryDelete(destinationPath + "-wal");
				SafeFileUtility.TryDelete(destinationPath + "-shm");
			}

			// 移動済みのため finally での削除対象から外す
			if (string.Equals(candidateDbPath, downloadTempPath, StringComparison.Ordinal)) {
				downloadTempPath = null;
			} else {
				decompressedTempPath = null;
			}

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._installedDatabase.Value = installedInfo;
			}
			this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Completed, targetPack.UncompressedBytes, targetPack.UncompressedBytes), progress);
			return new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Installed, InstalledInfo: installedInfo);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			this.SetCanceled(progress);
			throw;
		} catch (OperationCanceledException) when (transferCts.IsCancellationRequested) {
			this.SetCanceled(progress);
			return new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Canceled);
		} catch (GeocodingTransferException ex) {
			this._logger.LogWarning(ex, "地理データベースのインストールに失敗しました。Reason: {Reason}", ex.FailureReason);
			return this.Fail(ex.FailureReason, ex.Message, progress);
		} catch (Exception ex) {
			var reason = ClassifyFailure(ex);
			this._logger.LogWarning(ex, "地理データベースのインストール中にエラーが発生しました。Reason: {Reason}", reason);
			return this.Fail(reason, ex.Message, progress);
		} finally {
			if (downloadTempPath is not null) {
				SafeFileUtility.TryDelete(downloadTempPath);
			}
			if (decompressedTempPath is not null) {
				SafeFileUtility.TryDelete(decompressedTempPath);
			}

			lock (this._ctsSync) {
				if (ReferenceEquals(this._activeTransferCts, transferCts)) {
					this._activeTransferCts = null;
				}
			}

			try {
				this._installLock.Release();
			} catch (ObjectDisposedException) {
				// 破棄済みの場合は無視する
			}
		}
	}

	/// <summary>
	/// 一時フォルダ内の <c>geocoding</c> サブフォルダを作成し、残存している古い <c>*.tmp</c> ファイルを掃除します。
	/// </summary>
	private string PrepareTemporaryDirectory() {
		var configured = this._pathConfig.TemporaryFolderPath.Value;
		var tempRoot = string.IsNullOrWhiteSpace(configured)
			? Path.Combine(this._appPathProvider.BaseDirectory, "temp")
			: configured;
		var geocodingTempDir = Path.Combine(tempRoot, TempSubdirectoryName);
		Directory.CreateDirectory(geocodingTempDir);

		try {
			foreach (var staleFile in Directory.EnumerateFiles(geocodingTempDir, "*.tmp")) {
				SafeFileUtility.TryDelete(staleFile);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogDebug(ex, "古い一時ファイルの掃除をスキップしました: {Directory}", geocodingTempDir);
		}

		return geocodingTempDir;
	}

	/// <summary>
	/// パックファイルをストリーミングダウンロードし、サイズと SHA-256 を検証します。
	/// </summary>
	private async Task DownloadPackToFileAsync(
		Uri packUri,
		long expectedBytes,
		string expectedSha256,
		string destinationTempPath,
		IProgress<GeocodingDatabaseProgress>? progress,
		CancellationToken cancellationToken) {
		this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Downloading, 0, expectedBytes), progress);

		using var request = new HttpRequestMessage(HttpMethod.Get, packUri);
		using var readTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		readTimeoutCts.CancelAfter(this._readIdleTimeout);

		HttpResponseMessage response;
		try {
			response = await this._httpClient
				.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, readTimeoutCts.Token)
				.ConfigureAwait(false);
		} catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && readTimeoutCts.IsCancellationRequested) {
			throw new TimeoutException("ダウンロード応答の待機がタイムアウトしました。");
		}

		using (response) {
			if (!response.IsSuccessStatusCode) {
				throw new HttpRequestException($"パックのダウンロードに失敗しました (HTTP {(int)response.StatusCode})。", null, response.StatusCode);
			}

			if (response.RequestMessage?.RequestUri is { } finalUri
				&& !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) {
				throw new GeocodingTransferException(GeocodingDatabaseFailureReason.Network, "HTTPS 以外へのリダイレクトは許可されていません。");
			}

			if (response.Content.Headers.ContentLength is { } contentLength && contentLength != expectedBytes) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.HashMismatch,
					$"ダウンロードサイズがマニフェストと一致しません（期待: {expectedBytes}, Content-Length: {contentLength}）。");
			}

			var totalRead = 0L;
			using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			var buffer = new byte[DownloadBufferSize];
			var stopwatch = Stopwatch.StartNew();
			var lastReportMs = 0L;
			var lastRatio = 0.0;

			await using (var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
			await using (var output = new FileStream(destinationTempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, DownloadBufferSize, useAsync: true)) {
				while (true) {
					readTimeoutCts.CancelAfter(this._readIdleTimeout);
					int read;
					try {
						read = await responseStream.ReadAsync(buffer.AsMemory(0, buffer.Length), readTimeoutCts.Token).ConfigureAwait(false);
					} catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && readTimeoutCts.IsCancellationRequested) {
						throw new TimeoutException("ダウンロードの受信が一定時間停止しました。");
					} finally {
						if (!readTimeoutCts.IsCancellationRequested) {
							readTimeoutCts.CancelAfter(Timeout.InfiniteTimeSpan);
						}
					}

					if (read == 0) {
						break;
					}

					if (read > expectedBytes - totalRead) {
						throw new GeocodingTransferException(
							GeocodingDatabaseFailureReason.HashMismatch,
							$"ダウンロードサイズがマニフェストの上限（{expectedBytes} バイト）を超えました。");
					}

					await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
					hasher.AppendData(buffer, 0, read);
					totalRead += read;

					this.ReportThrottledProgress(
						GeocodingDatabaseTransferStage.Downloading,
						totalRead,
						expectedBytes,
						stopwatch,
						ref lastReportMs,
						ref lastRatio,
						progress);
				}

				await output.FlushAsync(cancellationToken).ConfigureAwait(false);
			}

			this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.VerifyingDownload, totalRead, expectedBytes), progress);

			if (totalRead != expectedBytes) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.HashMismatch,
					$"ダウンロードサイズが一致しません（期待: {expectedBytes}, 実際: {totalRead}）。");
			}

			var actualSha = Convert.ToHexStringLower(hasher.GetHashAndReset());
			if (!string.Equals(actualSha, expectedSha256, StringComparison.Ordinal)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.HashMismatch,
					"ダウンロードファイルの SHA-256 ハッシュが一致しません。");
			}
		}
	}

	/// <summary>
	/// Zstandard 圧縮ファイルをストリーミング展開し、展開後のサイズと SHA-256 を検証します。
	/// </summary>
	private Task DecompressZstdAsync(
		string compressedPath,
		string outputPath,
		long expectedBytes,
		string expectedSha256,
		IProgress<GeocodingDatabaseProgress>? progress,
		CancellationToken cancellationToken) {
		return Task.Run(() => {
			var totalWritten = 0L;
			using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			var buffer = new byte[DecompressBufferSize];
			var stopwatch = Stopwatch.StartNew();
			var lastReportMs = 0L;
			var lastRatio = 0.0;

			using (var input = new FileStream(compressedPath, FileMode.Open, FileAccess.Read, FileShare.Read, DecompressBufferSize))
			using (var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, DecompressBufferSize))
			using (var decompressionStream = new DecompressionStream(input, bufferSize: 0, checkEndOfStream: true, leaveOpen: true)) {
				while (true) {
					cancellationToken.ThrowIfCancellationRequested();
					var read = decompressionStream.Read(buffer, 0, buffer.Length);
					if (read == 0) {
						break;
					}

					if (read > expectedBytes - totalWritten) {
						throw new GeocodingTransferException(
							GeocodingDatabaseFailureReason.HashMismatch,
							$"展開後のファイルサイズがマニフェストの上限（{expectedBytes} バイト）を超えました。");
					}

					output.Write(buffer, 0, read);
					hasher.AppendData(buffer, 0, read);
					totalWritten += read;

					this.ReportThrottledProgress(
						GeocodingDatabaseTransferStage.Decompressing,
						totalWritten,
						expectedBytes,
						stopwatch,
						ref lastReportMs,
						ref lastRatio,
						progress);
				}

				output.Flush(flushToDisk: true);
			}

			if (totalWritten != expectedBytes) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.HashMismatch,
					$"展開後のファイルサイズが一致しません（期待: {expectedBytes}, 実際: {totalWritten}）。");
			}

			var actualSha = Convert.ToHexStringLower(hasher.GetHashAndReset());
			if (!string.Equals(actualSha, expectedSha256, StringComparison.Ordinal)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.HashMismatch,
					"展開後データベースの SHA-256 ハッシュが一致しません。");
			}
		}, cancellationToken);
	}

	/// <summary>
	/// 配置候補の SQLite ファイルの必須テーブル・<c>meta</c> 情報を検証し、インストール済み情報を返します。
	/// </summary>
	private static InstalledGeocodingDatabaseInfo ValidateAndReadDatabaseInfo(string candidateDbPath, string expectedPackId, long fileSizeBytes) {
		try {
			using var connection = OpenReadOnlyConnection(candidateDbPath);

			var tables = ReadTableNames(connection);
			foreach (var required in RequiredTables) {
				if (!tables.Contains(required)) {
					throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidDatabase, $"必須テーブルが不足しています: {required}");
				}
			}

			using (var countCmd = connection.CreateCommand()) {
				countCmd.CommandText = "SELECT COUNT(*) FROM subtypes";
				_ = countCmd.ExecuteScalar();
			}

			var meta = ReadMeta(connection);
			if (!meta.TryGetValue("schema_version", out var schemaVersion)
				|| !string.Equals(schemaVersion, ExpectedSchemaVersionText, StringComparison.Ordinal)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.InvalidDatabase,
					$"未対応の schema_version です: {schemaVersion ?? "(null)"}");
			}

			if (!meta.TryGetValue("geometry_format", out var geometryFormat)
				|| !string.Equals(geometryFormat, ExpectedGeometryFormat, StringComparison.Ordinal)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.InvalidDatabase,
					$"未対応の geometry_format です: {geometryFormat ?? "(null)"}");
			}

			if (meta.TryGetValue("coord_scale", out var rawScale)
				&& (!int.TryParse(rawScale, NumberStyles.Integer, CultureInfo.InvariantCulture, out var coordScale) || coordScale <= 0)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.InvalidDatabase,
					$"不正な coord_scale です: {rawScale}");
			}

			if (meta.TryGetValue("pack_id", out var actualPackId)
				&& !string.Equals(actualPackId, expectedPackId, StringComparison.Ordinal)) {
				throw new GeocodingTransferException(
					GeocodingDatabaseFailureReason.InvalidDatabase,
					$"pack_id が一致しません（期待: {expectedPackId}, 実際: {actualPackId}）。");
			}

			return BuildInstalledInfo(meta, expectedPackId, fileSizeBytes);
		} catch (GeocodingTransferException) {
			throw;
		} catch (SqliteException ex) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidDatabase, $"地理データベースの検証に失敗しました: {ex.Message}", ex);
		}
	}

	/// <summary>
	/// 配置済みの <c>geocoding.db</c> からメタ情報を読み取ります。未存在または破損時は <see langword="null"/> を返します。
	/// </summary>
	private InstalledGeocodingDatabaseInfo? ReadInstalledInfoCore(string dbPath) {
		if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath)) {
			return null;
		}

		try {
			var fileInfo = new FileInfo(dbPath);
			using var connection = OpenReadOnlyConnection(fileInfo.FullName);
			var tables = ReadTableNames(connection);
			if (!tables.Contains("meta")) {
				return null;
			}

			var meta = ReadMeta(connection);
			return BuildInstalledInfo(meta, fallbackPackId: string.Empty, fileInfo.Length);
		} catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "配置済み地理データベースの情報を読み取れませんでした: {Path}", dbPath);
			return null;
		}
	}

	/// <summary>
	/// <c>meta</c> 辞書から <see cref="InstalledGeocodingDatabaseInfo"/> を組み立てます。
	/// </summary>
	private static InstalledGeocodingDatabaseInfo BuildInstalledInfo(
		Dictionary<string, string> meta,
		string fallbackPackId,
		long fileSizeBytes) {
		DateTimeOffset? builtAt = null;
		if (meta.TryGetValue("built_at", out var rawBuiltAt)
			&& DateTimeOffset.TryParse(rawBuiltAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedBuiltAt)) {
			builtAt = parsedBuiltAt;
		}

		return new InstalledGeocodingDatabaseInfo {
			PackId = meta.TryGetValue("pack_id", out var packId) && !string.IsNullOrWhiteSpace(packId) ? packId : fallbackPackId,
			SchemaVersion = meta.GetValueOrDefault("schema_version", string.Empty),
			GeometryFormat = meta.GetValueOrDefault("geometry_format", string.Empty),
			OvertureRelease = meta.GetValueOrDefault("overture_release"),
			BuiltAt = builtAt,
			Countries = meta.GetValueOrDefault("countries"),
			Subtypes = meta.GetValueOrDefault("subtypes"),
			License = meta.GetValueOrDefault("license"),
			FileSizeBytes = fileSizeBytes,
		};
	}

	/// <summary>
	/// SQLite ファイルを読み取り専用・非プール接続で開きます。
	/// </summary>
	private static SqliteConnection OpenReadOnlyConnection(string filePath) {
		var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
			DataSource = filePath,
			Mode = SqliteOpenMode.ReadOnly,
			Pooling = false,
		}.ConnectionString);
		try {
			connection.Open();
			return connection;
		} catch {
			connection.Dispose();
			throw;
		}
	}

	/// <summary>
	/// データベース内のテーブル名一覧を取得します。
	/// </summary>
	private static HashSet<string> ReadTableNames(SqliteConnection connection) {
		var tables = new HashSet<string>(StringComparer.Ordinal);
		using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
		using var reader = cmd.ExecuteReader();
		while (reader.Read()) {
			tables.Add(reader.GetString(0));
		}
		return tables;
	}

	/// <summary>
	/// <c>meta</c> テーブルの全キー・値を読み込みます。
	/// </summary>
	private static Dictionary<string, string> ReadMeta(SqliteConnection connection) {
		var result = new Dictionary<string, string>(StringComparer.Ordinal);
		using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT key, value FROM meta";
		using var reader = cmd.ExecuteReader();
		while (reader.Read()) {
			result[reader.GetString(0)] = reader.GetString(1);
		}
		return result;
	}

	/// <summary>
	/// マニフェスト DTO を検証して公開モデルへ変換します。
	/// </summary>
	private static GeocodingManifest ValidateAndConvertManifest(GeocodingManifestDto? dto, Uri manifestUri) {
		if (dto is null) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "マニフェストの内容が空です。");
		}
		if (dto.SchemaVersion != ExpectedSchemaVersion) {
			throw new GeocodingTransferException(
				GeocodingDatabaseFailureReason.InvalidManifest,
				$"未対応の schemaVersion です: {dto.SchemaVersion}");
		}
		if (!string.Equals(dto.GeometryFormat, ExpectedGeometryFormat, StringComparison.Ordinal)) {
			throw new GeocodingTransferException(
				GeocodingDatabaseFailureReason.InvalidManifest,
				$"未対応の geometryFormat です: {dto.GeometryFormat ?? "(null)"}");
		}
		if (string.IsNullOrWhiteSpace(dto.OvertureRelease)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "overtureRelease が指定されていません。");
		}
		if (dto.Packs is null || dto.Packs.Count == 0) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "packs が空です。");
		}

		DateTimeOffset? generatedAt = null;
		if (!string.IsNullOrWhiteSpace(dto.GeneratedAt)
			&& DateTimeOffset.TryParse(dto.GeneratedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedGeneratedAt)) {
			generatedAt = parsedGeneratedAt;
		}

		var packs = new List<GeocodingPackInfo>(dto.Packs.Count);
		var seenIds = new HashSet<string>(StringComparer.Ordinal);
		foreach (var packDto in dto.Packs) {
			var coordScale = packDto.CoordScale ?? DefaultCoordScale;
			var toleranceScale = packDto.ToleranceScale ?? 1.0;
			var pack = new GeocodingPackInfo {
				Id = packDto.Id ?? string.Empty,
				Countries = packDto.Countries ?? string.Empty,
				Subtypes = packDto.Subtypes ?? string.Empty,
				CoordScale = coordScale,
				ToleranceScale = toleranceScale,
				GeometryMode = packDto.GeometryMode ?? string.Empty,
				DivisionsCount = packDto.DivisionsCount,
				PolygonsCount = packDto.PolygonsCount,
				Compression = (packDto.Compression ?? string.Empty).ToLowerInvariant(),
				FileName = packDto.FileName ?? string.Empty,
				DownloadBytes = packDto.DownloadBytes,
				DownloadSha256 = (packDto.DownloadSha256 ?? string.Empty).ToLowerInvariant(),
				UncompressedBytes = packDto.UncompressedBytes,
				UncompressedSha256 = (packDto.UncompressedSha256 ?? string.Empty).ToLowerInvariant(),
				Url = packDto.Url ?? string.Empty,
			};

			_ = ValidatePackInfo(pack, manifestUri);
			if (!seenIds.Add(pack.Id)) {
				throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"パック識別子が重複しています: {pack.Id}");
			}
			packs.Add(pack);
		}

		return new GeocodingManifest {
			SchemaVersion = dto.SchemaVersion,
			GeometryFormat = ExpectedGeometryFormat,
			OvertureRelease = dto.OvertureRelease,
			GeneratedAt = generatedAt,
			License = dto.License ?? string.Empty,
			Packs = packs,
		};
	}

	/// <summary>
	/// パック情報の必須項目・圧縮形式・サイズ上限・SHA-256 形式・URL 安全性を検証します。
	/// </summary>
	private static Uri ValidatePackInfo(GeocodingPackInfo pack, Uri manifestUri) {
		if (string.IsNullOrWhiteSpace(pack.Id)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "パック識別子が空です。");
		}
		if (string.IsNullOrWhiteSpace(pack.FileName)
			|| pack.FileName.Contains("..", StringComparison.Ordinal)
			|| !string.Equals(Path.GetFileName(pack.FileName), pack.FileName, StringComparison.Ordinal)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"fileName が不正です: {pack.FileName}");
		}

		var compression = pack.Compression.ToLowerInvariant();
		if (compression is not ("zstd" or "none")) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"未対応の圧縮形式です: {pack.Compression}");
		}

		if (pack.DownloadBytes is <= 0 or > MaxDownloadBytes) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"downloadBytes が範囲外です: {pack.DownloadBytes}");
		}
		if (pack.UncompressedBytes is <= 0 or > MaxUncompressedBytes) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"uncompressedBytes が範囲外です: {pack.UncompressedBytes}");
		}
		if (!IsValidSha256Hex(pack.DownloadSha256)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "downloadSha256 の形式が不正です。");
		}
		if (!IsValidSha256Hex(pack.UncompressedSha256)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "uncompressedSha256 の形式が不正です。");
		}
		if (string.Equals(compression, "none", StringComparison.Ordinal)
			&& (pack.DownloadBytes != pack.UncompressedBytes
				|| !string.Equals(pack.DownloadSha256, pack.UncompressedSha256, StringComparison.OrdinalIgnoreCase))) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "無圧縮パックのサイズまたは SHA-256 が一致しません。");
		}

		if (pack.CoordScale <= 0) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"coordScale が不正です: {pack.CoordScale}");
		}
		if (!double.IsFinite(pack.ToleranceScale) || pack.ToleranceScale < 0.0) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"toleranceScale が不正です: {pack.ToleranceScale}");
		}

		if (!Uri.TryCreate(pack.Url, UriKind.Absolute, out var packUri)
			|| !string.Equals(packUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"パック URL は HTTPS である必要があります: {pack.Url}");
		}
		if (!string.Equals(packUri.Host, manifestUri.Host, StringComparison.OrdinalIgnoreCase)) {
			throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, $"パック URL のホストがマニフェストと一致しません: {pack.Url}");
		}

		return packUri;
	}

	/// <summary>
	/// 64 文字の 16 進 SHA-256 文字列かどうかを判定します。
	/// </summary>
	private static bool IsValidSha256Hex(string? value) {
		if (value is null || value.Length != 64) {
			return false;
		}
		foreach (var ch in value) {
			if (!char.IsAsciiHexDigit(ch)) {
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// HTTP 応答ボディを上限バイト数以内で読み込みます。
	/// </summary>
	private static async Task<byte[]> ReadBoundedBytesAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken) {
		await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
		using var memory = new MemoryStream();
		var buffer = new byte[Math.Min(16 * 1024, maxBytes)];
		var totalRead = 0;

		while (true) {
			var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
			if (read == 0) {
				break;
			}
			totalRead += read;
			if (totalRead > maxBytes) {
				throw new GeocodingTransferException(GeocodingDatabaseFailureReason.InvalidManifest, "マニフェストのサイズが上限を超えています。");
			}
			await memory.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
		}

		return memory.ToArray();
	}

	/// <summary>
	/// 一時的なファイルロックに備えてリトライしながらファイルを削除します。
	/// </summary>
	private static async Task DeleteWithRetryAsync(string path, CancellationToken cancellationToken) {
		for (var attempt = 1; ; attempt++) {
			try {
				if (File.Exists(path)) {
					File.Delete(path);
				}
				return;
			} catch (Exception ex) when (attempt < DeleteAttemptCount && ex is IOException or UnauthorizedAccessException) {
				await Task.Delay(DeleteRetryDelay, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// 発生した例外から失敗理由を分類します。
	/// </summary>
	internal static GeocodingDatabaseFailureReason ClassifyFailure(Exception exception) {
		const int errorDiskFull = unchecked((int)0x80070070);
		const int errorHandleDiskFull = unchecked((int)0x80070027);
		const int linuxEnospc = 28;

		for (var current = exception; current is not null; current = current.InnerException) {
			switch (current) {
				case GeocodingTransferException transferEx:
					return transferEx.FailureReason;
				case SharpCompressException:
				case EndOfStreamException:
				case InvalidDataException:
					return GeocodingDatabaseFailureReason.DecompressionFailed;
				case SqliteException:
					return GeocodingDatabaseFailureReason.InvalidDatabase;
				case UnauthorizedAccessException:
					return GeocodingDatabaseFailureReason.AccessDenied;
				case IOException io when io.HResult is errorDiskFull or errorHandleDiskFull || io.HResult == linuxEnospc:
					return GeocodingDatabaseFailureReason.DiskFull;
				case HttpRequestException:
				case HttpIOException:
				case System.Net.Sockets.SocketException:
				case TimeoutException:
					return GeocodingDatabaseFailureReason.Network;
			}
		}

		return GeocodingDatabaseFailureReason.Unknown;
	}

	/// <summary>
	/// ダウンロード・展開用の <see cref="HttpClient"/> を生成します。
	/// </summary>
	private static HttpClient CreateHttpClient(Version currentVersion, HttpMessageHandler? handler) {
		var client = handler is null
			? new HttpClient()
			: new HttpClient(handler, disposeHandler: false);
		client.Timeout = Timeout.InfiniteTimeSpan;

		var versionText = AppUpdateService.FormatVersion(currentVersion);
		client.DefaultRequestHeaders.UserAgent.ParseAdd(AppLinkConstants.CreateUserAgent(versionText));
		return client;
	}

	/// <summary>
	/// 進捗通知を 100ms 間隔または 1% 以上変化時・完了時に間引いて反映します。
	/// </summary>
	private void ReportThrottledProgress(
		GeocodingDatabaseTransferStage stage,
		long processedBytes,
		long totalBytes,
		Stopwatch stopwatch,
		ref long lastReportMs,
		ref double lastRatio,
		IProgress<GeocodingDatabaseProgress>? progress) {
		var ratio = totalBytes > 0 ? Math.Clamp((double)processedBytes / totalBytes, 0.0, 1.0) : 0.0;
		var elapsedMs = stopwatch.ElapsedMilliseconds;
		if (processedBytes >= totalBytes
			|| elapsedMs - lastReportMs >= ProgressIntervalMs
			|| Math.Abs(ratio - lastRatio) >= ProgressMinDelta) {
			lastReportMs = elapsedMs;
			lastRatio = ratio;
			this.ReportProgress(new GeocodingDatabaseProgress(stage, processedBytes, totalBytes), progress);
		}
	}

	/// <summary>
	/// 現在の段階と進捗情報をリアクティブプロパティおよびコールバックへ反映します。
	/// </summary>
	private void ReportProgress(GeocodingDatabaseProgress info, IProgress<GeocodingDatabaseProgress>? progress) {
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._progress.Value = info;
			this._currentStage.Value = info.Stage;
		}
		progress?.Report(info);
	}

	/// <summary>
	/// キャンセル状態へ遷移させます。
	/// </summary>
	private void SetCanceled(IProgress<GeocodingDatabaseProgress>? progress) {
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._failureReason.Value = GeocodingDatabaseFailureReason.None;
		}
		this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Canceled), progress);
	}

	/// <summary>
	/// 失敗理由を先に設定してから失敗状態へ遷移し、結果オブジェクトを返します。
	/// </summary>
	private GeocodingDatabaseInstallResult Fail(
		GeocodingDatabaseFailureReason reason,
		string? errorMessage,
		IProgress<GeocodingDatabaseProgress>? progress) {
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._failureReason.Value = reason;
		}
		this.ReportProgress(new GeocodingDatabaseProgress(GeocodingDatabaseTransferStage.Failed), progress);
		return new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Failed, FailureReason: reason, ErrorMessage: errorMessage);
	}

	/// <summary>
	/// 失敗理由を明示した内部例外です。
	/// </summary>
	private sealed class GeocodingTransferException(
		GeocodingDatabaseFailureReason failureReason,
		string message,
		Exception? innerException = null) : Exception(message, innerException) {
		public GeocodingDatabaseFailureReason FailureReason {
			get;
		} = failureReason;
	}
}