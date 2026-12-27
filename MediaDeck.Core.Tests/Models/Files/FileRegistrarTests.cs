using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;

using Microsoft.EntityFrameworkCore;

using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

[Collection(FileNotificationsCollection.Name)]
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
	/// 登録処理が例外で失敗したとき、フォールバック登録を行い読み込めなかった旨を通知することを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_RegistrationThrows_RegistersFallbackAndReportsUnreadable() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var fallbackItem = new MediaItem {
			MediaItemId = 42,
			MediaType = MediaType.Image,
			FilePath = "broken.png",
			DirectoryPath = ".",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			HealthStatus = FileHealthStatus.ReadError,
			ErrorMessage = "broken"
		};
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync("broken.png", It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidDataException("broken"));
		fileOperator
			.Setup(x => x.RegisterFallbackErrorItemAsync("broken.png", It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(fallbackItem);

		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, []);

		MediaItem? registeredNotification = null;
		using var sub = FileNotifications.FileRegistered.Subscribe(x => {
			if (x.FilePath == "broken.png") {
				registeredNotification = x;
			}
		});

		sut.Enqueue("broken.png");
		await WaitUntilIdleAsync(sut);

		fileOperator.Verify(x => x.RegisterFallbackErrorItemAsync("broken.png", It.IsAny<InvalidDataException>(), It.IsAny<CancellationToken>()), Times.Once);
		reporter.Verify(x => x.ReportUnreadable("broken.png"), Times.Once);
		reporter.Verify(x => x.ReportRegistrationFailed(It.IsAny<string>()), Times.Never);
		registeredNotification.ShouldBeSameAs(fallbackItem);
	}

	/// <summary>
	/// フォールバック登録自体が例外で失敗したとき、登録失敗として通知することを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_FallbackThrows_ReportsRegistrationFailed() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync("broken2.png", It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidDataException("broken"));
		fileOperator
			.Setup(x => x.RegisterFallbackErrorItemAsync("broken2.png", It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("db failed"));

		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, []);

		sut.Enqueue("broken2.png");
		await WaitUntilIdleAsync(sut);

		reporter.Verify(x => x.ReportRegistrationFailed("broken2.png"), Times.Once);
		reporter.Verify(x => x.ReportUnreadable(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 共有違反（ロック中）はリトライし、リトライ中に解除されれば正常登録されることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_SharingViolationThenSucceeds_RetriesWithoutErrorFallback() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var attempts = 0;
		var normalItem = new MediaItem {
			MediaItemId = 10,
			MediaType = MediaType.Image,
			FilePath = "locked.png",
			DirectoryPath = ".",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			HealthStatus = FileHealthStatus.Normal
		};
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync("locked.png", It.IsAny<CancellationToken>()))
			.Returns(() => {
				attempts++;
				if (attempts == 1) {
					return Task.FromException<MediaItem?>(new IOException("locked", unchecked((int)0x80070020)));
				}
				return Task.FromResult<MediaItem?>(normalItem);
			});

		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, [TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10)]);

		sut.Enqueue("locked.png");
		await WaitUntilIdleAsync(sut);

		attempts.ShouldBe(2);
		fileOperator.Verify(x => x.RegisterFallbackErrorItemAsync(It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()), Times.Never);
		reporter.Verify(x => x.ReportUnreadable(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 共有違反がリトライ上限を超過した場合、フォールバック登録されることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_SharingViolationExceedsRetries_FallsBackToErrorItem() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var attempts = 0;
		var fallbackItem = new MediaItem {
			MediaItemId = 11,
			MediaType = MediaType.Image,
			FilePath = "still-locked.png",
			DirectoryPath = ".",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			HealthStatus = FileHealthStatus.ReadError
		};
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync("still-locked.png", It.IsAny<CancellationToken>()))
			.Returns(() => {
				attempts++;
				return Task.FromException<MediaItem?>(new IOException("locked", unchecked((int)0x80070020)));
			});
		fileOperator
			.Setup(x => x.RegisterFallbackErrorItemAsync("still-locked.png", It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(fallbackItem);

		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, [TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(5)]);

		sut.Enqueue("still-locked.png");
		await WaitUntilIdleAsync(sut);

		attempts.ShouldBe(3);
		fileOperator.Verify(x => x.RegisterFallbackErrorItemAsync("still-locked.png", It.IsAny<IOException>(), It.IsAny<CancellationToken>()), Times.Once);
		reporter.Verify(x => x.ReportUnreadable("still-locked.png"), Times.Once);
	}

	/// <summary>
	/// 再解析の完了待機で正常復帰・失敗・共有違反上限時のエラー記録が正しく行われることを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAndWaitAsync_ReturnsUpdatedItemAndHandlesSharingViolationLimit() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var normalItem = new MediaItem {
			MediaItemId = 100,
			MediaType = MediaType.Image,
			FilePath = "repaired.png",
			DirectoryPath = ".",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			HealthStatus = FileHealthStatus.Normal
		};
		var lockedErrorItem = new MediaItem {
			MediaItemId = 101,
			MediaType = MediaType.Image,
			FilePath = "locked-reanalyze.png",
			DirectoryPath = ".",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			HealthStatus = FileHealthStatus.ReadError
		};
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.ReanalyzeMediaItemAsync(100, It.IsAny<CancellationToken>()))
			.ReturnsAsync(normalItem);
		fileOperator
			.Setup(x => x.ReanalyzeMediaItemAsync(101, It.IsAny<CancellationToken>()))
			.ThrowsAsync(new IOException("locked", unchecked((int)0x80070020)));
		fileOperator
			.Setup(x => x.MarkReadErrorAsync(101, "locked-reanalyze.png", It.IsAny<Exception>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(lockedErrorItem);

		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, [TimeSpan.FromMilliseconds(5)]);

		var result1 = await sut.ReanalyzeAndWaitAsync(100, "repaired.png", MediaType.Image);
		result1.ShouldBeSameAs(normalItem);

		var result2 = await sut.ReanalyzeAndWaitAsync(101, "locked-reanalyze.png", MediaType.Image);
		result2.ShouldBeSameAs(lockedErrorItem);
		fileOperator.Verify(x => x.MarkReadErrorAsync(101, "locked-reanalyze.png", It.IsAny<IOException>(), It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 登録待ちの間にファイルが消えた場合は、失敗として通知しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_FileNotFound_DoesNotReportFailure() {
		var reporter = new Mock<IFileReadProblemReporter>();
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.RegisterMediaItemAsync("gone.png", It.IsAny<CancellationToken>()))
			.ThrowsAsync(new FileNotFoundException("gone"));
		using var sut = this.CreateWithOperator(fileOperator.Object, reporter.Object, []);

		sut.Enqueue("gone.png");
		await WaitUntilIdleAsync(sut);

		reporter.Verify(x => x.ReportRegistrationFailed(It.IsAny<string>()), Times.Never);
		reporter.Verify(x => x.ReportUnreadable(It.IsAny<string>()), Times.Never);
		fileOperator.Verify(x => x.RegisterFallbackErrorItemAsync(It.IsAny<string>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	/// <summary>
	/// 指定したオペレーターを持つ <see cref="FileRegistrar"/> を作ります。
	/// </summary>
	private FileRegistrar CreateWithOperator(IMediaItemOperator fileOperator, IFileReadProblemReporter reporter, TimeSpan[] retryDelays) {
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(MediaType.Image);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([fileOperator]);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(factory.Object);
		return new FileRegistrar(
			this._config,
			new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object,
			mediaItemTypeService.Object,
			priorityGate: null,
			problemReporter: reporter,
			sharingViolationRetryDelays: retryDelays);
	}

	private static async Task WaitUntilIdleAsync(FileRegistrar sut) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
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
			TestFiles.DeleteDirectory(tempDir);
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
			var timeout = DateTime.UtcNow + TestTimeouts.Wait;
			while (folder.IsScanning.Value && DateTime.UtcNow < timeout) {
				await Task.Delay(50);
			}

			folder.IsScanning.Value.ShouldBeFalse();
			folder.TotalCount.Value.ShouldBe(2);
			folder.RemainingCount.Value.ShouldBe(0);
		} finally {
			sut.Dispose();
			TestFiles.DeleteDirectory(tempDir);
		}
	}

	/// <summary>
	/// フォルダごとにまとめる設定のとき、直下のサブフォルダがファイルより後に登録待ちへ入り、対象外のファイルと孫フォルダは入らないことを検証します。
	/// </summary>
	[Fact]
	public async Task ScanFolderAsync_GroupingRoot_RegistersFilesBeforeDirectChildFolders() {
		var root = Path.Combine(Path.GetTempPath(), $"MD_Test_{Guid.NewGuid()}");
		var child = Path.Combine(root, "child");
		var grandChild = Path.Combine(child, "grandchild");
		Directory.CreateDirectory(grandChild);
		var photo = Path.Combine(grandChild, "photo.png");
		File.WriteAllText(photo, "dummy");
		File.WriteAllText(Path.Combine(root, "memo.txt"), "dummy");

		var processed = new System.Collections.Concurrent.ConcurrentQueue<string>();
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.IsTargetPath(It.IsAny<string>())).Returns<string>(x => x.EndsWith(".png", StringComparison.Ordinal));
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns<string>(x => {
			processed.Enqueue(x);
			throw new InvalidOperationException("登録処理はこのテストの対象外");
		});

		var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		try {
			await sut.ScanFolderAsync(new FolderModel { FolderPath = root, IsGroupingRoot = true });
			await WaitUntilIdleAsync(sut);

			processed.ShouldBe([photo, child]);
		} finally {
			sut.Dispose();
			TestFiles.DeleteDirectory(root);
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
			gate.Wait(TestTimeouts.Wait);
			throw new InvalidOperationException("登録処理はこのテストの対象外");
		});

		var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		try {
			var parent = new FolderModel { FolderPath = parentDir };
			var child = new FolderModel { FolderPath = childDir };
			await sut.ScanFolderAsync(parent);
			await sut.ScanFolderAsync(child);
			gate.Set();

			var timeout = DateTime.UtcNow + TestTimeouts.Wait;
			while ((parent.IsScanning.Value || child.IsScanning.Value) && DateTime.UtcNow < timeout) {
				await Task.Delay(50);
			}

			parent.IsScanning.Value.ShouldBeFalse();
			parent.RemainingCount.Value.ShouldBe(0);
			child.IsScanning.Value.ShouldBeFalse();
			child.RemainingCount.Value.ShouldBe(0);
		} finally {
			sut.Dispose();
			TestFiles.DeleteDirectory(parentDir);
		}
	}

	/// <summary>
	/// ReanalyzeAndWaitAsync の成功時に FileReanalyzed 通知が更新済みレコードで発行されることを確認する。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAndWaitAsync_EmitsFileReanalyzedNotification() {
		var filePath = Path.Combine(Path.GetTempPath(), $"reanalyze_{Guid.NewGuid():N}.png");
		var updatedRecord = new MediaDeck.Composition.Tables.MediaItem {
			MediaItemId = 99,
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			FilePath = filePath,
			DirectoryPath = Path.GetTempPath(),
			Description = string.Empty,
			HealthStatus = MediaDeck.Composition.Enum.FileHealthStatus.Normal
		};

		var opMock = new Mock<IMediaItemOperator>();
		opMock.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		opMock.Setup(x => x.ReanalyzeMediaItemAsync(99, It.IsAny<CancellationToken>()))
			.ReturnsAsync(updatedRecord);

		var factoryMock = new Mock<IMediaItemFactory>();
		factoryMock.Setup(x => x.MediaType).Returns(MediaType.Image);

		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([opMock.Object]);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(filePath)).Returns(factoryMock.Object);

		using var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		var emitted = new List<MediaDeck.Composition.Tables.MediaItem>();
		using var sub = MediaDeck.Core.Models.NotificationDispatcher.FileNotifications.FileReanalyzed.Subscribe(item => emitted.Add(item));

		var result = await sut.ReanalyzeAndWaitAsync(99, filePath, MediaType.Image, CancellationToken.None);

		result.ShouldBeSameAs(updatedRecord);
		emitted.ShouldContain(updatedRecord);
	}

	[Fact]
	public void Dispose_DoesNotThrow() {
		Should.NotThrow(() => this._sut.Dispose());
	}

	/// <summary>
	/// 結果を受け取った直後に同じ対象の再解析を頼んでも、待機タスクが取り消されないことを検証します。
	/// </summary>
	[Fact(Timeout = TestTimeouts.WaitMilliseconds)]
	public async Task ReanalyzeAndWaitAsync_RequestedAgainRightAfterResult_IsNotCanceled() {
		const string filePath = "again.png";
		var updated = new MediaDeck.Composition.Tables.MediaItem {
			MediaItemId = 7001,
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			FilePath = filePath,
			DirectoryPath = string.Empty,
			Description = string.Empty
		};
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator.Setup(x => x.ReanalyzeMediaItemAsync(7001, It.IsAny<CancellationToken>())).ReturnsAsync(updated);
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(MediaType.Image);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([fileOperator.Object]);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(filePath)).Returns(factory.Object);
		using var sut = new FileRegistrar(this._config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		Task<MediaDeck.Composition.Tables.MediaItem?>? second = null;
		// 1 回目の結果を返してから後始末をするまでの間に、2 回目を頼む
		using var subscription = MediaDeck.Core.Models.NotificationDispatcher.FileNotifications.FilesChanged
			.Subscribe(_ => second ??= sut.ReanalyzeAndWaitAsync(7001, filePath, MediaType.Image));

		(await sut.ReanalyzeAndWaitAsync(7001, filePath, MediaType.Image)).ShouldBe(updated);
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (sut.Worker.CompletedCount.Value < 1 || !sut.Worker.IsIdle) {
			await Task.Delay(10, timeout.Token);
		}

		(await second!).ShouldBe(updated);
	}

	/// <summary>
	/// 登録済みのファイルは、パスの大文字と小文字だけが違っていても、スキャンで登録し直さないことを検証します。
	/// </summary>
	/// <param name="registeredName">登録済みのファイル名。</param>
	/// <param name="currentName">名前が変わったあとの、今のファイル名。</param>
	[Theory(Timeout = TestTimeouts.WaitMilliseconds)]
	[InlineData("PHOTO.PNG", "photo.png")]
	[InlineData("ＡＢＣ.png", "ａｂｃ.png")]
	[InlineData("ÉTÉ.png", "été.png")]
	public async Task ScanFolderAsync_SkipsRegisteredPathsIgnoringCase(string registeredName, string currentName) {
		var (processed, folder) = await ScanAsync(this._config, [currentName, "new.png"], [registeredName]);

		processed.ShouldBe(["new.png"]);
		folder.TotalCount.Value.ShouldBe(2);
		folder.RemainingCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 大文字と小文字だけが違うファイルが両方あるときは、別のファイルとして、まだのものだけを登録することを検証します。
	/// 大文字と小文字を区別する設定のフォルダーで起こるため、区別するファイルシステムの上でだけ確かめます。
	/// </summary>
	/// <param name="registeredNames">登録済みのファイル名（区切りは |）。</param>
	/// <param name="expectedNames">登録されるファイル名（区切りは |）。</param>
	[Theory(Timeout = TestTimeouts.WaitMilliseconds)]
	[InlineData("", "ＡＢＣ.png|ａｂｃ.png")]
	[InlineData("ＡＢＣ.png", "ａｂｃ.png")]
	[InlineData("ＡＢＣ.png|ａｂｃ.png", "")]
	public async Task ScanFolderAsync_WhenBothCaseVariantsExist_RegistersEach(string registeredNames, string expectedNames) {
		if (OperatingSystem.IsWindows()) {
			return;
		}

		var (processed, folder) = await ScanAsync(
			this._config,
			["ＡＢＣ.png", "ａｂｃ.png"],
			registeredNames.Split('|', StringSplitOptions.RemoveEmptyEntries));

		processed.Order(StringComparer.Ordinal).ShouldBe(expectedNames.Split('|', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal));
		folder.TotalCount.Value.ShouldBe(2);
		folder.RemainingCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 一時フォルダーに空のファイルを作ってスキャンし、登録に回されたファイルを調べます。
	/// </summary>
	/// <param name="config">設定。</param>
	/// <param name="fileNames">フォルダーに置くファイル名。</param>
	/// <param name="registeredNames">データベースに登録しておくファイル名。</param>
	/// <returns>登録に回されたファイル名と、スキャンしたフォルダー。</returns>
	private static async Task<(string[] Processed, FolderModel Folder)> ScanAsync(ConfigModel config, string[] fileNames, string[] registeredNames) {
		var root = Path.Combine(Path.GetTempPath(), $"MD_Test_{Guid.NewGuid()}");
		Directory.CreateDirectory(root);
		foreach (var name in fileNames) {
			File.WriteAllText(Path.Combine(root, name), "dummy");
		}
		using var connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
		connection.Open();
		var options = new DbContextOptionsBuilder<MediaDeckDbContext>().UseSqlite(connection).Options;
		await using (var db = new MediaDeckDbContext(options)) {
			await db.Database.EnsureCreatedAsync();
			db.MediaItems.AddRange(registeredNames.Select(name => new MediaDeck.Composition.Tables.MediaItem {
				MediaType = MediaType.Image,
				IsUnderFolderGroup = false,
				FilePath = Path.Combine(root, name),
				DirectoryPath = root,
				Description = string.Empty
			}));
			await db.SaveChangesAsync();
		}
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(() => new MediaDeckDbContext(options));
		var processed = new System.Collections.Concurrent.ConcurrentQueue<string>();
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(MediaType.Unknown);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.IsTargetPath(It.IsAny<string>())).Returns(true);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Callback<string>(processed.Enqueue).Returns(factory.Object);
		var sut = new FileRegistrar(config, new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object, dbFactory: dbFactory.Object);
		try {
			var folder = new FolderModel { FolderPath = root };

			await sut.ScanFolderAsync(folder);
			using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
			while (folder.IsScanning.Value) {
				await Task.Delay(10, timeout.Token);
			}
			return ([.. processed.Select(x => Path.GetFileName(x)!)], folder);
		} finally {
			sut.Dispose();
			TestFiles.DeleteDirectory(root);
		}
	}
}