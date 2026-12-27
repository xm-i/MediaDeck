using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.WebViewer.Localization;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Security;
using MediaDeck.WebViewer.Server;
using MediaDeck.WebViewer.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// ループバックで実際に <see cref="WebViewerServer"/> を起動し、認証と配信の振る舞いを検証する結合テスト。
/// </summary>
public sealed class WebViewerServerTests : IAsyncLifetime {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly WebViewerAccessControl _accessControl = new();
	private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeckWebViewerTest_{Guid.NewGuid():N}");
	private readonly byte[] _videoBytes = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray();
	private BrowserImageConverter? _imageConverter;
	private WebViewerPageReader? _pageReader;
	private HlsTranscoder? _videoTranscoder;
	private WebViewerServer? _server;
	private readonly WebViewerActivityMonitor _activityMonitor = new(TimeProvider.System, () => { });
	private readonly WebViewerDeviceTracker _deviceTracker = new(TimeProvider.System);
	private WebViewerServerContext _context = null!;
	private readonly Mock<IVideoResumePositionService> _resumePositions = new();
	private readonly Mock<IMediaViewHistoryService> _viewHistory = new();
	private readonly Mock<IFilePathService> _filePathService = new();
	private SearchDefinitionsConfigModel _searchDefinitions = null!;
	private Uri _baseUri = null!;

