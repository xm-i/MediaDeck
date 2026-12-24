using System.Net;
using System.Text.Json;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Statistics;
using MediaDeck.Core.Services.Feedback;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Feedback;

/// <summary>
/// <see cref="FeedbackService"/> の単体テストクラス
/// </summary>
public sealed class FeedbackServiceTests : IDisposable {
	private readonly StubAppPathProvider _appPathProvider;
	private readonly SqliteTestDbFactory _dbFactory;
	private readonly LibraryStatisticsService _statisticsService;
	private readonly FolderManagerConfigModel _folderManagerConfig;

	/// <summary>
	/// <see cref="FeedbackServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FeedbackServiceTests() {
		this._appPathProvider = new StubAppPathProvider();
		this._dbFactory = new SqliteTestDbFactory();
		this._statisticsService = new LibraryStatisticsService(this._dbFactory);
		this._folderManagerConfig = new FolderManagerConfigModel();
	}

	/// <summary>
	/// テスト終了時に一時ディレクトリとテスト用データベースをクリーンアップします。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
		this._appPathProvider.Cleanup();
	}

	/// <summary>
	/// <see cref="FeedbackService.GetEnvironmentInfo"/> がアプリケーションおよびOS情報を含む文字列を返すことを確認します。
	/// </summary>
	[Fact]
	public void GetEnvironmentInfo_ReturnsApplicationAndOsInformation() {
		// Arrange
		using var service = this.CreateService();

		// Act
		var info = service.GetEnvironmentInfo();

		// Assert
		info.ShouldNotBeNullOrWhiteSpace();
		info.ShouldContain("App Version:");
		info.ShouldContain("OS:");
		info.ShouldContain("OS Architecture:");
		info.ShouldContain("Process Architecture:");
		info.ShouldContain("Runtime:");
		info.ShouldContain("Culture:");
	}

	/// <summary>
	/// <see cref="FeedbackService.GetStatisticsInfoAsync"/> が数値統計と DB サイズ（WAL あり・なし）を整形し、
	/// ファイルパス・フォルダパス・タグ名・カテゴリ名・アルバム名を含めないことを確認します。
	/// </summary>
	[Fact]
	public async Task GetStatisticsInfoAsync_FormatsNumericStatisticsWithoutSensitiveNames() {
		// Arrange
		const string secretFolderPath = "PrivateFolderSecret";
		const string secretFilePath = "SuperSecretPhoto.jpg";
		const string secretTagName = "SecretTagName";
		const string secretCategoryName = "SecretCategoryName";
		const string secretAlbumName = "SecretAlbumName";

		this._folderManagerConfig.Folders.Add(new FolderModel { FolderPath = Path.Combine(this._appPathProvider.BaseDirectory, secretFolderPath) });
		this._folderManagerConfig.Folders.Add(new FolderModel { FolderPath = Path.Combine(this._appPathProvider.BaseDirectory, "AnotherSecretFolder") });

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.TagCategories.Add(new TagCategory { TagCategoryId = 1, TagCategoryName = secretCategoryName, Detail = "", Tags = [] });
			db.Tags.AddRange(
				new Tag { TagId = 1, TagName = secretTagName, Detail = "", TagCategoryId = 1 },
				new Tag { TagId = 2, TagName = "SecondPrivateTag", Detail = "" });
			db.Albums.AddRange(
				new Album { AlbumId = 1, Path = secretAlbumName, SmartSearchConditionJson = null },
				new Album { AlbumId = 2, Path = "SecretSmartAlbum", SmartSearchConditionJson = "{}" });
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = Path.Combine(secretFolderPath, secretFilePath),
					DirectoryPath = secretFolderPath,
					Description = "PrivateDescription",
					IsUnderFolderGroup = false,
					FileSize = 1024,
					IsExists = true,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Video,
					FilePath = Path.Combine(secretFolderPath, "PrivateMovie.mp4"),
					DirectoryPath = secretFolderPath,
					Description = "",
					IsUnderFolderGroup = false,
					FileSize = 2048,
					IsExists = false,
				});
			await db.SaveChangesAsync();
		}

		await File.WriteAllBytesAsync(this._appPathProvider.DatabaseFilePath, new byte[2048]);
		using var service = this.CreateService();

		// Act (WAL なし)
		var withoutWal = await service.GetStatisticsInfoAsync();

		// Assert (WAL なし)
		withoutWal.ShouldContain("Total Items: 2");
		withoutWal.ShouldContain("Total Media Size: 3.00 KB");
		withoutWal.ShouldContain("Media Types:");
		withoutWal.ShouldContain("  Image: 1 (1.00 KB)");
		withoutWal.ShouldContain("  Video: 1 (2.00 KB)");
		withoutWal.ShouldContain("Missing Items: 1");
		withoutWal.ShouldContain("Tags: 2");
		withoutWal.ShouldContain("Tag Categories: 1");
		withoutWal.ShouldContain("Albums: 2 (Smart: 1)");
		withoutWal.ShouldContain("Watched Folders: 2");
		withoutWal.ShouldContain("Database Size: 2.00 KB");
		withoutWal.ShouldNotContain("WAL:");
		withoutWal.ShouldNotContain(secretFolderPath);
		withoutWal.ShouldNotContain(secretFilePath);
		withoutWal.ShouldNotContain(secretTagName);
		withoutWal.ShouldNotContain(secretCategoryName);
		withoutWal.ShouldNotContain(secretAlbumName);
		withoutWal.ShouldNotContain("AnotherSecretFolder");
		withoutWal.ShouldNotContain("PrivateMovie.mp4");
		withoutWal.ShouldNotContain("SecondPrivateTag");
		withoutWal.ShouldNotContain("SecretSmartAlbum");
		withoutWal.ShouldNotContain("PrivateDescription");

		// Act (WAL あり)
		await File.WriteAllBytesAsync(this._appPathProvider.DatabaseFilePath + "-wal", new byte[1024]);
		var withWal = await service.GetStatisticsInfoAsync();

		// Assert (WAL あり)
		withWal.ShouldContain("Database Size: 2.00 KB (WAL: 1.00 KB)");
	}

	/// <summary>
	/// 空のデータベースおよび DB ファイル未存在時に <c>Media Types: None</c> と <c>Database Size: N/A</c> を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task GetStatisticsInfoAsync_WhenEmptyAndNoDatabaseFile_ReturnsNoneAndNA() {
		// Arrange
		using var service = this.CreateService();

		// Act
		var result = await service.GetStatisticsInfoAsync();

		// Assert
		result.ShouldBe(string.Join(Environment.NewLine, [
			"Total Items: 0",
			"Total Media Size: 0 B",
			"Media Types: None",
			"Missing Items: 0",
			"Tags: 0",
			"Tag Categories: 0",
			"Albums: 0 (Smart: 0)",
			"Watched Folders: 0",
			"Database Size: N/A",
		]));
	}

	/// <summary>
	/// 統計取得がキャンセルされた場合に <see cref="OperationCanceledException"/> が送出されることを確認します。
	/// </summary>
	[Fact]
	public async Task GetStatisticsInfoAsync_WhenCancelled_ThrowsOperationCanceledException() {
		// Arrange
		using var service = this.CreateService();
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();

		// Act & Assert
		await Should.ThrowAsync<OperationCanceledException>(() => service.GetStatisticsInfoAsync(cts.Token));
	}

	/// <summary>
	/// <see cref="FeedbackService.GetRecentLogsAsync"/> が最新のログファイルから末尾の指定行数を取得できることを確認します。
	/// </summary>
	[Fact]
	public async Task GetRecentLogsAsync_ReturnsLastNLinesFromLatestLogFile() {
		// Arrange
		var logDir = Path.Combine(this._appPathProvider.BaseDirectory, "log");
		Directory.CreateDirectory(logDir);

		var olderFile = Path.Combine(logDir, "202601.log");
		await File.WriteAllLinesAsync(olderFile, ["old line 1", "old line 2"]);
		File.SetLastWriteTimeUtc(olderFile, DateTime.UtcNow.AddDays(-1));

		var latestFile = Path.Combine(logDir, "202602.log");
		await File.WriteAllLinesAsync(latestFile, ["line 1", "line 2", "line 3", "line 4", "line 5"]);
		File.SetLastWriteTimeUtc(latestFile, DateTime.UtcNow);

		using var service = this.CreateService();

		// Act
		var logs = await service.GetRecentLogsAsync(maxLines: 3);

		// Assert
		var expected = string.Join(Environment.NewLine, ["line 3", "line 4", "line 5"]);
		logs.ShouldBe(expected);
	}

	/// <summary>
	/// ログ中のユーザープロファイルのパスと Users 配下のユーザー名が伏せられることを確認します。
	/// </summary>
	[Fact]
	public void MaskUserInformation_MasksUserProfileAndUserNames() {
		var text = string.Join("\n", [
			@"Failed to scan folder: C:\Users\Taro\Pictures\2026",
			@"Config: c:\users\taro\AppData\Roaming\MediaDeck\MediaDeck.config",
			@"Other: D:\Users\Hanako\Videos\a.mp4",
			"No path here",
		]);

		var masked = FeedbackService.MaskUserInformation(text, @"C:\Users\Taro\");

		masked.ShouldNotContain("Taro", Case.Insensitive);
		masked.ShouldNotContain("Hanako");
		masked.ShouldContain(@"%USERPROFILE%\Pictures\2026");
		masked.ShouldContain(@"D:\Users\***\Videos\a.mp4");
		masked.ShouldContain("No path here");
	}

	/// <summary>
	/// ユーザープロファイルが空でも Users 配下のユーザー名は伏せられ、空文字列はそのまま返ることを確認します。
	/// </summary>
	[Fact]
	public void MaskUserInformation_WithoutProfile_MasksUsersFolderOnly() {
		FeedbackService.MaskUserInformation("/Users/someone/file.txt", null).ShouldBe("/Users/***/file.txt");
		FeedbackService.MaskUserInformation(string.Empty, "C:\\Users\\x").ShouldBe(string.Empty);
	}

	/// <summary>
	/// <see cref="FeedbackService.GetRecentLogsAsync"/> がログディレクトリ未存在時に空文字列を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task GetRecentLogsAsync_WhenLogDirectoryDoesNotExist_ReturnsEmptyString() {
		// Arrange
		using var service = this.CreateService();

		// Act
		var logs = await service.GetRecentLogsAsync();

		// Assert
		logs.ShouldBe(string.Empty);
	}

	/// <summary>
	/// <see cref="FeedbackService.GetRecentLogsAsync"/> がログファイル未存在時に空文字列を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task GetRecentLogsAsync_WhenNoLogFilesExist_ReturnsEmptyString() {
		// Arrange
		var logDir = Path.Combine(this._appPathProvider.BaseDirectory, "log");
		Directory.CreateDirectory(logDir);
		using var service = this.CreateService();

		// Act
		var logs = await service.GetRecentLogsAsync();

		// Assert
		logs.ShouldBe(string.Empty);
	}

	/// <summary>
	/// <see cref="FeedbackService.SendFeedbackAsync"/> が正しいJSONをPOSTし、HTTP 200で true を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task SendFeedbackAsync_PostsValidJsonAndReturnsTrueOn200() {
		// Arrange
		string? capturedBody = null;
		Uri? capturedUri = null;
		HttpMethod? capturedMethod = null;
		string? capturedContentType = null;

		using var handler = new StubHttpMessageHandler(async (request, ct) => {
			capturedMethod = request.Method;
			capturedUri = request.RequestUri;
			capturedContentType = request.Content?.Headers.ContentType?.MediaType;
			if (request.Content != null) {
				capturedBody = await request.Content.ReadAsStringAsync(ct);
			}
			return new HttpResponseMessage(HttpStatusCode.OK);
		});

		const string endpointUrl = "https://example.test/api/feedback";
		using var service = this.CreateService(handler, endpointUrl);

		var submittedAt = new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero);
		var payload = new FeedbackPayload {
			Category = "BugReport",
			Title = "Test Bug",
			Description = "Something went wrong",
			Contact = null,
			EnvironmentInfo = "OS: Windows",
			StatisticsInfo = "Total Items: 10",
			LogContent = "ERR sample log",
			ScreenshotBase64 = "AQID",
			SubmittedAt = submittedAt
		};

		// Act
		var result = await service.SendFeedbackAsync(payload);

		// Assert
		result.ShouldBeTrue();
		capturedMethod.ShouldBe(HttpMethod.Post);
		capturedUri.ShouldBe(new Uri(endpointUrl));
		capturedContentType.ShouldBe("application/json");
		capturedBody.ShouldNotBeNull();

		using var doc = JsonDocument.Parse(capturedBody);
		var root = doc.RootElement;
		root.GetProperty("category").GetString().ShouldBe("BugReport");
		root.GetProperty("title").GetString().ShouldBe("Test Bug");
		root.GetProperty("description").GetString().ShouldBe("Something went wrong");
		root.TryGetProperty("contact", out _).ShouldBeFalse();
		root.GetProperty("environmentInfo").GetString().ShouldBe("OS: Windows");
		root.GetProperty("statisticsInfo").GetString().ShouldBe("Total Items: 10");
		root.GetProperty("logContent").GetString().ShouldBe("ERR sample log");
		root.GetProperty("screenshotBase64").GetString().ShouldBe("AQID");
		root.GetProperty("submittedAt").GetDateTimeOffset().ShouldBe(submittedAt);
	}

	/// <summary>
	/// <see cref="FeedbackPayload.StatisticsInfo"/> が <c>null</c> のとき JSON から <c>statisticsInfo</c> プロパティが省略されることを確認します。
	/// </summary>
	[Fact]
	public async Task SendFeedbackAsync_WhenStatisticsInfoIsNull_OmitsProperty() {
		// Arrange
		string? capturedBody = null;
		using var handler = new StubHttpMessageHandler(async (request, ct) => {
			if (request.Content != null) {
				capturedBody = await request.Content.ReadAsStringAsync(ct);
			}
			return new HttpResponseMessage(HttpStatusCode.OK);
		});

		using var service = this.CreateService(handler, "https://example.test/api/feedback");
		var payload = new FeedbackPayload {
			Category = "BugReport",
			Title = "No Stats",
			Description = "Testing null statisticsInfo",
			StatisticsInfo = null,
			SubmittedAt = DateTimeOffset.UtcNow
		};

		// Act
		var result = await service.SendFeedbackAsync(payload);

		// Assert
		result.ShouldBeTrue();
		capturedBody.ShouldNotBeNull();
		using var doc = JsonDocument.Parse(capturedBody);
		doc.RootElement.TryGetProperty("statisticsInfo", out _).ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="FeedbackService.SendFeedbackAsync"/> がHTTP 500で false を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task SendFeedbackAsync_ReturnsFalseOn500() {
		// Arrange
		using var handler = new StubHttpMessageHandler((_, _) => {
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
		});

		using var service = this.CreateService(handler, "https://example.test/api/feedback");

		var payload = new FeedbackPayload {
			Category = "FeatureRequest",
			Title = "Feature",
			Description = "Add dark mode",
			SubmittedAt = DateTimeOffset.UtcNow
		};

		// Act
		var result = await service.SendFeedbackAsync(payload);

		// Assert
		result.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="FeedbackService.SendFeedbackAsync"/> がHTTP例外発生時に false を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task SendFeedbackAsync_ReturnsFalseWhenRequestThrows() {
		// Arrange
		using var handler = new StubHttpMessageHandler((_, _) => {
			throw new HttpRequestException("Network error");
		});

		using var service = this.CreateService(handler, "https://example.test/api/feedback");

		var payload = new FeedbackPayload {
			Category = "Other",
			Title = "Question",
			Description = "How does this work?",
			SubmittedAt = DateTimeOffset.UtcNow
		};

		// Act
		var result = await service.SendFeedbackAsync(payload);

		// Assert
		result.ShouldBeFalse();
	}

	/// <summary>
	/// ビルド構成に応じたデフォルトの送信先エンドポイントURLへ送信されることを確認します。
	/// </summary>
	[Fact]
	public async Task SendFeedbackAsync_UsesDefaultEndpointUrlForBuildConfiguration() {
		// Arrange
#if DEBUG
		const string expectedUrl = "http://mediadeck-dev.internal/api/feedback";
#else
		const string expectedUrl = "https://mediadeck.xm-i.net/api/feedback";
#endif
		FeedbackService.DefaultEndpointUrl.ShouldBe(expectedUrl);

		Uri? capturedUri = null;
		using var handler = new StubHttpMessageHandler((request, _) => {
			capturedUri = request.RequestUri;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		});

		using var service = new FeedbackService(
			this._appPathProvider,
			this._statisticsService,
			this._folderManagerConfig,
			NullLogger<FeedbackService>.Instance,
			handler);

		var payload = new FeedbackPayload {
			Category = "Other",
			Title = "Default endpoint check",
			Description = "Verify default endpoint URL.",
			SubmittedAt = DateTimeOffset.UtcNow
		};

		// Act
		var result = await service.SendFeedbackAsync(payload);

		// Assert
		result.ShouldBeTrue();
		capturedUri.ShouldBe(new Uri(expectedUrl));
	}

	/// <summary>
	/// テスト対象の <see cref="FeedbackService"/> を生成します。
	/// </summary>
	/// <returns>生成されたサービスインスタンス</returns>
	private FeedbackService CreateService() {
		return new FeedbackService(
			this._appPathProvider,
			this._statisticsService,
			this._folderManagerConfig,
			NullLogger<FeedbackService>.Instance);
	}

	/// <summary>
	/// テスト用の <see cref="HttpMessageHandler"/> とエンドポイントを指定して <see cref="FeedbackService"/> を生成します。
	/// </summary>
	/// <param name="handler">HTTP メッセージハンドラー</param>
	/// <param name="endpointUrl">送信先 URL</param>
	/// <returns>生成されたサービスインスタンス</returns>
	private FeedbackService CreateService(HttpMessageHandler handler, string endpointUrl) {
		return new FeedbackService(
			this._appPathProvider,
			this._statisticsService,
			this._folderManagerConfig,
			NullLogger<FeedbackService>.Instance,
			handler,
			endpointUrl);
	}

	/// <summary>
	/// 単体テスト用のスタブ <see cref="HttpMessageHandler"/>
	/// </summary>
	private sealed class StubHttpMessageHandler : HttpMessageHandler {
		private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

		/// <summary>
		/// <see cref="StubHttpMessageHandler"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="handler">リクエスト処理デリゲート</param>
		public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) {
			this._handler = handler;
		}

		/// <inheritdoc />
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
			return this._handler(request, cancellationToken);
		}
	}
}