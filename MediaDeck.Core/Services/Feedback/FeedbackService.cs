using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Statistics;
using MediaDeck.Core.Services.Logging;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Feedback;

/// <summary>
/// フィードバック用の環境情報・統計情報・ログ取得およびHTTP送信を行うサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IFeedbackService))]
public class FeedbackService : ServiceBase, IFeedbackService {
	/// <summary>
	/// デフォルトのフィードバック送信先エンドポイントURL
	/// </summary>
#if DEBUG
	public const string DefaultEndpointUrl = "http://mediadeck-dev.internal/api/feedback";
#else
	public const string DefaultEndpointUrl = "https://mediadeck.xm-i.net/api/feedback";
#endif

	private readonly IAppPathProvider _appPathProvider;
	private readonly LibraryStatisticsService _libraryStatisticsService;
	private readonly FolderManagerConfigModel _folderManagerConfig;
	private readonly ILogger<FeedbackService> _logger;
	private readonly HttpClient _httpClient;
	private readonly string _endpointUrl;

	/// <summary>
	/// <see cref="FeedbackService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー</param>
	/// <param name="libraryStatisticsService">ライブラリ統計集計サービス</param>
	/// <param name="folderManagerConfig">フォルダ管理設定</param>
	/// <param name="logger">ロガー</param>
	public FeedbackService(
		IAppPathProvider appPathProvider,
		LibraryStatisticsService libraryStatisticsService,
		FolderManagerConfigModel folderManagerConfig,
		ILogger<FeedbackService> logger) {
		this._appPathProvider = appPathProvider;
		this._libraryStatisticsService = libraryStatisticsService;
		this._folderManagerConfig = folderManagerConfig;
		this._logger = logger;
		this._endpointUrl = DefaultEndpointUrl;
		this._httpClient = new HttpClient().AddTo(this.CompositeDisposable);
		this._httpClient.Timeout = TimeSpan.FromSeconds(30);
	}

	/// <summary>
	/// 単体テスト用に <see cref="HttpMessageHandler"/> および送信先URLを指定して <see cref="FeedbackService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー</param>
	/// <param name="libraryStatisticsService">ライブラリ統計集計サービス</param>
	/// <param name="folderManagerConfig">フォルダ管理設定</param>
	/// <param name="logger">ロガー</param>
	/// <param name="httpMessageHandler">HTTPメッセージハンドラー</param>
	/// <param name="endpointUrl">送信先エンドポイントURL</param>
	internal FeedbackService(
		IAppPathProvider appPathProvider,
		LibraryStatisticsService libraryStatisticsService,
		FolderManagerConfigModel folderManagerConfig,
		ILogger<FeedbackService> logger,
		HttpMessageHandler httpMessageHandler,
		string endpointUrl = DefaultEndpointUrl) {
		this._appPathProvider = appPathProvider;
		this._libraryStatisticsService = libraryStatisticsService;
		this._folderManagerConfig = folderManagerConfig;
		this._logger = logger;
		this._endpointUrl = endpointUrl;
		this._httpClient = new HttpClient(httpMessageHandler, disposeHandler: false).AddTo(this.CompositeDisposable);
		this._httpClient.Timeout = TimeSpan.FromSeconds(30);
	}

	/// <inheritdoc />
	public string GetEnvironmentInfo() {
		var appVersion = Assembly.GetEntryAssembly()?.GetName().Version?.ToString()
			?? typeof(FeedbackService).Assembly.GetName().Version?.ToString()
			?? "Unknown";

		var sb = new StringBuilder();
		sb.AppendLine($"App Version: {appVersion}");
		sb.AppendLine($"OS: {RuntimeInformation.OSDescription}");
		sb.AppendLine($"OS Architecture: {RuntimeInformation.OSArchitecture}");
		sb.AppendLine($"Process Architecture: {RuntimeInformation.ProcessArchitecture}");
		sb.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
		sb.AppendLine($"Culture: {CultureInfo.CurrentUICulture.Name}");
		return sb.ToString().TrimEnd();
	}