	/// <inheritdoc />
	public async Task InitializeAsync() {
		Directory.CreateDirectory(this._tempDirectory);
		var videoPath = Path.Combine(this._tempDirectory, "clip.mp4");
		await File.WriteAllBytesAsync(videoPath, this._videoBytes);

		var mkvPath = Path.Combine(this._tempDirectory, "movie.mkv");
		if (FFmpegTestMedia.IsAvailable) {
			await FFmpegTestMedia.CreateMkvAsync(mkvPath, 8);
		}

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				WebViewerMediaRepositoryTests.CreateItem(1, videoPath, MediaType.Video),
				WebViewerMediaRepositoryTests.CreateItem(2, Path.Combine(this._tempDirectory, "photo.jpg"), MediaType.Image),
				WebViewerMediaRepositoryTests.CreateItem(3, mkvPath, MediaType.Video));
			await db.SaveChangesAsync();
		}

		var pathConfig = new PathConfigModel();
		pathConfig.TemporaryFolderPath.Value = this._tempDirectory;
		this._imageConverter = new BrowserImageConverter(pathConfig, NullLogger<BrowserImageConverter>.Instance);
		this._pageReader = new WebViewerPageReader(x => x.MediaType == MediaType.Archive ? new ArchivePageSource(new ArchivePageSession(x.FilePath, name => !name.EndsWith(".txt", StringComparison.Ordinal)), this._imageConverter) : null, TimeProvider.System);
		this._videoTranscoder = new HlsTranscoder(pathConfig, NullLogger<HlsTranscoder>.Instance, HlsTranscoderOptions.Default, "ffmpeg");

		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(new ObservableList<ITagModel>());
		this._searchDefinitions = TestConfigModelFactory.Create().SearchDefinitions;

		var port = GetFreePort();
		this._context = new WebViewerServerContext(
			this._accessControl,
			this._activityMonitor,
			this._deviceTracker,
			new WebViewerMediaRepository(this._dbFactory, Mock.Of<ISearchConditionSerializer>()),
			new WebViewerSuggestionRepository(this._dbFactory, tagsManager.Object),
			new WebViewerLibraryRepository(this._dbFactory, tagsManager.Object, this._searchDefinitions),
			new WebViewerSortCatalog(this._searchDefinitions),
			this._imageConverter,
			this._pageReader,
			this._videoTranscoder,
			this._resumePositions.Object,
			this._viewHistory.Object,
			this._filePathService.Object,
			new WebViewerLocalizedStrings(new LanguageStubStringProvider("ja")),
			NullLoggerFactory.Instance);
		this._server = await WebViewerServer.StartAsync(port, null, this._context, CancellationToken.None);
		this._baseUri = new Uri($"http://127.0.0.1:{port}/");
	}

	/// <inheritdoc />
	public async Task DisposeAsync() {
		if (this._server != null) {
			await this._server.DisposeAsync();
		}
		this._activityMonitor.Dispose();
		this._deviceTracker.Dispose();
		this._pageReader?.Dispose();
		this._imageConverter?.Dispose();
		this._videoTranscoder?.Dispose();
		this._dbFactory.Dispose();
		try {
			Directory.Delete(this._tempDirectory, true);
		} catch (IOException) {
			// 後片付けの失敗はテスト結果に影響させない
		}
	}

	/// <summary>
	/// ログインした端末だけを記録し、セッションを破棄すると API を使えなくなることを検証します。
	/// </summary>
	[Fact]
	public async Task RemovedSession_IsRejected() {
		using var client = this.CreateClient(out _);
		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		this._deviceTracker.Devices.CurrentValue.ShouldBeEmpty();
		(await client.PostAsJsonAsync("/api/login", new {
			pin = this._accessControl.Pin
		})).EnsureSuccessStatusCode();
		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

		var sessionKey = this._deviceTracker.Remove(this._deviceTracker.Devices.CurrentValue.ShouldHaveSingleItem().Id);
		this._accessControl.RemoveSession(sessionKey.ShouldNotBeNull());

		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		this._deviceTracker.Devices.CurrentValue.ShouldBeEmpty();
	}

	/// <summary>
	/// ログイン済みの端末がページを開くと Cookie の期限を延ばし、QR コードを読み直してもセッションを増やさないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoggedInDevice_KeepsSameSession() {
		using var client = this.CreateClient(out _);
		(await client.GetAsync("/")).Headers.Contains("Set-Cookie").ShouldBeFalse();
		await client.GetAsync($"/?{WebViewerRoutes.TokenQueryName}={this._accessControl.AccessToken}");
		this._accessControl.GetSessions().ShouldHaveSingleItem();

		(await client.GetAsync("/")).Headers.GetValues("Set-Cookie").ShouldContain(x => x.Contains("max-age=", StringComparison.OrdinalIgnoreCase));
		await client.GetAsync($"/?{WebViewerRoutes.TokenQueryName}={this._accessControl.AccessToken}");
		this._accessControl.GetSessions().ShouldHaveSingleItem();
	}

	/// <summary>
	/// アーカイブのページ数とページの画像を返し、ページがない場合と読めない場合は失敗を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task Pages_ReturnCountAndImages() {
		var archivePath = Path.Combine(this._tempDirectory, "book.zip");
		WebViewerPageReaderTests.CreateArchive(archivePath);
		var brokenArchivePath = Path.Combine(this._tempDirectory, "broken.zip");
		await File.WriteAllTextAsync(brokenArchivePath, "broken");
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				WebViewerMediaRepositoryTests.CreateItem(4, archivePath, MediaType.Archive),
				WebViewerMediaRepositoryTests.CreateItem(5, brokenArchivePath, MediaType.Archive));
			await db.SaveChangesAsync();
		}
		this._accessControl.IsPinRequired = false;
		using var client = this.CreateClient(out _);

		(await client.GetStringAsync("/api/items/4/pages")).ShouldBe("""{"count":3}""");
		using var page = await client.GetAsync("/api/items/4/pages/1");
		page.Content.Headers.ContentType!.MediaType.ShouldBe("image/jpeg");
		(await page.Content.ReadAsStringAsync()).ShouldBe("page1");
		(await client.GetAsync("/api/items/4/pages/0")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
		(await client.GetAsync("/api/items/4/pages/4")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
		(await client.GetAsync("/api/items/5/pages")).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
		(await client.GetStringAsync("/api/items/1/pages")).ShouldBe("""{"count":0}""");
	}

	/// <summary>
	/// 動画の続きの位置を返し、JSON で届いた正しい再生位置だけを記録することを検証します。
	/// </summary>
	[Fact]
	public async Task Playback_ReturnsAndReportsPosition() {
		this._accessControl.IsPinRequired = false;
		this._resumePositions.Setup(x => x.GetResumePosition(1, null, It.IsAny<double?>())).Returns(TimeSpan.FromSeconds(42));
		using var client = this.CreateClient(out _);

		(await client.GetStringAsync("/api/items/1/playback")).ShouldBe("""{"position":42}""");
		(await client.GetAsync("/api/items/2/playback")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

		(await PostAsync("""{"position":90,"duration":600,"isSuspended":true}""", "application/json")).ShouldBe(HttpStatusCode.NoContent);
		(await PostAsync("""{"position":90,"duration":600,"isSuspended":true}""", "text/plain")).ShouldBe(HttpStatusCode.BadRequest);
		(await PostAsync("""{"position":-1,"duration":600,"isSuspended":true}""", "application/json")).ShouldBe(HttpStatusCode.BadRequest);
		(await PostAsync("""{"position":1e300,"duration":1e300,"isSuspended":true}""", "application/json")).ShouldBe(HttpStatusCode.BadRequest);
		this._resumePositions.Verify(x => x.Report(1, null, TimeSpan.FromSeconds(90), TimeSpan.FromSeconds(600), true), Times.Once);
		this._resumePositions.Verify(x => x.Report(It.IsAny<long>(), It.IsAny<double?>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>(), It.IsAny<bool>()), Times.Once);

		async Task<HttpStatusCode> PostAsync(string body, string contentType) {
			using var content = new StringContent(body, System.Text.Encoding.UTF8, contentType);
			using var response = await client.PostAsync("/api/items/1/playback", content);
			return response.StatusCode;
		}
	}

	/// <summary>
	/// ログイン済みの画面から JSON で届いた、登録されているファイルの閲覧だけを記録することを検証します。
	/// </summary>
	[Fact]
	public async Task View_RecordsOnlyRegisteredItem() {
		using var client = this.CreateClient(out _);
		(await PostAsync("/api/items/2/view", "application/json")).ShouldBe(HttpStatusCode.Unauthorized);
		this._accessControl.IsPinRequired = false;

		(await PostAsync("/api/items/2/view", "application/json")).ShouldBe(HttpStatusCode.NoContent);
		(await PostAsync("/api/items/2/view", "text/plain")).ShouldBe(HttpStatusCode.BadRequest);
		(await PostAsync("/api/items/99/view", "application/json")).ShouldBe(HttpStatusCode.NotFound);

		this._viewHistory.Verify(x => x.Record(2, MediaViewSource.WebViewer), Times.Once);
		this._viewHistory.Verify(x => x.Record(It.IsAny<long>(), It.IsAny<MediaViewSource>()), Times.Once);

		async Task<HttpStatusCode> PostAsync(string path, string contentType) {
			using var content = new StringContent("{}", System.Text.Encoding.UTF8, contentType);
			using var response = await client.PostAsync(path, content);
			return response.StatusCode;
		}
	}

	/// <summary>
	/// 画面と文言は認証なしで取得でき、API は認証なしでは拒否することを検証します。
	/// </summary>
	[Fact]
	public async Task WithoutSession_OnlyPublicPathsAreAllowed() {
		using var client = this.CreateClient(out _);

		var page = await client.GetAsync("/");
		page.StatusCode.ShouldBe(HttpStatusCode.OK);
		page.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
		page.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");

		var strings = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/strings");
		strings.ShouldNotBeNull();
		strings["LanguageTag"].ShouldBe("ja");

		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/items")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/items/1/file")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/items/1/info")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/tags")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	/// 画面の HTML と文言は、ブラウザーの Accept-Language に対応言語があればその言語に、なければアプリの表示言語にし、
	/// HTML には言語タグと文言（HTML として安全にエスケープしたもの）を埋め込むことを検証します。
	/// </summary>
	[Fact]
	public async Task PageAndStrings_FollowAcceptLanguage() {
		using var client = this.CreateClient(out _);

		using var frenchPage = new HttpRequestMessage(HttpMethod.Get, "/");
		frenchPage.Headers.TryAddWithoutValidation("Accept-Language", "xx,fr-CA;q=0.9,en;q=0.5");
		var page = await client.SendAsync(frenchPage);
		var html = await page.Content.ReadAsStringAsync();
		html.ShouldContain("<html lang=\"fr-FR\">");
		html.ShouldNotContain("__MEDIADECK_LOGIN_TITLE__");
		html.ShouldNotContain("__MEDIADECK_SEARCH_LABEL__");
		html.ShouldNotContain("__MEDIADECK_TYPE_LABEL__");
		html.ShouldNotContain("__MEDIADECK_SORT_LABEL__");
		html.ShouldNotContain("__MEDIADECK_BROWSE_LABEL__");
		html.ShouldNotContain("__MEDIADECK_INFO_TITLE__");
		html.ShouldNotContain("__MEDIADECK_PAGE_LABEL__");
		html.ShouldNotContain("__MEDIADECK_STRINGS__");
		html.ShouldContain("<h2 id=\"login-title\" class=\"login-title\">&lt;/script&gt;&lt;b&gt;</h2>");
		html.ShouldContain("aria-label=\"fr-FR:WebViewerWeb_SearchPlaceholder\"");
		html.ShouldContain("aria-label=\"fr-FR:WebViewerWeb_TypeLabel\"");
		html.ShouldContain("aria-label=\"fr-FR:WebViewerWeb_SortLabel\"");
		html.ShouldContain("aria-label=\"fr-FR:WebViewerWeb_Browse\"");
		html.ShouldContain("class=\"viewer-info-title\">fr-FR:WebViewerWeb_Info</h3>");
		html.ShouldContain("aria-label=\"fr-FR:WebViewerWeb_Page\"");
		html.ShouldContain("fr-FR:WebViewerWeb_SearchPlaceholder");
		html.ShouldNotContain("</script><b>");
		page.Headers.Vary.ShouldContain("Accept-Language");

		using var chinese = new HttpRequestMessage(HttpMethod.Get, "/api/strings");
		chinese.Headers.TryAddWithoutValidation("Accept-Language", "zh-HK");
		var strings = await (await client.SendAsync(chinese)).Content.ReadFromJsonAsync<Dictionary<string, string>>();
		strings.ShouldNotBeNull();
		strings["LanguageTag"].ShouldBe("zh-TW");

		var fallback = await client.GetFromJsonAsync<Dictionary<string, string>>("/api/strings");
		fallback.ShouldNotBeNull();
		fallback["LanguageTag"].ShouldBe("ja");
	}

	/// <summary>
	/// QR コードの URL のトークンでセッションの Cookie が発行され、トークンを含まない URL へ移動することを検証します。
	/// </summary>
	[Fact]
	public async Task TokenUrl_IssuesSessionCookieAndRedirects() {
		using var client = this.CreateClient(out var cookies);

		var response = await client.GetAsync($"/?token={Uri.EscapeDataString(this._accessControl.AccessToken)}");

		response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
		response.Headers.Location?.OriginalString.ShouldBe("/");
		// HTTP で待ち受けているため、Secure を付けると Cookie が保存されずログインできなくなる
		response.Headers.GetValues("Set-Cookie").ShouldAllBe(x => !x.Contains("secure", StringComparison.OrdinalIgnoreCase));
		cookies.GetCookies(this._baseUri)[WebViewerAccessControl.SessionCookieName].ShouldNotBeNull();
		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
	}

	/// <summary>
	/// 誤ったトークンではセッションを発行しないことを検証します。
	/// </summary>
	[Fact]
	public async Task InvalidToken_DoesNotIssueSession() {
		using var client = this.CreateClient(out var cookies);

		var response = await client.GetAsync("/?token=wrong");

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		cookies.GetCookies(this._baseUri)[WebViewerAccessControl.SessionCookieName].ShouldBeNull();
	}

	/// <summary>
	/// PIN でログインでき、誤りが続くとしばらくロックされることを検証します。
	/// </summary>
	[Fact]
	public async Task PinLogin_SucceedsAndLocksOutAfterRepeatedFailures() {
		using var client = this.CreateClient(out _);

		var wrongPin = this._accessControl.Pin == "000000" ? "111111" : "000000";
		for (var i = 0; i < WebViewerAccessControl.MaxFailedAttempts - 1; i++) {
			(await PostPinAsync(client, wrongPin)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		}
		(await PostPinAsync(client, this._accessControl.Pin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

		using var other = this.CreateClient(out _);
		for (var i = 0; i < WebViewerAccessControl.MaxFailedAttempts; i++) {
			await PostPinAsync(other, wrongPin);
		}
		var locked = await PostPinAsync(other, this._accessControl.Pin);
		locked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
		locked.Headers.RetryAfter.ShouldNotBeNull();
	}

	/// <summary>
	/// JSON でないログイン要求は不正な要求として扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task PinLogin_InvalidJson_ReturnsBadRequest() {
		using var client = this.CreateClient(out _);

		var response = await client.PostAsync("/api/login", new StringContent("not json", System.Text.Encoding.UTF8, "application/json"));

		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	/// <summary>
	/// ログイン後は一覧を取得でき、外部プレーヤー用の署名付き URL で Range 要求に応じることを検証します。
	/// </summary>
	[Fact]
	public async Task Items_ReturnListAndSignedFileSupportsRange() {
		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();

		var json = await client.GetFromJsonAsync<JsonElement>("/api/items?type=video");
		json.GetProperty("totalCount").GetInt32().ShouldBe(2);
		var item = json.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == 1);
		item.GetProperty("name").GetString().ShouldBe("clip.mp4");
		item.GetProperty("openMode").GetString().ShouldBe("video");
		item.GetProperty("streamUrl").GetString().ShouldStartWith("/api/items/1/hls/index.m3u8?sig=");
		var externalUrl = item.GetProperty("externalUrl").GetString()!;
		var movie = json.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == 3);
		movie.GetProperty("openMode").GetString().ShouldBe("stream");

		(await client.GetAsync("/api/items?type=unknown")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

		// 外部プレーヤーは Cookie を送らないため、署名だけで取得できる必要がある
		using var player = this.CreateClient(out _);
		using var request = new HttpRequestMessage(HttpMethod.Get, externalUrl);
		request.Headers.Range = new RangeHeaderValue(100, 199);
		var partial = await player.SendAsync(request);
		partial.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
		partial.Content.Headers.ContentType?.MediaType.ShouldBe("video/mp4");
		partial.Content.Headers.LastModified.ShouldBe(GetExpectedLastModified(Path.Combine(this._tempDirectory, "clip.mp4")));
		(await partial.Content.ReadAsByteArrayAsync()).ShouldBe(this._videoBytes[100..200]);

		// 別のアイテムの署名は使い回せない
		(await player.GetAsync(externalUrl.Replace("/items/1/", "/items/2/", StringComparison.Ordinal))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	/// 並べ替えの条件の一覧を返し、指定した条件と逆順で一覧を並べ替え、フォルダーの候補を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task SortsAndSuggest_ReturnOptionsAndApplySort() {
		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();

		var sorts = await client.GetFromJsonAsync<JsonElement>("/api/sorts");
		var filePathSort = this._searchDefinitions.SortConditions.First(x => x.SortItemObjects.Any(k => k.SortItemKey == SortItemKey.FilePath));
		sorts.EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ShouldContain(filePathSort.Id);

		// ファイルパスの昇順: clip.mp4, movie.mkv, photo.jpg
		var ascending = await client.GetFromJsonAsync<JsonElement>($"/api/items?sort={filePathSort.Id}");
		ascending.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()).ShouldBe([1, 3, 2]);
		var reversed = await client.GetFromJsonAsync<JsonElement>($"/api/items?sort={filePathSort.Id}&reverse=true");
		reversed.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()).ShouldBe([2, 3, 1]);
		// 削除された条件は既定の並び順（登録日時の新しい順。同じ日時は ID の大きい順）にする
		var unknown = await client.GetFromJsonAsync<JsonElement>($"/api/items?sort={Guid.NewGuid()}");
		unknown.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt64()).ShouldBe([3, 2, 1]);

		var folderName = Path.GetFileName(this._tempDirectory);
		var suggestions = await client.GetFromJsonAsync<JsonElement>($"/api/suggest?q={Uri.EscapeDataString(folderName)}");
		var folder = suggestions.EnumerateArray().Single();
		folder.GetProperty("kind").GetString().ShouldBe("folder");
		folder.GetProperty("value").GetString().ShouldBe(this._tempDirectory);
		folder.GetProperty("count").GetInt32().ShouldBe(3);

		var filtered = await client.GetFromJsonAsync<JsonElement>($"/api/items?folder={Uri.EscapeDataString(this._tempDirectory)}&tag=999");
		filtered.GetProperty("totalCount").GetInt32().ShouldBe(0);
		(await client.GetAsync("/api/items?tag=abc")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
	}

	/// <summary>
	/// ブラウザで再生できない動画を、署名付きの HLS のプレイリストとセグメントで（Cookie なしで）変換しながら取得できることを検証します。
	/// ffmpeg / ffprobe が PATH にない環境では、何もせずに終えます。
	/// </summary>
	[Fact]
	public async Task Hls_ServesSignedPlaylistAndTranscodedSegments() {
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();
		var json = await client.GetFromJsonAsync<JsonElement>("/api/items?type=video");
		var streamUrl = json.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == 3).GetProperty("streamUrl").GetString()!;

		// iOS の再生画面など Cookie を送らない場合も、署名だけで再生できる必要がある
		using var player = this.CreateClient(out _);
		var playlistResponse = await player.GetAsync(streamUrl);
		playlistResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		playlistResponse.Content.Headers.ContentType?.MediaType.ShouldBe("application/vnd.apple.mpegurl");
		var playlist = await playlistResponse.Content.ReadAsStringAsync();
		playlist.ShouldStartWith("#EXTM3U");
		playlist.ShouldEndWith("#EXT-X-ENDLIST\n");
		var segmentUris = playlist.Split('\n').Where(x => x.Length > 0 && !x.StartsWith('#')).ToList();
		segmentUris.Count.ShouldBe(2);
		segmentUris[0].ShouldStartWith("0.ts?sig=");

		var segmentResponse = await player.GetAsync(new Uri(new Uri(this._baseUri, streamUrl), segmentUris[1]));
		segmentResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
		segmentResponse.Content.Headers.ContentType?.MediaType.ShouldBe("video/mp2t");
		var segment = await segmentResponse.Content.ReadAsByteArrayAsync();
		segment.Length.ShouldBeGreaterThan(0);
		// MPEG-TS の同期バイト
		segment[0].ShouldBe((byte)0x47);

		// 署名がない場合や、範囲外のセグメントは取得できない
		(await player.GetAsync("/api/items/3/hls/index.m3u8")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await player.GetAsync(new Uri(new Uri(this._baseUri, streamUrl), segmentUris[1].Replace("1.ts", "2.ts", StringComparison.Ordinal)))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
		// 画像のアイテムは変換しない
		(await client.GetAsync("/api/items/2/hls/index.m3u8")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
	}

	/// <summary>
	/// ブラウザでそのまま表示できる画像で DB の更新日時が未設定（<see cref="DateTime.MinValue"/>）でも、
	/// タイムゾーンに依存せず実ファイルの更新日時で配信できることを検証します。
	/// </summary>
	[Fact]
	public async Task Image_DirectDisplayableWithMinValueModifiedTime_ReturnsOk() {
		var imagePath = Path.Combine(this._tempDirectory, "direct.jpg");
		var imageBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
		await File.WriteAllBytesAsync(imagePath, imageBytes);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(WebViewerMediaRepositoryTests.CreateItem(4, imagePath, MediaType.Image));
			await db.SaveChangesAsync();
		}

		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();

		var response = await client.GetAsync("/api/items/4/image");
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		response.Content.Headers.ContentType?.MediaType.ShouldBe("image/jpeg");
		response.Content.Headers.LastModified.ShouldBe(GetExpectedLastModified(imagePath));
		(await response.Content.ReadAsByteArrayAsync()).ShouldBe(imageBytes);
	}

	/// <summary>
	/// 画像と元のファイルは、使う前に変わっていないかをブラウザーに確認させ、変わっていなければ 304、書き換わっていれば新しい内容を返すことを検証します。
	/// </summary>
	/// <param name="path">要求のパス</param>
	[Theory]
	[InlineData("/api/items/4/image")]
	[InlineData("/api/items/4/file")]
	public async Task Files_AreRevalidatedByBrowser(string path) {
		var imagePath = Path.Combine(this._tempDirectory, "edited.jpg");
		await File.WriteAllBytesAsync(imagePath, [1, 2, 3]);
		File.SetLastWriteTimeUtc(imagePath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(WebViewerMediaRepositoryTests.CreateItem(4, imagePath, MediaType.Image));
			await db.SaveChangesAsync();
		}
		this._accessControl.IsPinRequired = false;
		using var client = this.CreateClient(out _);

		using var first = await client.GetAsync(path);
		first.Headers.CacheControl.ShouldNotBeNull().NoCache.ShouldBeTrue();
		client.DefaultRequestHeaders.IfNoneMatch.Add(first.Headers.ETag.ShouldNotBeNull());
		client.DefaultRequestHeaders.IfModifiedSince = first.Content.Headers.LastModified;
		(await client.GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.NotModified);

		// 更新日時を変えない書き換え（編集ソフトの設定によってはありうる）でも、大きさの違いで気付ける
		await File.WriteAllBytesAsync(imagePath, [4, 5, 6, 7]);
		File.SetLastWriteTimeUtc(imagePath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

		(await client.GetByteArrayAsync(path)).ShouldBe([4, 5, 6, 7]);
	}

	/// <summary>
	/// ファイルが見つからない場合やサムネイルが未作成の場合は 404 を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task MissingFiles_ReturnNotFound() {
		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();

		(await client.GetAsync("/api/items/2/image")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
		(await client.GetAsync("/api/items/1/thumbnail")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
		(await client.GetAsync("/api/items/999/file")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
	}

	/// <summary>
	/// サムネイルを中身に合った種類で返し、透明な部分があるかどうかを一覧の項目で伝えることを検証します。
	/// </summary>
	/// <param name="fileName">サムネイルのファイル名</param>
	/// <param name="contentType">応答に付ける種類</param>
	/// <param name="isTransparent">透明な部分があるサムネイルかどうか</param>
	[Theory]
	[InlineData("thumb.jpg", "image/jpeg", false)]
	[InlineData("thumb.webp", "image/webp", false)]
	[InlineData("thumb-alpha.webp", "image/webp", true)]
	public async Task Thumbnail_ReturnsContentTypeAndTransparency(string fileName, string contentType, bool isTransparent) {
		var thumbnailPath = Path.Combine(this._tempDirectory, fileName);
		await File.WriteAllBytesAsync(thumbnailPath, [1, 2, 3]);
		this._filePathService.Setup(x => x.GetThumbnailAbsoluteFilePath(fileName, 300)).Returns(thumbnailPath);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			var item = WebViewerMediaRepositoryTests.CreateItem(4, Path.Combine(this._tempDirectory, "logo.png"), MediaType.Image);
			item.ThumbnailFileName = fileName;
			item.ThumbnailSize = 300;
			db.MediaItems.Add(item);
			await db.SaveChangesAsync();
		}
		this._accessControl.IsPinRequired = false;
		using var client = this.CreateClient(out _);

		using var thumbnail = await client.GetAsync("/api/items/4/thumbnail");
		thumbnail.Content.Headers.ContentType!.MediaType.ShouldBe(contentType);
		var json = await client.GetFromJsonAsync<JsonElement>("/api/items");
		var items = json.GetProperty("items").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetInt64(), x => x.GetProperty("isTransparent").GetBoolean());
		items[4].ShouldBe(isTransparent);
		items[1].ShouldBeFalse();
	}

	/// <summary>
	/// 認証情報を作り直すと、それまでのセッションと署名が使えなくなることを検証します。
	/// </summary>
	[Fact]
	public async Task Regenerate_InvalidatesSessionsAndSignatures() {
		using var client = this.CreateClient(out _);
		(await PostPinAsync(client, this._accessControl.Pin)).EnsureSuccessStatusCode();
		var externalUrl = WebViewerRoutes.CreateSignedFilePath(1, this._accessControl.CreateItemSignature(1));

		this._accessControl.Regenerate();

		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync(externalUrl)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	/// PIN を必須にしない設定では、セッションなしで API を利用できることを検証します。
	/// </summary>
	[Fact]
	public async Task PinNotRequired_AllowsApiWithoutSession() {
		using var client = this.CreateClient(out _);

		this._accessControl.IsPinRequired = false;

		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
		var json = await client.GetFromJsonAsync<JsonElement>("/api/items");
		json.GetProperty("totalCount").GetInt32().ShouldBe(3);

		// 設定を戻すと、再び認証が必要になる
		this._accessControl.IsPinRequired = true;
		(await client.GetAsync("/api/items")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	/// この PC を指さない名前の Host で届いた要求は PIN を必須にしない設定でも拒否し、許可した名前では受け付けることを検証します（DNS rebinding 対策）。
	/// </summary>
	[Fact]
	public async Task UnknownHostName_IsRejectedEvenWhenPinNotRequired() {
		using var client = this.CreateClient(out _);
		this._accessControl.IsPinRequired = false;

		using var rebound = new HttpRequestMessage(HttpMethod.Get, "/api/items");
		rebound.Headers.Host = "attacker.example";
		(await client.SendAsync(rebound)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

		this._accessControl.SetAllowedHostNames(["mypc.local"]);
		using var allowed = new HttpRequestMessage(HttpMethod.Get, "/api/items");
		allowed.Headers.Host = "MyPC.local";
		(await client.SendAsync(allowed)).StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	/// <summary>
	/// 証明書を指定すると HTTPS で待ち受け、セッションの Cookie に Secure を付けることを検証します。
	/// </summary>
	[Fact]
	public async Task Https_ServesWithCertificateAndSecureCookie() {
		using var generated = WebViewerCertificatesTests.CreateCertificate();
		// 一時的な鍵のままでは TLS に使えない環境があるため、PFX を経由して読み込み直す
		using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pkcs12), null);
		var port = GetFreePort();
		await using var server = await WebViewerServer.StartAsync(port, certificate, this._context, CancellationToken.None);
		var baseUri = new Uri($"https://127.0.0.1:{port}/");
		var cookies = new CookieContainer();
		using var handler = new HttpClientHandler {
			CookieContainer = cookies,
			AllowAutoRedirect = false,
			UseProxy = false,
			ServerCertificateCustomValidationCallback = (_, serverCertificate, _, _) => serverCertificate?.Thumbprint == certificate.Thumbprint
		};
		using var client = new HttpClient(handler) { BaseAddress = baseUri };

		(await client.GetAsync("/")).StatusCode.ShouldBe(HttpStatusCode.OK);
		var response = await PostPinAsync(client, this._accessControl.Pin);

		response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
		response.Headers.GetValues("Set-Cookie").ShouldContain(x => x.Contains("secure", StringComparison.OrdinalIgnoreCase));
		cookies.GetCookies(baseUri)[WebViewerAccessControl.SessionCookieName].ShouldNotBeNull();
		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
	}

	/// <summary>
	/// PIN でのログインを要求します。
	/// </summary>
	/// <param name="client">HTTP クライアント</param>
	/// <param name="pin">PIN</param>
	/// <returns>応答</returns>
	private static Task<HttpResponseMessage> PostPinAsync(HttpClient client, string pin) {
		return client.PostAsJsonAsync("/api/login", new WebViewerLoginRequest(pin));
	}

	/// <summary>
	/// サーバーに接続する HTTP クライアントを生成します。
	/// </summary>
	/// <param name="cookies">クライアントが使う Cookie の保存先</param>
	/// <returns>HTTP クライアント</returns>
	private HttpClient CreateClient(out CookieContainer cookies) {
		cookies = new CookieContainer();
		var handler = new HttpClientHandler {
			CookieContainer = cookies,
			AllowAutoRedirect = false,
			UseProxy = false
		};
		return new HttpClient(handler) { BaseAddress = this._baseUri };
	}

	/// <summary>
	/// HTTP ヘッダー（秒精度）で期待される実ファイルの更新日時（UTC）を取得します。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>秒単位に切り捨てた更新日時</returns>
	private static DateTimeOffset GetExpectedLastModified(string filePath) {
		return DateTimeOffset.FromUnixTimeSeconds(new DateTimeOffset(File.GetLastWriteTimeUtc(filePath)).ToUnixTimeSeconds());
	}

	/// <summary>
	/// 空いている TCP ポートを取得します。
	/// </summary>
	/// <returns>ポート番号</returns>
	private static int GetFreePort() {
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}

	/// <summary>
	/// 言語タグを返し、ほかの文言は「言語タグ:キー」を返すテスト用の文字列プロバイダー。
	/// 文言の 1 つには HTML のタグを含め、HTML に埋め込むときのエスケープを確認できるようにする。
	/// </summary>
	/// <param name="languageTag">言語タグ</param>
	private sealed class LanguageStubStringProvider(string languageTag) : IStringProvider {
		/// <inheritdoc />
		public string GetString(string key) {
			return key switch {
				"WebViewerWeb_LanguageTag" => languageTag,
				"WebViewerWeb_LoginTitle" => "</script><b>",
				_ => $"{languageTag}:{key}",
			};
		}

		/// <inheritdoc />
		public string GetString(string key, params object?[] args) {
			return this.GetString(key);
		}

		/// <inheritdoc />
		public string GetPluralString(string baseKey, long count, params object?[] args) {
			return baseKey;
		}

		/// <inheritdoc />
		public IStringProvider ForLanguage(string languageTag) {
			return new LanguageStubStringProvider(languageTag);
		}
	}
}