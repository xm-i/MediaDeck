using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.Geocoding;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCompress.Compressors.ZStandard;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Geocoding;

/// <summary>
/// <see cref="GeocodingDatabaseService"/> の単体テスト。
/// </summary>
public sealed class GeocodingDatabaseServiceTests : IDisposable {
	private const string TestManifestUrl = "https://data.mediadeck.xm-i.net/geocoding/v1/manifest.json";
	private const string TestPackBaseUrl = "https://data.mediadeck.xm-i.net/geocoding/2026-12-16.0";

	private readonly StubAppPathProvider _pathProvider = new();
	private readonly string _tempRootDirectory;
	private readonly PathConfigModel _pathConfig = new();
	private readonly ReverseGeocodingService _reverseGeocodingService;
	private readonly StubAppEnvironmentService _environmentService = new(new Version(1, 2, 3));

	/// <summary>
	/// テスト用ディレクトリ（<c>BaseDirectory</c> とは別の一時フォルダ）とサービスを初期化します。
	/// </summary>
	public GeocodingDatabaseServiceTests() {
		this._tempRootDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeck_GeocodingTemp_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempRootDirectory);
		this._pathConfig.TemporaryFolderPath.Value = this._tempRootDirectory;
		this._reverseGeocodingService = new ReverseGeocodingService(
			this._pathProvider,
			NullLogger<ReverseGeocodingService>.Instance);
	}

	/// <summary>
	/// テストリソースと一時ディレクトリを解放します。
	/// </summary>
	public void Dispose() {
		this._reverseGeocodingService.Dispose();
		this._pathProvider.Cleanup();
		if (Directory.Exists(this._tempRootDirectory)) {
			TestFiles.DeleteDirectory(this._tempRootDirectory);
		}
	}

	/// <summary>
	/// 正常な <c>manifest.json</c> の取得・検証・User-Agent 送信を検証します。
	/// </summary>
	[Fact]
	public async Task FetchManifestAsync_ValidManifest_ParsesAllFieldsAndSendsUserAgent() {
		var packBytes = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "TokyoTest"));
		var manifestJson = CreateManifestJson([packBytes.Pack]);
		string? capturedUserAgent = null;

		using var handler = new StubHttpMessageHandler((req, _) => {
			capturedUserAgent = req.Headers.UserAgent.ToString();
			return Task.FromResult(CreateJsonResponse(manifestJson));
		});
		using var sut = this.CreateService(handler);

		var result = await sut.FetchManifestAsync();

		result.IsSuccess.ShouldBeTrue();
		result.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.None);
		var manifest = result.Manifest.ShouldNotBeNull();
		manifest.SchemaVersion.ShouldBe(1);
		manifest.GeometryFormat.ShouldBe("MDPG1");
		manifest.OvertureRelease.ShouldBe("2026-12-16.0");
		manifest.GeneratedAt.ShouldNotBeNull();
		manifest.License.ShouldBe("CDLA-Permissive-2.0");
		manifest.Packs.Count.ShouldBe(1);

		var parsed = manifest.Packs[0];
		parsed.Id.ShouldBe("world-standard");
		parsed.Compression.ShouldBe("zstd");
		parsed.DownloadBytes.ShouldBe(packBytes.Pack.DownloadBytes);
		parsed.DownloadSha256.ShouldBe(packBytes.Pack.DownloadSha256);
		parsed.UncompressedBytes.ShouldBe(packBytes.Pack.UncompressedBytes);
		parsed.UncompressedSha256.ShouldBe(packBytes.Pack.UncompressedSha256);
		parsed.Url.ShouldBe(packBytes.Pack.Url);

		capturedUserAgent.ShouldNotBeNullOrWhiteSpace();
		capturedUserAgent.ShouldContain("MediaDeck/1.2.3");
	}

	/// <summary>
	/// 不正なマニフェストがすべて <see cref="GeocodingDatabaseFailureReason.InvalidManifest"/> になることを検証します。
	/// </summary>
	/// <param name="caseName">不正ケース識別子。</param>
	[Theory]
	[InlineData("broken-json")]
	[InlineData("wrong-schema")]
	[InlineData("wrong-geometry")]
	[InlineData("empty-packs")]
	[InlineData("http-url")]
	[InlineData("other-host")]
	[InlineData("gzip-compression")]
	[InlineData("invalid-sha")]
	[InlineData("duplicate-id")]
	public async Task FetchManifestAsync_InvalidManifest_ReturnsInvalidManifest(string caseName) {
		var validSha = new string('a', 64);
		var basePack = new GeocodingPackInfo {
			Id = "world-standard",
			Countries = "ALL",
			Subtypes = "ALL",
			CoordScale = 100_000,
			ToleranceScale = 1.0,
			GeometryMode = "territorial",
			DivisionsCount = 1,
			PolygonsCount = 1,
			Compression = "zstd",
			FileName = "geocoding-world-standard.db.zst",
			DownloadBytes = 100,
			DownloadSha256 = validSha,
			UncompressedBytes = 200,
			UncompressedSha256 = validSha,
			Url = $"{TestPackBaseUrl}/geocoding-world-standard.db.zst",
		};

		var json = caseName switch {
			"broken-json" => "{ not valid json",
			"wrong-schema" => CreateManifestJson([basePack], schemaVersion: 2),
			"wrong-geometry" => CreateManifestJson([basePack], geometryFormat: "WKB"),
			"empty-packs" => CreateManifestJson([]),
			"http-url" => CreateManifestJson([basePack with { Url = "http://data.mediadeck.xm-i.net/geocoding/a.db.zst" }]),
			"other-host" => CreateManifestJson([basePack with { Url = "https://evil.example.com/geocoding/a.db.zst" }]),
			"gzip-compression" => CreateManifestJson([basePack with { Compression = "gzip" }]),
			"invalid-sha" => CreateManifestJson([basePack with { DownloadSha256 = "not-a-sha" }]),
			"duplicate-id" => CreateManifestJson([basePack, basePack with { FileName = "second.db.zst", Url = $"{TestPackBaseUrl}/second.db.zst" }]),
			_ => throw new ArgumentOutOfRangeException(nameof(caseName)),
		};

		using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(CreateJsonResponse(json)));
		using var sut = this.CreateService(handler);

		var result = await sut.FetchManifestAsync();

		result.IsSuccess.ShouldBeFalse();
		result.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.InvalidManifest);
	}

	/// <summary>
	/// HTTP エラー（503）とネットワーク例外が <see cref="GeocodingDatabaseFailureReason.Network"/> になることを検証します。
	/// </summary>
	[Fact]
	public async Task FetchManifestAsync_HttpErrorOrNetworkException_ReturnsNetwork() {
		using var statusHandler = new StubHttpMessageHandler((_, _) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
		using var statusSut = this.CreateService(statusHandler);

		var statusResult = await statusSut.FetchManifestAsync();
		statusResult.IsSuccess.ShouldBeFalse();
		statusResult.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.Network);

		using var exceptionHandler = new StubHttpMessageHandler((_, _) =>
			Task.FromException<HttpResponseMessage>(new HttpRequestException("connection failed")));
		using var exceptionSut = this.CreateService(exceptionHandler);

		var exceptionResult = await exceptionSut.FetchManifestAsync();
		exceptionResult.IsSuccess.ShouldBeFalse();
		exceptionResult.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.Network);
	}

	/// <summary>
	/// <c>zstd</c> パックのダウンロード・展開・検証・配置が一連で成功し、
	/// 設定された一時フォルダ内の <c>geocoding</c> サブフォルダを使って古い <c>*.tmp</c> を掃除し、
	/// 配置後に <see cref="ReverseGeocodingService"/> で検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ZstdPack_InstallsCleansTempAndWorksWithReverseGeocoding() {
		var tempSubDir = Path.Combine(this._tempRootDirectory, "geocoding");
		Directory.CreateDirectory(tempSubDir);
		var staleTmpPath = Path.Combine(tempSubDir, "stale.tmp");
		var unrelatedFilePath = Path.Combine(this._tempRootDirectory, "unrelated.tmp");
		await File.WriteAllTextAsync(staleTmpPath, "old temp");
		await File.WriteAllTextAsync(unrelatedFilePath, "keep me");

		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "InstalledJapan"));
		var observedStages = new List<GeocodingDatabaseTransferStage>();
		var progress = new InlineProgress<GeocodingDatabaseProgress>(p => {
			if (observedStages.Count == 0 || observedStages[^1] != p.Stage) {
				observedStages.Add(p.Stage);
			}
		});

		using var handler = new StubHttpMessageHandler((req, _) => {
			req.RequestUri!.ToString().ShouldBe(packData.Pack.Url);
			return Task.FromResult(CreateBinaryResponse(packData.CompressedBytes));
		});
		using var sut = this.CreateService(handler);

		var result = await sut.DownloadAndInstallPackAsync(packData.Pack, progress);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Installed);
		result.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.None);
		var installed = result.InstalledInfo.ShouldNotBeNull();
		installed.PackId.ShouldBe("world-standard");
		installed.IsCompatible.ShouldBeTrue();
		installed.FileSizeBytes.ShouldBe(packData.Pack.UncompressedBytes);
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Completed);
		sut.InstalledDatabase.CurrentValue.ShouldBe(installed);

		observedStages.ShouldContain(GeocodingDatabaseTransferStage.Downloading);
		observedStages.ShouldContain(GeocodingDatabaseTransferStage.VerifyingDownload);
		observedStages.ShouldContain(GeocodingDatabaseTransferStage.Decompressing);
		observedStages.ShouldContain(GeocodingDatabaseTransferStage.VerifyingDatabase);
		observedStages.ShouldContain(GeocodingDatabaseTransferStage.Installing);
		observedStages[^1].ShouldBe(GeocodingDatabaseTransferStage.Completed);

		// 古い tmp は削除され、サブフォルダ外の無関係なファイルは残っていること
		File.Exists(staleTmpPath).ShouldBeFalse();
		File.Exists(unrelatedFilePath).ShouldBeTrue();
		Directory.EnumerateFiles(tempSubDir, "*.tmp").ShouldBeEmpty();
		Directory.EnumerateFiles(this._pathProvider.BaseDirectory, "*.tmp").ShouldBeEmpty();

		var geocodeResult = (await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		geocodeResult.DisplayName.ShouldBe("InstalledJapan");
	}

	/// <summary>
	/// パック識別子指定でのマニフェスト取得〜インストールと、未知の識別子指定時の失敗を検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ByPackId_InstallsKnownPackAndFailsForUnknownPack() {
		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "PackByIdJapan"));
		var manifestJson = CreateManifestJson([packData.Pack]);

		using var handler = new StubHttpMessageHandler((req, _) => {
			if (req.RequestUri!.ToString() == TestManifestUrl) {
				return Task.FromResult(CreateJsonResponse(manifestJson));
			}
			return Task.FromResult(CreateBinaryResponse(packData.CompressedBytes));
		});
		using var sut = this.CreateService(handler);

		var unknown = await sut.DownloadAndInstallPackAsync("does-not-exist");
		unknown.Status.ShouldBe(GeocodingDatabaseInstallStatus.Failed);
		unknown.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.InvalidManifest);

		var installed = await sut.DownloadAndInstallPackAsync("world-standard");
		installed.Status.ShouldBe(GeocodingDatabaseInstallStatus.Installed);
		installed.InstalledInfo.ShouldNotBeNull().PackId.ShouldBe("world-standard");
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Completed);

		var geocode = (await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		geocode.DisplayName.ShouldBe("PackByIdJapan");
	}

	/// <summary>
	/// <c>compression: "none"</c> のパックが展開なしで配置されることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_UncompressedPack_InstallsWithoutDecompression() {
		var dbBytes = CreateSampleDatabaseBytes("world-standard", "RawPackJapan");
		var sha = ComputeSha256Hex(dbBytes);
		var pack = new GeocodingPackInfo {
			Id = "world-standard",
			Countries = "ALL",
			Subtypes = "ALL",
			CoordScale = 10_000,
			ToleranceScale = 1.0,
			GeometryMode = "territorial",
			DivisionsCount = 1,
			PolygonsCount = 1,
			Compression = "none",
			FileName = "geocoding-world-standard.db",
			DownloadBytes = dbBytes.Length,
			DownloadSha256 = sha,
			UncompressedBytes = dbBytes.Length,
			UncompressedSha256 = sha,
			Url = $"{TestPackBaseUrl}/geocoding-world-standard.db",
		};

		var stages = new List<GeocodingDatabaseTransferStage>();
		var progress = new InlineProgress<GeocodingDatabaseProgress>(p => stages.Add(p.Stage));

		using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(CreateBinaryResponse(dbBytes)));
		using var sut = this.CreateService(handler);

		var result = await sut.DownloadAndInstallPackAsync(pack, progress);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Installed);
		stages.ShouldNotContain(GeocodingDatabaseTransferStage.Decompressing);
		var geocode = (await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		geocode.DisplayName.ShouldBe("RawPackJapan");
	}

	/// <summary>
	/// <see cref="ReverseGeocodingService"/> が既に開いている <c>geocoding.db</c> を競合なく差し替えられることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ReplacesOpenExistingDatabase() {
		var oldBytes = CreateSampleDatabaseBytes("world-standard", "OldDatabaseJapan");
		await File.WriteAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath, oldBytes);
		(await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull().DisplayName.ShouldBe("OldDatabaseJapan");

		var newPack = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "NewReplacedJapan"));
		using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(CreateBinaryResponse(newPack.CompressedBytes)));
		using var sut = this.CreateService(handler);

		var result = await sut.DownloadAndInstallPackAsync(newPack.Pack);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Installed);
		(await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull().DisplayName.ShouldBe("NewReplacedJapan");
	}

	/// <summary>
	/// 破損・改ざん・サイズ超過・不正 DB の各異常系で、既存の <c>geocoding.db</c> が無傷のまま保たれ一時ファイルが残らないことを検証します。
	/// </summary>
	/// <param name="caseName">異常ケース識別子。</param>
	/// <param name="expectedReason">期待される失敗理由。</param>
	[Theory]
	[InlineData("download-sha-mismatch", GeocodingDatabaseFailureReason.HashMismatch)]
	[InlineData("download-oversize", GeocodingDatabaseFailureReason.HashMismatch)]
	[InlineData("corrupt-zstd", GeocodingDatabaseFailureReason.DecompressionFailed)]
	[InlineData("uncompressed-sha-mismatch", GeocodingDatabaseFailureReason.HashMismatch)]
	[InlineData("decompressed-bomb", GeocodingDatabaseFailureReason.HashMismatch)]
	[InlineData("not-sqlite", GeocodingDatabaseFailureReason.InvalidDatabase)]
	[InlineData("wrong-schema-version", GeocodingDatabaseFailureReason.InvalidDatabase)]
	[InlineData("pack-id-mismatch", GeocodingDatabaseFailureReason.InvalidDatabase)]
	[InlineData("missing-table", GeocodingDatabaseFailureReason.InvalidDatabase)]
	public async Task DownloadAndInstallPackAsync_IntegrityOrDatabaseFailure_PreservesExistingDatabaseAndCleansTemp(
		string caseName,
		GeocodingDatabaseFailureReason expectedReason) {
		var existingBytes = CreateSampleDatabaseBytes("world-standard", "KeepExistingJapan");
		await File.WriteAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath, existingBytes);

		var (pack, responseBytes) = caseName switch {
			"download-sha-mismatch" => BuildDownloadShaMismatch(),
			"download-oversize" => BuildDownloadOversize(),
			"corrupt-zstd" => BuildCorruptZstd(),
			"uncompressed-sha-mismatch" => BuildUncompressedShaMismatch(),
			"decompressed-bomb" => BuildDecompressedBomb(),
			"not-sqlite" => BuildCompressedCase("world-standard", Encoding.UTF8.GetBytes("not a sqlite database")),
			"wrong-schema-version" => BuildCompressedCase("world-standard", CreateSampleDatabaseBytes("world-standard", "Bad", schemaVersion: "2")),
			"pack-id-mismatch" => BuildCompressedCase("world-standard", CreateSampleDatabaseBytes("other-pack", "Bad")),
			"missing-table" => BuildCompressedCase("world-standard", CreateSampleDatabaseBytes("world-standard", "Bad", omitPolygonsRtree: true)),
			_ => throw new ArgumentOutOfRangeException(nameof(caseName)),
		};

		using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(CreateBinaryResponse(responseBytes)));
		using var sut = this.CreateService(handler);

		var result = await sut.DownloadAndInstallPackAsync(pack);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Failed);
		result.FailureReason.ShouldBe(expectedReason);
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Failed);
		sut.FailureReason.CurrentValue.ShouldBe(expectedReason);

		var tempSubDir = Path.Combine(this._tempRootDirectory, "geocoding");
		Directory.EnumerateFiles(tempSubDir, "*.tmp").ShouldBeEmpty();
		(await File.ReadAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath)).ShouldBe(existingBytes);
	}

	/// <summary>
	/// <see cref="GeocodingDatabaseService.CancelDownload"/> 呼び出しで <see cref="GeocodingDatabaseInstallStatus.Canceled"/> が返り、
	/// 一時ファイルが掃除されることを検証します。
	/// </summary>
	[Fact]
	public async Task CancelDownload_ReturnsCanceledAndCleansTempFiles() {
		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "CancelMe"));
		var firstChunkSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var stream = new ControlledDownloadStream(packData.CompressedBytes, firstChunkSent);

		using var handler = new StubHttpMessageHandler((_, _) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StreamContent(stream) {
					Headers = { ContentLength = packData.CompressedBytes.Length },
				},
			}));
		using var sut = this.CreateService(handler);

		var installTask = sut.DownloadAndInstallPackAsync(packData.Pack);
		await firstChunkSent.Task.WaitAsync(TestTimeouts.Wait);

		sut.CancelDownload();
		var result = await installTask.WaitAsync(TestTimeouts.Wait);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Canceled);
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Canceled);
		sut.FailureReason.CurrentValue.ShouldBe(GeocodingDatabaseFailureReason.None);
		File.Exists(this._pathProvider.GeocodingDatabaseFilePath).ShouldBeFalse();
		Directory.EnumerateFiles(Path.Combine(this._tempRootDirectory, "geocoding"), "*.tmp").ShouldBeEmpty();
	}

	/// <summary>
	/// 外部 <see cref="CancellationToken"/> のキャンセル時に <see cref="OperationCanceledException"/> が送出され、
	/// 一時ファイルが掃除されることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ExternalCancellation_ThrowsAndCleansTempFiles() {
		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "ExternalCancel"));
		var firstChunkSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var stream = new ControlledDownloadStream(packData.CompressedBytes, firstChunkSent);
		using var cts = new CancellationTokenSource();

		using var handler = new StubHttpMessageHandler((_, _) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StreamContent(stream) {
					Headers = { ContentLength = packData.CompressedBytes.Length },
				},
			}));
		using var sut = this.CreateService(handler);

		var installTask = sut.DownloadAndInstallPackAsync(packData.Pack, cancellationToken: cts.Token);
		await firstChunkSent.Task.WaitAsync(TestTimeouts.Wait);

		cts.Cancel();
		await Should.ThrowAsync<OperationCanceledException>(async () => await installTask.WaitAsync(TestTimeouts.Wait));

		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Canceled);
		Directory.EnumerateFiles(Path.Combine(this._tempRootDirectory, "geocoding"), "*.tmp").ShouldBeEmpty();
	}

	/// <summary>
	/// ダウンロード進行中の同時呼び出しが <see cref="GeocodingDatabaseInstallStatus.AlreadyInProgress"/> を返し、
	/// 進行中の削除要求も <see langword="false"/> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ConcurrentCall_ReturnsAlreadyInProgressAndBlocksDelete() {
		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "ConcurrentJapan"));
		var firstChunkSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var stream = new ControlledDownloadStream(packData.CompressedBytes, firstChunkSent, releaseGate);

		using var handler = new StubHttpMessageHandler((_, _) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StreamContent(stream) {
					Headers = { ContentLength = packData.CompressedBytes.Length },
				},
			}));
		using var sut = this.CreateService(handler);

		var firstTask = sut.DownloadAndInstallPackAsync(packData.Pack);
		await firstChunkSent.Task.WaitAsync(TestTimeouts.Wait);

		var secondResult = await sut.DownloadAndInstallPackAsync(packData.Pack);
		secondResult.Status.ShouldBe(GeocodingDatabaseInstallStatus.AlreadyInProgress);
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Downloading);

		(await sut.DeleteInstalledDatabaseAsync()).ShouldBeFalse();

		releaseGate.TrySetResult();
		var firstResult = await firstTask.WaitAsync(TestTimeouts.Wait);
		firstResult.Status.ShouldBe(GeocodingDatabaseInstallStatus.Installed);
	}

	/// <summary>
	/// ダウンロード中の無通信タイムアウトがキャンセルではなく <see cref="GeocodingDatabaseFailureReason.Network"/> になることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAndInstallPackAsync_ReadIdleTimeout_ReturnsNetworkFailure() {
		var packData = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "Stalled"));
		var firstChunkSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var stream = new ControlledDownloadStream(packData.CompressedBytes, firstChunkSent);

		using var handler = new StubHttpMessageHandler((_, _) =>
			Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StreamContent(stream) {
					Headers = { ContentLength = packData.CompressedBytes.Length },
				},
			}));
		using var sut = this.CreateService(handler, readIdleTimeout: TimeSpan.FromMilliseconds(150));

		var result = await sut.DownloadAndInstallPackAsync(packData.Pack).WaitAsync(TestTimeouts.Wait);

		result.Status.ShouldBe(GeocodingDatabaseInstallStatus.Failed);
		result.FailureReason.ShouldBe(GeocodingDatabaseFailureReason.Network);
		sut.CurrentStage.CurrentValue.ShouldBe(GeocodingDatabaseTransferStage.Failed);
		Directory.EnumerateFiles(Path.Combine(this._tempRootDirectory, "geocoding"), "*.tmp").ShouldBeEmpty();
	}

	/// <summary>
	/// <see cref="GeocodingDatabaseService.RefreshInstalledInfoAsync"/> と
	/// <see cref="GeocodingDatabaseService.DeleteInstalledDatabaseAsync"/> の動作を検証します。
	/// </summary>
	[Fact]
	public async Task RefreshInstalledInfoAndDelete_HandleMissingCompatibleIncompatibleAndCorrupt() {
		using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));
		using var sut = this.CreateService(handler);

		// 1. 未存在
		(await sut.RefreshInstalledInfoAsync()).ShouldBeNull();
		sut.InstalledDatabase.CurrentValue.ShouldBeNull();

		// 2. 正常
		var validBytes = CreateSampleDatabaseBytes("world-detailed-high", "ValidJapan");
		await File.WriteAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath, validBytes);
		var validInfo = (await sut.RefreshInstalledInfoAsync()).ShouldNotBeNull();
		validInfo.PackId.ShouldBe("world-detailed-high");
		validInfo.IsCompatible.ShouldBeTrue();
		validInfo.FileSizeBytes.ShouldBe(validBytes.Length);

		// 3. 非互換スキーマ（IsCompatible == false で返る）
		var incompatibleBytes = CreateSampleDatabaseBytes("world-standard", "OldSchema", schemaVersion: "2");
		await File.WriteAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath, incompatibleBytes);
		var incompatibleInfo = (await sut.RefreshInstalledInfoAsync()).ShouldNotBeNull();
		incompatibleInfo.SchemaVersion.ShouldBe("2");
		incompatibleInfo.IsCompatible.ShouldBeFalse();

		// 4. 破損ファイル
		await File.WriteAllTextAsync(this._pathProvider.GeocodingDatabaseFilePath, "corrupt data");
		(await sut.RefreshInstalledInfoAsync()).ShouldBeNull();

		// 5. 開いている DB を含めた削除
		await File.WriteAllBytesAsync(this._pathProvider.GeocodingDatabaseFilePath, validBytes);
		(await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		(await sut.DeleteInstalledDatabaseAsync()).ShouldBeTrue();
		File.Exists(this._pathProvider.GeocodingDatabaseFilePath).ShouldBeFalse();
		sut.InstalledDatabase.CurrentValue.ShouldBeNull();
		(await this._reverseGeocodingService.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldBeNull();
	}

	private GeocodingDatabaseService CreateService(HttpMessageHandler handler, TimeSpan? readIdleTimeout = null) {
		return new GeocodingDatabaseService(
			this._pathProvider,
			this._pathConfig,
			this._reverseGeocodingService,
			this._environmentService,
			NullLogger<GeocodingDatabaseService>.Instance,
			handler,
			TestManifestUrl,
			TimeSpan.FromSeconds(10),
			readIdleTimeout);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildDownloadShaMismatch() {
		var data = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "BadSha"));
		return (data.Pack with {
			DownloadSha256 = new string('0', 64)
		}, data.CompressedBytes);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildDownloadOversize() {
		var data = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "Oversize"));
		var larger = data.CompressedBytes.Concat(new byte[] { 1, 2, 3, 4 }).ToArray();
		return (data.Pack, larger);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildCorruptZstd() {
		var garbage = Encoding.UTF8.GetBytes("this is not valid zstd content at all");
		var sha = ComputeSha256Hex(garbage);
		var pack = new GeocodingPackInfo {
			Id = "world-standard",
			Countries = "ALL",
			Subtypes = "ALL",
			CoordScale = 10_000,
			ToleranceScale = 1.0,
			GeometryMode = "territorial",
			DivisionsCount = 1,
			PolygonsCount = 1,
			Compression = "zstd",
			FileName = "corrupt.db.zst",
			DownloadBytes = garbage.Length,
			DownloadSha256 = sha,
			UncompressedBytes = 1024,
			UncompressedSha256 = sha,
			Url = $"{TestPackBaseUrl}/corrupt.db.zst",
		};
		return (pack, garbage);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildUncompressedShaMismatch() {
		var data = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "BadRawSha"));
		return (data.Pack with {
			UncompressedSha256 = new string('f', 64)
		}, data.CompressedBytes);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildDecompressedBomb() {
		var data = CreateCompressedPackBytes(CreateSampleDatabaseBytes("world-standard", "Bomb"));
		return (data.Pack with {
			UncompressedBytes = data.Pack.UncompressedBytes - 10
		}, data.CompressedBytes);
	}

	private static (GeocodingPackInfo Pack, byte[] ResponseBytes) BuildCompressedCase(string packId, byte[] rawBytes) {
		var data = CreateCompressedPackBytes(rawBytes, packId);
		return (data.Pack, data.CompressedBytes);
	}

	private static (GeocodingPackInfo Pack, byte[] CompressedBytes) CreateCompressedPackBytes(byte[] dbBytes, string packId = "world-standard") {
		byte[] compressed;
		using (var output = new MemoryStream()) {
			using (var compression = new CompressionStream(output, level: 3, bufferSize: 0, leaveOpen: true)) {
				compression.Write(dbBytes, 0, dbBytes.Length);
				compression.Flush();
			}
			compressed = output.ToArray();
		}

		var fileName = $"geocoding-{packId}.db.zst";
		var pack = new GeocodingPackInfo {
			Id = packId,
			Countries = "ALL",
			Subtypes = "ALL",
			CoordScale = 10_000,
			ToleranceScale = 1.0,
			GeometryMode = "territorial",
			DivisionsCount = 1,
			PolygonsCount = 1,
			Compression = "zstd",
			FileName = fileName,
			DownloadBytes = compressed.Length,
			DownloadSha256 = ComputeSha256Hex(compressed),
			UncompressedBytes = dbBytes.Length,
			UncompressedSha256 = ComputeSha256Hex(dbBytes),
			Url = $"{TestPackBaseUrl}/{fileName}",
		};
		return (pack, compressed);
	}

	private static byte[] CreateSampleDatabaseBytes(
		string packId,
		string countryName,
		string schemaVersion = "1",
		bool omitPolygonsRtree = false) {
		var tempPath = Path.Combine(Path.GetTempPath(), $"MediaDeck_GeocodingSample_{Guid.NewGuid():N}.db");
		try {
			var cs = new SqliteConnectionStringBuilder {
				DataSource = tempPath,
				Pooling = false,
			}.ConnectionString;

			using (var conn = new SqliteConnection(cs)) {
				conn.Open();
				using (var cmd = conn.CreateCommand()) {
					cmd.CommandText = """
						CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
						CREATE TABLE subtypes (rank INTEGER PRIMARY KEY, name TEXT NOT NULL UNIQUE) WITHOUT ROWID;
						CREATE TABLE divisions (
							id INTEGER PRIMARY KEY,
							parent_id INTEGER,
							subtype_rank INTEGER NOT NULL,
							country_code TEXT,
							primary_name TEXT NOT NULL,
							en_name TEXT,
							lat_e5 INTEGER,
							lon_e5 INTEGER
						);
						CREATE TABLE division_names (
							division_id INTEGER NOT NULL,
							lang TEXT NOT NULL,
							name TEXT NOT NULL,
							PRIMARY KEY (division_id, lang)
						) WITHOUT ROWID;
						CREATE TABLE polygons (
							id INTEGER PRIMARY KEY,
							division_id INTEGER NOT NULL,
							geom BLOB NOT NULL
						);
						""";
					cmd.ExecuteNonQuery();
				}

				if (!omitPolygonsRtree) {
					using var rtreeCmd = conn.CreateCommand();
					rtreeCmd.CommandText = "CREATE VIRTUAL TABLE polygons_rtree USING rtree(id, min_lon, max_lon, min_lat, max_lat);";
					rtreeCmd.ExecuteNonQuery();
				}

				InsertMeta(conn, "pack_id", packId);
				InsertMeta(conn, "schema_version", schemaVersion);
				InsertMeta(conn, "geometry_format", "MDPG1");
				InsertMeta(conn, "coord_scale", "10000");
				InsertMeta(conn, "overture_release", "2026-12-16.0");
				InsertMeta(conn, "built_at", "2026-12-31T00:00:00+00:00");
				InsertMeta(conn, "countries", "ALL");
				InsertMeta(conn, "subtypes", "ALL");
				InsertMeta(conn, "license", "CDLA-Permissive-2.0");

				using (var stCmd = conn.CreateCommand()) {
					stCmd.CommandText = "INSERT INTO subtypes (rank, name) VALUES (1, 'country')";
					stCmd.ExecuteNonQuery();
				}
				using (var divCmd = conn.CreateCommand()) {
					divCmd.CommandText = "INSERT INTO divisions (id, parent_id, subtype_rank, country_code, primary_name, en_name, lat_e5, lon_e5) VALUES (1, NULL, 1, 'JP', @name, @name, 3568000, 13976000)";
					divCmd.Parameters.AddWithValue("@name", countryName);
					divCmd.ExecuteNonQuery();
				}
				var blob = Mdpg1PolygonTests.EncodeMdpg1(10_000, [(139.0, 35.0), (140.0, 35.0), (140.0, 36.0), (139.0, 36.0)]);
				using (var polyCmd = conn.CreateCommand()) {
					polyCmd.CommandText = "INSERT INTO polygons (id, division_id, geom) VALUES (1, 1, @g)";
					polyCmd.Parameters.AddWithValue("@g", blob);
					polyCmd.ExecuteNonQuery();
				}
				if (!omitPolygonsRtree) {
					using var rCmd = conn.CreateCommand();
					rCmd.CommandText = "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (1, 139.0, 140.0, 35.0, 36.0)";
					rCmd.ExecuteNonQuery();
				}
			}

			return File.ReadAllBytes(tempPath);
		} finally {
			if (File.Exists(tempPath)) {
				TestFiles.Delete(tempPath);
			}
		}
	}

	private static void InsertMeta(SqliteConnection conn, string key, string value) {
		using var cmd = conn.CreateCommand();
		cmd.CommandText = "INSERT INTO meta (key, value) VALUES (@k, @v)";
		cmd.Parameters.AddWithValue("@k", key);
		cmd.Parameters.AddWithValue("@v", value);
		cmd.ExecuteNonQuery();
	}

	private static string CreateManifestJson(
		IReadOnlyList<GeocodingPackInfo> packs,
		int schemaVersion = 1,
		string geometryFormat = "MDPG1") {
		var payload = new {
			schemaVersion,
			geometryFormat,
			overtureRelease = "2026-12-16.0",
			generatedAt = "2026-12-31T00:00:00+00:00",
			license = "CDLA-Permissive-2.0",
			packs = packs.Select(p => new {
				id = p.Id,
				countries = p.Countries,
				subtypes = p.Subtypes,
				coordScale = p.CoordScale,
				toleranceScale = p.ToleranceScale,
				geometryMode = p.GeometryMode,
				divisionsCount = p.DivisionsCount,
				polygonsCount = p.PolygonsCount,
				compression = p.Compression,
				fileName = p.FileName,
				downloadBytes = p.DownloadBytes,
				downloadSha256 = p.DownloadSha256,
				uncompressedBytes = p.UncompressedBytes,
				uncompressedSha256 = p.UncompressedSha256,
				url = p.Url,
			}),
		};
		return JsonSerializer.Serialize(payload);
	}

	private static HttpResponseMessage CreateJsonResponse(string json) {
		return new HttpResponseMessage(HttpStatusCode.OK) {
			Content = new StringContent(json, Encoding.UTF8, "application/json"),
		};
	}

	private static HttpResponseMessage CreateBinaryResponse(byte[] bytes) {
		var content = new ByteArrayContent(bytes);
		content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
		content.Headers.ContentLength = bytes.Length;
		return new HttpResponseMessage(HttpStatusCode.OK) {
			Content = content,
		};
	}

	private static string ComputeSha256Hex(byte[] bytes) {
		return Convert.ToHexStringLower(SHA256.HashData(bytes));
	}

	private sealed class StubHttpMessageHandler(
		Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler {
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
			return responder(request, cancellationToken);
		}
	}

	private sealed class StubAppEnvironmentService(Version version) : IAppEnvironmentService {
		public bool IsUnpackaged {
			get {
				return true;
			}
		}

		public Version CurrentVersion {
			get {
				return version;
			}
		}
	}

	private sealed class InlineProgress<T>(Action<T> onReport) : IProgress<T> {
		public void Report(T value) {
			onReport(value);
		}
	}

	/// <summary>
	/// 最初のチャンク送信後に待機し、キャンセルまたは解放シグナルで制御できるテスト用ストリーム。
	/// </summary>
	private sealed class ControlledDownloadStream(
		byte[] data,
		TaskCompletionSource firstChunkSent,
		TaskCompletionSource? releaseGate = null) : Stream {
		private int _offset;

		public override bool CanRead {
			get {
				return true;
			}
		}

		public override bool CanSeek {
			get {
				return false;
			}
		}

		public override bool CanWrite {
			get {
				return false;
			}
		}

		public override long Length {
			get {
				return data.Length;
			}
		}

		public override long Position {
			get {
				return this._offset;
			}
			set {
				throw new NotSupportedException();
			}
		}

		public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
			if (this._offset == 0 && data.Length > 0) {
				var firstLength = Math.Min(Math.Max(1, data.Length / 2), buffer.Length);
				data.AsMemory(0, firstLength).CopyTo(buffer);
				this._offset += firstLength;
				firstChunkSent.TrySetResult();
				return firstLength;
			}

			if (releaseGate is not null) {
				await releaseGate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
			} else {
				var never = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				using var reg = cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
				await never.Task.ConfigureAwait(false);
			}

			var remaining = Math.Min(data.Length - this._offset, buffer.Length);
			if (remaining <= 0) {
				return 0;
			}
			data.AsMemory(this._offset, remaining).CopyTo(buffer);
			this._offset += remaining;
			return remaining;
		}

		public override int Read(byte[] buffer, int offset, int count) {
			throw new NotSupportedException();
		}

		public override void Flush() {
		}

		public override long Seek(long offset, SeekOrigin origin) {
			throw new NotSupportedException();
		}

		public override void SetLength(long value) {
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count) {
			throw new NotSupportedException();
		}
	}
}