	/// <inheritdoc />
	public async Task<string> GetStatisticsInfoAsync(CancellationToken cancellationToken = default) {
		// ObservableList はスレッドセーフではないため、最初の await の前に呼び出し元スレッド上で件数を取得する
		var watchedFolderCount = this._folderManagerConfig.Folders.Count;

		try {
			var overview = await this._libraryStatisticsService.GetOverviewAsync(cancellationToken).ConfigureAwait(false);
			var databaseSizeText = this.FormatDatabaseSize();
			return FormatStatisticsInfo(overview, watchedFolderCount, databaseSizeText);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "ライブラリ統計情報の取得に失敗しました。");
			return string.Empty;
		}
	}

	/// <summary>
	/// ライブラリ概要統計をプライバシーに配慮した固定英語・不変カルチャ書式のテキストへ整形します。
	/// </summary>
	/// <param name="overview">ライブラリ概要統計</param>
	/// <param name="watchedFolderCount">監視フォルダ数</param>
	/// <param name="databaseSizeText">整形済みの DB ファイルサイズ文字列</param>
	/// <returns>整形された統計情報テキスト</returns>
	internal static string FormatStatisticsInfo(LibraryOverviewStatistics overview, int watchedFolderCount, string databaseSizeText) {
		var sb = new StringBuilder();
		sb.AppendLine($"Total Items: {FormatInvariantCount(overview.TotalCount)}");
		sb.AppendLine($"Total Media Size: {FormatInvariantFileSize(overview.TotalFileSize)}");
		if (overview.MediaTypes.Count == 0) {
			sb.AppendLine("Media Types: None");
		} else {
			sb.AppendLine("Media Types:");
			foreach (var mediaType in overview.MediaTypes) {
				sb.AppendLine($"  {mediaType.MediaType}: {FormatInvariantCount(mediaType.Count)} ({FormatInvariantFileSize(mediaType.FileSize)})");
			}
		}
		sb.AppendLine($"Missing Items: {FormatInvariantCount(overview.MissingCount)}");
		sb.AppendLine($"Tags: {FormatInvariantCount(overview.TagCount)}");
		sb.AppendLine($"Tag Categories: {FormatInvariantCount(overview.TagCategoryCount)}");
		sb.AppendLine($"Albums: {FormatInvariantCount(overview.AlbumCount)} (Smart: {FormatInvariantCount(overview.SmartAlbumCount)})");
		sb.AppendLine($"Watched Folders: {FormatInvariantCount(watchedFolderCount)}");
		sb.AppendLine($"Database Size: {databaseSizeText}");
		return sb.ToString().TrimEnd();
	}

	/// <summary>
	/// SQLite データベースファイル（および存在する場合は WAL ファイル）のサイズを整形して返します。
	/// </summary>
	/// <returns>整形されたサイズ文字列。取得できない場合は <c>"N/A"</c></returns>
	private string FormatDatabaseSize() {
		try {
			var dbPath = this._appPathProvider.DatabaseFilePath;
			if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath)) {
				return "N/A";
			}

			var formattedDbSize = FormatInvariantFileSize(new FileInfo(dbPath).Length);
			var walPath = dbPath + "-wal";
			if (File.Exists(walPath)) {
				var walSize = new FileInfo(walPath).Length;
				if (walSize > 0) {
					return $"{formattedDbSize} (WAL: {FormatInvariantFileSize(walSize)})";
				}
			}

			return formattedDbSize;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "データベースファイルサイズの取得に失敗しました。");
			return "N/A";
		}
	}

	/// <summary>
	/// 件数を不変カルチャの桁区切り文字列へ変換します。
	/// </summary>
	/// <param name="count">件数</param>
	/// <returns>整形された件数文字列</returns>
	private static string FormatInvariantCount(long count) {
		return count.ToString("N0", CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// バイト数を不変カルチャの単位・数値書式で整形します。
	/// </summary>
	/// <param name="bytes">バイト数</param>
	/// <returns>整形されたファイルサイズ文字列</returns>
	private static string FormatInvariantFileSize(long bytes) {
		return FileSizeText.Format(bytes, CultureInfo.InvariantCulture, CultureInfo.InvariantCulture);
	}

	/// <inheritdoc />
	public async Task<string> GetRecentLogsAsync(int maxLines = 100, CancellationToken cancellationToken = default) {
		if (maxLines <= 0) {
			return string.Empty;
		}

		var logDirectory = Path.Combine(this._appPathProvider.BaseDirectory, "log");
		if (!Directory.Exists(logDirectory)) {
			return string.Empty;
		}

		try {
			var latestLogFile = new DirectoryInfo(logDirectory)
				.EnumerateFiles("*.log")
				.OrderByDescending(file => file.LastWriteTimeUtc)
				.FirstOrDefault();

			if (latestLogFile == null) {
				return string.Empty;
			}

			using var fileStream = new FileStream(
				latestLogFile.FullName,
				FileMode.Open,
				FileAccess.Read,
				FileShare.ReadWrite | FileShare.Delete);
			using var reader = new StreamReader(fileStream, Encoding.UTF8);

			var lines = new Queue<string>(maxLines);
			while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line) {
				if (lines.Count == maxLines) {
					lines.Dequeue();
				}
				lines.Enqueue(line);
			}

			// ログのファイルパスにはユーザー名が含まれるため、送信前（プレビューの時点）で伏せる
			return MaskUserInformation(
				string.Join(Environment.NewLine, lines),
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "直近のログファイルの読み込みに失敗しました。");
			return string.Empty;
		}
	}

	/// <summary>
	/// テキスト中のユーザープロファイルのパスと、"Users" 配下のユーザー名を伏せます。
	/// </summary>
	/// <param name="text">対象のテキスト</param>
	/// <param name="userProfilePath">ユーザープロファイルのパス（例: C:\Users\name）。空の場合は置き換えない</param>
	/// <returns>伏せたテキスト</returns>
	internal static string MaskUserInformation(string text, string? userProfilePath) {
		return UserInformationMasker.Mask(text, userProfilePath);
	}

	/// <inheritdoc />
	public async Task<bool> SendFeedbackAsync(FeedbackPayload payload, CancellationToken cancellationToken = default) {
		try {
			var json = JsonSerializer.Serialize(payload, FeedbackJsonSerializerContext.Default.FeedbackPayload);
			using var content = new StringContent(json, Encoding.UTF8, "application/json");
			using var response = await this._httpClient.PostAsync(this._endpointUrl, content, cancellationToken).ConfigureAwait(false);

			if (response.IsSuccessStatusCode) {
				return true;
			}

			this._logger.LogWarning("フィードバック送信に失敗しました。StatusCode: {StatusCode}", response.StatusCode);
			return false;
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (Exception ex) {
			this._logger.LogError(ex, "フィードバック送信中にエラーが発生しました。");
			return false;
		}
	}
}