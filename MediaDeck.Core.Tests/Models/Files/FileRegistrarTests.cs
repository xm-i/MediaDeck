using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.Files;

using Moq;

using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

public class FileRegistrarTests {
	private readonly FileRegistrar _sut;
	private readonly ConfigModel _config;

	public FileRegistrarTests() {
		this._config = TestConfigModelFactory.Create();
		var logger = new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>();
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);

		this._sut = new FileRegistrar(this._config, logger.Object, mediaItemTypeService.Object);
	}

	[Fact]
	public void Config_ReturnsSameInstance() {
		this._sut.Config.ShouldBeSameAs(this._config);
	}

	[Fact]
	public void Worker_InitiallyIdle() {
		this._sut.Worker.IsIdle.ShouldBeTrue();
		this._sut.Worker.TargetCount.Value.ShouldBe(0);
	}

	[Fact]
	public async Task Enqueue_AddsItemToQueueAndProcesses() {
		this._sut.Enqueue("file1.png");
		this._sut.Worker.TargetCount.Value.ShouldBe(1);
		await WaitUntilIdleAsync(this._sut);
		this._sut.Worker.CompletedCount.Value.ShouldBe(1);
	}

	[Fact]
	public async Task EnqueueRange_AddsItemsToQueue() {
		this._sut.EnqueueRange(["file1.png", "file2.png"]);
		this._sut.Worker.TargetCount.Value.ShouldBe(2);
		await WaitUntilIdleAsync(this._sut);
		this._sut.Worker.CompletedCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 大文字小文字だけが異なる同一パスは、処理待ちの間は重複として 1 件にまとめられることを確認します。
	/// </summary>
	[Fact]
	public void EnqueueRange_DuplicatePathIgnoringCase_IsDeduplicated() {
		this._sut.EnqueueRange(["C:\\dir\\file1.png", "c:\\DIR\\FILE1.PNG", "C:\\dir\\file2.png"]);
		this._sut.Worker.TargetCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 登録ワーカーが処理を終えるまで待機します。
	/// </summary>
	/// <param name="sut">対象の FileRegistrar</param>
	/// <summary>
	/// 登録処理が例外で失敗したとき、ログだけでなく利用者へ知らせることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_RegistrationThrows_ReportsFailure() {
		var reporter = new Mock<IFileReadProblemReporter>();
		using var sut = this.CreateWithOperator(new InvalidDataException("broken"), reporter.Object);

		sut.Enqueue("broken.png");
		await WaitUntilIdleAsync(sut);

		reporter.Verify(x => x.ReportRegistrationFailed("broken.png"), Times.Once);
	}

	/// <summary>
	/// 登録待ちの間にファイルが消えた場合は、失敗として通知しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_FileNotFound_DoesNotReportFailure() {
		var reporter = new Mock<IFileReadProblemReporter>();
		using var sut = this.CreateWithOperator(new FileNotFoundException("gone"), reporter.Object);

		sut.Enqueue("gone.png");
		await WaitUntilIdleAsync(sut);

		reporter.Verify(x => x.ReportRegistrationFailed(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 画像として扱い、登録時に指定の例外を投げるオペレーターを持つ <see cref="FileRegistrar"/> を作ります。
	/// </summary>
	/// <param name="exception">登録時に投げる例外。</param>
	/// <param name="reporter">失敗の報告先。</param>
	/// <returns>テスト対象。</returns>
	private FileRegistrar CreateWithOperator(Exception exception, IFileReadProblemReporter reporter) {
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(MediaType.Image);
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(exception);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([fileOperator.Object]);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(factory.Object);
		return new FileRegistrar(
			this._config,
			new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object,
			mediaItemTypeService.Object,
			problemReporter: reporter);
	}

	private static async Task WaitUntilIdleAsync(FileRegistrar sut) {
		var timeout = DateTime.UtcNow.AddSeconds(5);
		while (!sut.Worker.IsIdle && DateTime.UtcNow < timeout) {
			await Task.Delay(10);
		}
		sut.Worker.IsIdle.ShouldBeTrue();
	}

	[Fact]
	public async Task ScanFolderAsync_InvalidDirectory_ResetsIsScanningToFalse() {
		var nonExistentPath = Path.Combine(Path.GetTempPath(), $"NonExistentPath_{Guid.NewGuid()}");
		var folder = new FolderModel { FolderPath = nonExistentPath };
		await Should.ThrowAsync<DirectoryNotFoundException>(async () => {
			await this._sut.ScanFolderAsync(folder);
		});
		folder.IsScanning.Value.ShouldBeFalse();
	}

	[Fact]
	public async Task ScanFolderAsync_ValidEmptyFolder_CompletesAndSetsIsScanningToFalse() {
		var tempDir = Path.Combine(Path.GetTempPath(), $"MD_Test_{Guid.NewGuid()}");
		Directory.CreateDirectory(tempDir);
		try {
			var folder = new FolderModel { FolderPath = tempDir };
			await this._sut.ScanFolderAsync(folder);
			folder.IsScanning.Value.ShouldBeFalse();
			folder.TotalCount.Value.ShouldBe(0);
			folder.RemainingCount.Value.ShouldBe(0);
		} finally {
			Directory.Delete(tempDir, true);
		}
	}

	[Fact]
	public async Task ScanFolderAsync_FolderWithFiles_SetsTotalAndRemainingCount() {
		var tempDir = Path.Combine(Path.GetTempPath(), $"MD_Test_{Guid.NewGuid()}");
		Directory.CreateDirectory(tempDir);
		var file1 = Path.Combine(tempDir, "test1.png");
		var file2 = Path.Combine(tempDir, "test2.jpg");
		File.WriteAllText(file1, "dummy");
		File.WriteAllText(file2, "dummy");

		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.IsTargetPath(It.IsAny<string>())).Returns(true);

		var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		try {
			var folder = new FolderModel { FolderPath = tempDir };
			await sut.ScanFolderAsync(folder);

			// バックグラウンドでの登録処理完了を待機
			var timeout = DateTime.UtcNow.AddSeconds(5);
			while (folder.IsScanning.Value && DateTime.UtcNow < timeout) {
				await Task.Delay(50);
			}

			folder.IsScanning.Value.ShouldBeFalse();
			folder.TotalCount.Value.ShouldBe(2);
			folder.RemainingCount.Value.ShouldBe(0);
		} finally {
			sut.Dispose();
			Directory.Delete(tempDir, true);
		}
	}

	/// <summary>
	/// 入れ子の登録フォルダー（親と子）を続けてスキャンしたとき、子の配下のファイルが登録キューで 1 件にまとめられても、
	/// 親と子の両方の残件数が 0 になりスキャン中の表示が解除されることを検証します。
	/// </summary>
	[Fact]
	public async Task ScanFolderAsync_NestedFolders_BothFinishScanning() {
		var parentDir = Path.Combine(Path.GetTempPath(), $"MD_Test_{Guid.NewGuid()}");
		var childDir = Path.Combine(parentDir, "child");
		Directory.CreateDirectory(childDir);
		File.WriteAllText(Path.Combine(parentDir, "a.png"), "dummy");
		File.WriteAllText(Path.Combine(childDir, "b.png"), "dummy");

		// 両方のスキャンが終わるまで登録処理を止め、子の配下のファイルが登録待ちのうちに子をスキャンさせる
		using var gate = new ManualResetEventSlim(false);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.IsTargetPath(It.IsAny<string>())).Returns(true);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(() => {
			gate.Wait(TimeSpan.FromSeconds(5));
			throw new InvalidOperationException("登録処理はこのテストの対象外");
		});

		var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		try {
			var parent = new FolderModel { FolderPath = parentDir };
			var child = new FolderModel { FolderPath = childDir };
			await sut.ScanFolderAsync(parent);
			await sut.ScanFolderAsync(child);
			gate.Set();

			var timeout = DateTime.UtcNow.AddSeconds(5);
			while ((parent.IsScanning.Value || child.IsScanning.Value) && DateTime.UtcNow < timeout) {
				await Task.Delay(50);
			}

			parent.IsScanning.Value.ShouldBeFalse();
			parent.RemainingCount.Value.ShouldBe(0);
			child.IsScanning.Value.ShouldBeFalse();
			child.RemainingCount.Value.ShouldBe(0);
		} finally {
			sut.Dispose();
			Directory.Delete(parentDir, true);
		}
	}

	[Fact]
	public void Dispose_DoesNotThrow() {
		Should.NotThrow(() => this._sut.Dispose());
	}
}