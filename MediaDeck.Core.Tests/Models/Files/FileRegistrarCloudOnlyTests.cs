using System.Collections.Concurrent;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FileRegistrar"/> の、中身がクラウドにしかないファイルの扱いの単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileRegistrarCloudOnlyTests : IDisposable {
	private readonly string _root = Directory.CreateTempSubdirectory("MediaDeck_RegistrarCloudOnly_").FullName;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ConfigModel _config = TestConfigModelFactory.Create();
	private readonly TestCloudOnlyFiles _cloudOnlyFiles = new();
	private readonly Mock<IFileReadProblemReporter> _reporter = new();
	/// <summary>オペレーターが受け取った処理（受け取った順）。</summary>
	private readonly ConcurrentQueue<string> _calls = new();

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._root);
	}

	/// <summary>
	/// スキャンで見つけたクラウドにしかないファイルを、設定に従って、対象から外すか、読まずに登録するか、ダウンロードして登録することを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="expectedCalls">行われる処理（区切りは |）。</param>
	/// <param name="expectedDownloads">ダウンロードされるファイル名（区切りは |）。</param>
	/// <param name="expectedTotal">スキャンの対象として数える件数。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.Exclude, "register:local.jpg", "", 1)]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, "register:local.jpg|unread:cloud.jpg", "", 2)]
	[InlineData(CloudOnlyFileScanMode.Download, "register:local.jpg|register:cloud.jpg", "cloud.jpg", 2)]
	public async Task ScanFolderAsync_FollowsScanMode(CloudOnlyFileScanMode scanMode, string expectedCalls, string expectedDownloads, int expectedTotal) {
		this.CreateFile("local.jpg");
		this._cloudOnlyFiles.Add(this.CreateFile("cloud.jpg"));

		var folder = await this.ScanAsync(scanMode);

		this._calls.ShouldBe(Split(expectedCalls), ignoreOrder: true);
		this._cloudOnlyFiles.Downloaded.Select(x => Path.GetFileName(x)).ShouldBe(Split(expectedDownloads));
		folder.TotalCount.Value.ShouldBe(expectedTotal);
		folder.RemainingCount.Value.ShouldBe(0);
		folder.IsScanning.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 対象にしない設定でも、ドロップなどで直接渡されたファイルは、ダウンロードせずに登録することを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WhenExcluded_RegistersWithoutDownload() {
		var path = this.CreateFile("dropped.jpg");
		this._cloudOnlyFiles.Add(path);
		using var sut = this.CreateSut(CloudOnlyFileScanMode.Exclude);

		sut.Enqueue(path);
		await WaitUntilIdleAsync(sut);

		this._calls.ShouldBe(["unread:dropped.jpg"]);
		this._cloudOnlyFiles.Downloaded.ShouldBeEmpty();
	}

	/// <summary>
	/// ダウンロードできなかったファイルを、読み込みエラーにせず、読まずに登録することを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WhenDownloadFails_RegistersAsUnread() {
		var path = this.CreateFile("offline.jpg");
		this._cloudOnlyFiles.Add(path);
		this._cloudOnlyFiles.DownloadError = new IOException("クラウド ファイル プロバイダーが実行されていません。");
		using var sut = this.CreateSut(CloudOnlyFileScanMode.Download);

		sut.Enqueue(path);
		await WaitUntilIdleAsync(sut);

		this._calls.ShouldBe(["unread:offline.jpg"]);
		this._reporter.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 前に読まずに登録したファイルを、次のスキャンで、PC にあるか、ダウンロードしてよい設定の場合だけ読み込むことを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="expectedCalls">行われる処理（区切りは |）。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.Exclude, "reanalyze:1")]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, "reanalyze:1")]
	[InlineData(CloudOnlyFileScanMode.Download, "reanalyze:1|reanalyze:2")]
	public async Task ScanFolderAsync_ReadsUnreadFilesWhenAllowed(CloudOnlyFileScanMode scanMode, string expectedCalls) {
		var cloud = this.CreateFile("cloud.jpg");
		this._cloudOnlyFiles.Add(cloud);
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, this.CreateFile("downloaded.jpg"), configure: SetUnread),
			TestMediaItems.Create(2, cloud, configure: SetUnread),
			TestMediaItems.Create(3, this.CreateFile("normal.jpg")),
			TestMediaItems.Create(4, Path.Combine(this._root, "missing.jpg"), configure: SetUnread));

		await this.ScanAsync(scanMode);

		this._calls.ShouldBe(Split(expectedCalls), ignoreOrder: true);
		this._cloudOnlyFiles.Downloaded.ShouldBe(scanMode == CloudOnlyFileScanMode.Download ? [cloud] : []);
	}

	/// <summary>
	/// 中のファイルが未読み込みだったためにサムネイルのないフォルダーグループを、元になるファイルを読めるときだけ、そのファイルのあとで作り直すことを検証します。
	/// </summary>
	[Fact]
	public async Task ScanFolderAsync_RereadsFolderGroupsWithReadableFiles() {
		// 今回読み込むファイルがあるフォルダー
		var downloaded = this.CreateFile(Path.Combine("downloaded", "sub", "a.jpg"));
		// 読み込み済みのファイルがあるフォルダー
		var read = this.CreateFile(Path.Combine("read", "b.jpg"));
		// 読めるファイルがないフォルダー
		var cloud = this.CreateFile(Path.Combine("cloud", "c.jpg"));
		this._cloudOnlyFiles.Add(cloud);
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, downloaded, configure: SetUnread),
			TestMediaItems.Create(2, read, configure: x => x.ThumbnailFileName = "b.webp"),
			TestMediaItems.Create(3, cloud, configure: SetUnread),
			TestMediaItems.Create(11, Path.Combine(this._root, "downloaded"), MediaType.FolderGroup),
			TestMediaItems.Create(12, Path.Combine(this._root, "read"), MediaType.FolderGroup),
			TestMediaItems.Create(13, Path.Combine(this._root, "cloud"), MediaType.FolderGroup));

		await this.ScanAsync(CloudOnlyFileScanMode.RegisterWithoutDownload, isGroupingRoot: true);

		this._calls.First().ShouldBe("reanalyze:1");
		this._calls.Skip(1).ShouldBe(["reanalyze:11", "reanalyze:12"], ignoreOrder: true);
	}

	/// <summary>
	/// 頼まれた再解析では設定によらずダウンロードし、ダウンロードできない場合は、読み込みエラーにせずに理由を記録することを検証します。
	/// </summary>
	/// <param name="canDownload">ダウンロードできるかどうか。</param>
	/// <param name="expectedCall">行われる処理。</param>
	[Theory]
	[InlineData(true, "reanalyze:1")]
	[InlineData(false, "downloadFailed:1:offline")]
	public async Task ReanalyzeAndWaitAsync_DownloadsFirst(bool canDownload, string expectedCall) {
		var path = this.CreateFile("cloud.jpg");
		this._cloudOnlyFiles.Add(path);
		this._cloudOnlyFiles.DownloadError = canDownload ? null : new IOException("offline");
		using var sut = this.CreateSut(CloudOnlyFileScanMode.Exclude);

		var result = await sut.ReanalyzeAndWaitAsync(1, path, MediaType.Image).WaitAsync(TestTimeouts.Wait);

		result.ShouldNotBeNull().MediaItemId.ShouldBe(1);
		this._calls.ShouldBe([expectedCall]);
		this._cloudOnlyFiles.Downloaded.ShouldBe(canDownload ? [path] : []);
	}

	/// <summary>
	/// 区切り文字でつないだ期待値を分けます。
	/// </summary>
	/// <param name="value">区切り文字でつないだ値。</param>
	/// <returns>分けた値。</returns>
	private static string[] Split(string value) {
		return value.Split('|', StringSplitOptions.RemoveEmptyEntries);
	}

	/// <summary>
	/// レコードを、中身を読んでいない状態にします。
	/// </summary>
	/// <param name="item">対象のレコード。</param>
	private static void SetUnread(MediaItem item) {
		item.HealthStatus = FileHealthStatus.NotRead;
		item.IsCloudOnly = true;
	}

	/// <summary>
	/// 登録ワーカーが処理を終えるまで待機します。
	/// </summary>
	/// <param name="sut">対象の <see cref="FileRegistrar"/>。</param>
	private static async Task WaitUntilIdleAsync(FileRegistrar sut) {
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (!sut.Worker.IsIdle) {
			await Task.Delay(10, timeout.Token);
		}
	}

	/// <summary>
	/// スキャンするフォルダーの中にファイルを作ります。
	/// </summary>
	/// <param name="relativePath">フォルダーからの相対パス。</param>
	/// <returns>作ったファイルのパス。</returns>
	private string CreateFile(string relativePath) {
		var path = Path.Combine(this._root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, relativePath);
		return path;
	}

	/// <summary>
	/// 一時フォルダーをスキャンし、登録が終わるまで待ちます。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="isGroupingRoot">直下のサブフォルダーをフォルダーグループとしてまとめるかどうか。</param>
	/// <returns>スキャンしたフォルダー。</returns>
	private async Task<FolderModel> ScanAsync(CloudOnlyFileScanMode scanMode, bool isGroupingRoot = false) {
		using var sut = this.CreateSut(scanMode);
		var folder = new FolderModel { FolderPath = this._root, IsGroupingRoot = isGroupingRoot };
		await sut.ScanFolderAsync(folder);
		await WaitUntilIdleAsync(sut);
		return folder;
	}

	/// <summary>
	/// 受け取った処理を記録するオペレーターを持つ <see cref="FileRegistrar"/> を作ります。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <returns>テスト対象。</returns>
	private FileRegistrar CreateSut(CloudOnlyFileScanMode scanMode) {
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.CreateMediaItemOperators()).Returns([this.CreateOperator(MediaType.Image), this.CreateOperator(MediaType.FolderGroup)]);
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>())).Returns(true);
		typeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns<string>(path => {
			var factory = new Mock<IMediaItemFactory>();
			factory.Setup(x => x.MediaType).Returns(Directory.Exists(path) ? MediaType.FolderGroup : MediaType.Image);
			return factory.Object;
		});
		return new FileRegistrar(
			this._config,
			NullLogger<FileRegistrar>.Instance,
			typeService.Object,
			problemReporter: this._reporter.Object,
			dbFactory: this._dbFactory,
			cloudOnlyFiles: this._cloudOnlyFiles.CreatePolicy(this._config, scanMode));
	}

	/// <summary>
	/// 受け取った処理を記録するオペレーターを作ります。
	/// </summary>
	/// <param name="mediaType">対象とするメディア種別。</param>
	/// <returns>オペレーター。</returns>
	private IMediaItemOperator CreateOperator(MediaType mediaType) {
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(mediaType);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((string path, CancellationToken _) => this.Record($"register:{Path.GetFileName(path)}", 0, path));
		fileOperator
			.Setup(x => x.RegisterUnreadItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((string path, CancellationToken _) => this.Record($"unread:{Path.GetFileName(path)}", 0, path));
		fileOperator
			.Setup(x => x.ReanalyzeMediaItemAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((long id, CancellationToken _) => this.Record($"reanalyze:{id}", id, null));
		fileOperator
			.Setup(x => x.MarkDownloadFailedAsync(It.IsAny<long>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((long id, Exception error, CancellationToken _) => this.Record($"downloadFailed:{id}:{error.Message}", id, null));
		return fileOperator.Object;
	}

	/// <summary>
	/// 受け取った処理を記録し、その結果のレコードを作ります。
	/// </summary>
	/// <param name="call">受け取った処理。</param>
	/// <param name="id">レコードの ID。</param>
	/// <param name="path">ファイルのパス。</param>
	/// <returns>結果のレコード。</returns>
	private MediaItem Record(string call, long id, string? path) {
		this._calls.Enqueue(call);
		return TestMediaItems.Create(id, path);
	}
}