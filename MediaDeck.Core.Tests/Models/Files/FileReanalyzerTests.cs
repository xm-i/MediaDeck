using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Tests.Models.Files.Sort;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FileReanalyzer"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileReanalyzerTests : IDisposable {
	private readonly AppNotificationDispatcher _dispatcher = new();
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;

	public FileReanalyzerTests() {
		this._subscription = this._dispatcher.Notify.Subscribe(x => this._notifications.Add(x));
	}

	public void Dispose() {
		this._subscription.Dispose();
	}

	/// <summary>
	/// 対象が 0 件の場合は何も通知せず (0, 0) を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_EmptyTargets_ReturnsZeroAndDoesNotNotify() {
		using var registrar = this.CreateRegistrar(new Mock<IMediaItemOperator>().Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([]);

		result.SucceededCount.ShouldBe(0);
		result.FailedCount.ShouldBe(0);
		this._notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 全件が正常復帰した場合、成功通知を 1 回発行することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_AllSucceeded_NotifiesSuccess() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, FilePath = "a.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = true, HealthStatus = FileHealthStatus.Normal });

		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image }]);

		result.SucceededCount.ShouldBe(1);
		result.FailedCount.ShouldBe(0);
		var notif = this._notifications.ShouldHaveSingleItem();
		notif.Severity.ShouldBe(NotificationSeverity.Success);
		notif.Message.ShouldBe("FileReanalyzer_SucceededSingle");
	}

	/// <summary>
	/// ファイルが見つからなかった場合は、成功ではなく失敗として通知することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_FileMissing_NotifiesError() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, FilePath = "a.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = false, HealthStatus = FileHealthStatus.Normal });
		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image }]);

		result.FailedCount.ShouldBe(1);
		this._notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Error);
	}

	/// <summary>
	/// 読み込み済みのファイルをクラウドからダウンロードできなかった場合は、読み取り状態が正常でも、失敗として通知することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_DownloadFailed_NotifiesError() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(TestMediaItems.Create(1, "a.jpg", configure: x => x.ErrorMessage = "offline"));
		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image }]);

		result.FailedCount.ShouldBe(1);
		this._notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Error);
	}

	/// <summary>
	/// 成功と失敗が混在した場合、警告通知を発行して件数を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_MixedResults_NotifiesWarning() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, FilePath = "a.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = true, HealthStatus = FileHealthStatus.Normal });
		op.Setup(x => x.ReanalyzeMediaItemAsync(2, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, FilePath = "b.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = true, HealthStatus = FileHealthStatus.ReadError });

		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([
			new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image },
			new TestFileModel { Id = 2, FilePath = "b.jpg", MediaType = MediaType.Image }
		]);

		result.SucceededCount.ShouldBe(1);
		result.FailedCount.ShouldBe(1);
		var notif = this._notifications.ShouldHaveSingleItem();
		notif.Severity.ShouldBe(NotificationSeverity.Warning);
	}

	/// <summary>
	/// 再解析中に想定外の例外が起きても残りの再解析を続け、失敗として数えて通知することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_UnexpectedException_CountsAsFailedAndContinues() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("db locked"));
		op.Setup(x => x.ReanalyzeMediaItemAsync(2, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, FilePath = "b.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = true, HealthStatus = FileHealthStatus.Normal });

		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([
			new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image },
			new TestFileModel { Id = 2, FilePath = "b.jpg", MediaType = MediaType.Image }
		]);

		result.SucceededCount.ShouldBe(1);
		result.FailedCount.ShouldBe(1);
		var notif = this._notifications.ShouldHaveSingleItem();
		notif.Severity.ShouldBe(NotificationSeverity.Warning);
		op.Verify(x => x.ReanalyzeMediaItemAsync(2, It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 再解析の途中で登録レーンが中止されたら、残りを再解析せず、中止した分を失敗に数えないことを検証します。
	/// </summary>
	[Fact(Timeout = TestTimeouts.WaitMilliseconds)]
	public async Task ReanalyzeAsync_LaneCanceled_StopsRemainingAndDoesNotCountAsFailed() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, FilePath = "a.jpg", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = true, HealthStatus = FileHealthStatus.Normal });
		op.Setup(x => x.ReanalyzeMediaItemAsync(2, It.IsAny<CancellationToken>()))
			.Returns<long, CancellationToken>(async (_, ct) => {
				started.SetResult();
				await Task.Delay(Timeout.Infinite, ct);
				return null;
			});
		using var registrar = this.CreateRegistrar(op.Object);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var task = sut.ReanalyzeAsync([
			new TestFileModel { Id = 1, FilePath = "a.jpg", MediaType = MediaType.Image },
			new TestFileModel { Id = 2, FilePath = "b.jpg", MediaType = MediaType.Image },
			new TestFileModel { Id = 3, FilePath = "c.jpg", MediaType = MediaType.Image }
		]);
		await started.Task;
		registrar.Worker.Cancel();
		var result = await task;

		result.SucceededCount.ShouldBe(1);
		result.FailedCount.ShouldBe(0);
		this._notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Success);
		op.Verify(x => x.ReanalyzeMediaItemAsync(3, It.IsAny<CancellationToken>()), Times.Never);
	}

	/// <summary>
	/// フォルダーが無くなってパスから種別を判定できないフォルダーグループも再解析し、失敗として通知することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeAsync_MissingFolderGroup_NotifiesError() {
		var op = new Mock<IMediaItemOperator>();
		op.Setup(x => x.TargetMediaType).Returns(MediaType.FolderGroup);
		op.Setup(x => x.ReanalyzeMediaItemAsync(1, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaItem { MediaItemId = 1, MediaType = MediaType.FolderGroup, FilePath = "gone", DirectoryPath = ".", Description = "", IsUnderFolderGroup = false, IsExists = false, HealthStatus = FileHealthStatus.Normal });
		using var registrar = this.CreateRegistrar(op.Object, MediaType.Unknown);
		var sut = new FileReanalyzer(registrar, this._dispatcher, new StubStringProvider());

		var result = await sut.ReanalyzeAsync([new TestFileModel { Id = 1, FilePath = "gone", MediaType = MediaType.FolderGroup }]);

		result.FailedCount.ShouldBe(1);
		this._notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Error);
	}

	/// <summary>
	/// 指定したオペレーターを持つ <see cref="FileRegistrar"/> を作ります。
	/// </summary>
	/// <param name="op">メディアアイテムのオペレーター。</param>
	/// <param name="mediaTypeByPath">パスから判定される種別。</param>
	/// <returns>作った <see cref="FileRegistrar"/>。</returns>
	private FileRegistrar CreateRegistrar(IMediaItemOperator op, MediaType mediaTypeByPath = MediaType.Image) {
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(mediaTypeByPath);
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.CreateMediaItemOperators()).Returns([op]);
		typeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(factory.Object);
		return new FileRegistrar(
			TestConfigModelFactory.Create(),
			new Mock<ILogger<FileRegistrar>>().Object,
			typeService.Object,
			priorityGate: null,
			problemReporter: null,
			sharingViolationRetryDelays: []);
	}
}