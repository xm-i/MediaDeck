using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Security;
using MediaDeck.WebViewer.Server;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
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
	private WebViewerServer? _server;
	private WebViewerServerContext _context = null!;
	private Uri _baseUri = null!;

	/// <inheritdoc />
	public async Task InitializeAsync() {
		Directory.CreateDirectory(this._tempDirectory);
		var videoPath = Path.Combine(this._tempDirectory, "clip.mp4");
		await File.WriteAllBytesAsync(videoPath, this._videoBytes);

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				WebViewerMediaRepositoryTests.CreateItem(1, videoPath, MediaType.Video),
				WebViewerMediaRepositoryTests.CreateItem(2, Path.Combine(this._tempDirectory, "photo.jpg"), MediaType.Image));
			await db.SaveChangesAsync();
		}

		var pathConfig = new PathConfigModel();
		pathConfig.TemporaryFolderPath.Value = this._tempDirectory;
		this._imageConverter = new BrowserImageConverter(pathConfig, NullLogger<BrowserImageConverter>.Instance);

		var port = GetFreePort();
		this._context = new WebViewerServerContext(
			this._accessControl,
			new WebViewerMediaRepository(this._dbFactory),
			this._imageConverter,
			Mock.Of<IFilePathService>(),
			new Dictionary<string, string> { ["WebViewerWeb_LanguageTag"] = "ja" },
			NullLoggerFactory.Instance);
		this._server = await WebViewerServer.StartAsync(port, null, this._context, CancellationToken.None);
		this._baseUri = new Uri($"http://127.0.0.1:{port}/");
	}

	/// <inheritdoc />
	public async Task DisposeAsync() {
		if (this._server != null) {
			await this._server.DisposeAsync();
		}
		this._imageConverter?.Dispose();
		this._dbFactory.Dispose();
		try {
			Directory.Delete(this._tempDirectory, true);
		} catch (IOException) {
			// 後片付けの失敗はテスト結果に影響させない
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
		strings["WebViewerWeb_LanguageTag"].ShouldBe("ja");

		(await client.GetAsync("/api/session")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/items")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
		(await client.GetAsync("/api/items/1/file")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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
		json.GetProperty("totalCount").GetInt32().ShouldBe(1);
		var item = json.GetProperty("items")[0];
		item.GetProperty("name").GetString().ShouldBe("clip.mp4");
		item.GetProperty("openMode").GetString().ShouldBe("video");
		var externalUrl = item.GetProperty("externalUrl").GetString()!;

		(await client.GetAsync("/api/items?type=unknown")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

		// 外部プレーヤーは Cookie を送らないため、署名だけで取得できる必要がある
		using var player = this.CreateClient(out _);
		using var request = new HttpRequestMessage(HttpMethod.Get, externalUrl);
		request.Headers.Range = new RangeHeaderValue(100, 199);
		var partial = await player.SendAsync(request);
		partial.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
		partial.Content.Headers.ContentType?.MediaType.ShouldBe("video/mp4");
		(await partial.Content.ReadAsByteArrayAsync()).ShouldBe(this._videoBytes[100..200]);

		// 別のアイテムの署名は使い回せない
		(await player.GetAsync(externalUrl.Replace("/items/1/", "/items/2/", StringComparison.Ordinal))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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
		json.GetProperty("totalCount").GetInt32().ShouldBe(2);

		// 設定を戻すと、再び認証が必要になる
		this._accessControl.IsPinRequired = true;
		(await client.GetAsync("/api/items")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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
	/// 空いている TCP ポートを取得します。
	/// </summary>
	/// <returns>ポート番号</returns>
	private static int GetFreePort() {
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}
}