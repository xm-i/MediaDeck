using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Services.FileStatusUpdater;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.Shutdown;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using MediaDeck.Core.Services.Update;
using MediaDeck.Core.Stores.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Shutdown;

/// <summary>
/// <see cref="GracefulShutdownService"/> の単体テスト。
/// </summary>
public sealed class GracefulShutdownServiceTests {
	private static readonly TimeSpan WaitLimit = TestTimeouts.Wait;

	/// <summary>
	/// 何も処理していない場合はすべて停止し、以後の DB 書き込みと登録を受け付けないことを検証します。
	/// </summary>
	[Fact]
	public async Task StopAsync_WhenIdle_StopsEverythingOnce() {
		using var sut = new Sut(_ => { });

		var first = sut.Service.StopAsync(WaitLimit, WaitLimit);
		var second = sut.Service.StopAsync(WaitLimit, WaitLimit);

		second.ShouldBeSameAs(first);
		(await first.WaitAsync(WaitLimit)).ShouldBeTrue();
		sut.PreHashWorker.Verify(x => x.StopAsync(), Times.Once);
		sut.FullHashWorker.Verify(x => x.StopAsync(), Times.Once);
		sut.ThumbnailRegenerationWorker.Verify(x => x.StopAsync(), Times.Once);
		sut.WebViewer.Verify(x => x.StopAsync(), Times.Once);
		sut.VideoResumePosition.Verify(x => x.FlushAsync(), Times.Once);
		sut.IsVideoResumePositionSaved.ShouldBeTrue();
		sut.IsMediaViewHistorySaved.ShouldBeTrue();
		sut.Service.KillExternalProcessesCallCount.ShouldBe(1);
		await Should.ThrowAsync<OperationCanceledException>(() => sut.Coordinator.ExecuteAsync(_ => Task.CompletedTask));
		sut.Registrar.EnqueueRange(["late"]);
		sut.Registrar.Worker.IsIdle.ShouldBeTrue();
	}

	/// <summary>
	/// 処理が時間内に止まらない場合でも、待機を打ち切って停止処理を終え、処理待ちの項目を破棄することを検証します。
	/// </summary>
	[Fact]
	public async Task StopAsync_WhenWorkDoesNotStopInTime_ReturnsFalse() {
		using var release = new ManualResetEventSlim();
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var metadataStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using (var sut = new Sut(_ => {
			started.TrySetResult();
			release.Wait();
		}, async ct => {
			metadataStarted.TrySetResult();
			await Task.Delay(Timeout.Infinite, ct);
		})) {
			sut.Registrar.EnqueueRange(["a", "b", "c"]);
			sut.Metadata.Enqueue([10, 11]);
			await Task.WhenAll(started.Task, metadataStarted.Task).WaitAsync(WaitLimit);

			var stopped = await sut.Service.StopAsync(TimeSpan.FromMilliseconds(200), WaitLimit).WaitAsync(WaitLimit);

			stopped.ShouldBeFalse();
			sut.Service.KillExternalProcessesCallCount.ShouldBe(1);
			// 停止の依頼は別のスレッドで届くため、待機を打ち切ったときには、まだ届いていないことがある。
			// 処理を止めたままにしている間に未処理がなくなるのは、処理待ちの項目が破棄されたときだけ
			SpinWait.SpinUntil(() => sut.Registrar.Worker.IsIdle && sut.Metadata.Worker.IsIdle, WaitLimit).ShouldBeTrue();
			release.Set();
		}
	}

	/// <summary>
	/// テスト対象と、実物のワーカーを使った依存オブジェクトの組です。
	/// </summary>
	private sealed class Sut : IDisposable {
		private readonly FileStatusUpdaterService _statusUpdater;
		private readonly FileChangeMonitorService _monitor;
		private readonly AppUpdateCheckScheduler _scheduler;

		/// <summary>
		/// テスト対象
		/// </summary>
		public TestableGracefulShutdownService Service {
			get;
		}

		/// <summary>
		/// ファイル登録サービス
		/// </summary>
		public FileRegistrar Registrar {
			get;
		}

		/// <summary>
		/// メタデータ更新サービス
		/// </summary>
		public MediaItemMetadataUpdaterService Metadata {
			get;
		}

		/// <summary>
		/// DB 書き込み直列化サービス
		/// </summary>
		public DatabaseWriteCoordinator Coordinator {
			get;
		} = new();

		/// <summary>
		/// PreHash ワーカーのモック
		/// </summary>
		public Mock<IBackgroundWorker> PreHashWorker {
			get;
		} = CreateWorkerMock("PreHash");

		/// <summary>
		/// FullHash ワーカーのモック
		/// </summary>
		public Mock<IBackgroundWorker> FullHashWorker {
			get;
		} = CreateWorkerMock("FullHash");

		/// <summary>
		/// サムネイルを作り直すワーカーのモック
		/// </summary>
		public Mock<IBackgroundWorker> ThumbnailRegenerationWorker {
			get;
		} = CreateWorkerMock("ThumbnailRegeneration");

		/// <summary>
		/// LAN 内 Web ビューアのサービスのモック
		/// </summary>
		public Mock<IWebViewerService> WebViewer {
			get;
		} = CreateWebViewerMock();

		/// <summary>
		/// 動画の再生をやめた位置を覚えるサービスのモック
		/// </summary>
		public Mock<IVideoResumePositionService> VideoResumePosition {
			get;
		} = new();

		/// <summary>
		/// ファイルを開いた履歴を記録するサービスのモック
		/// </summary>
		public Mock<IMediaViewHistoryService> MediaViewHistory {
			get;
		} = new();

		/// <summary>
		/// ファイルを開いた履歴を、Web ビューアが止まったあとに DB へ書き込めたかどうか
		/// </summary>
		public bool IsMediaViewHistorySaved {
			get;
			private set;
		}

		/// <summary>
		/// 動画の再生をやめた位置を DB へ書き込めたかどうか
		/// </summary>
		public bool IsVideoResumePositionSaved {
			get;
			private set;
		}

		/// <summary>
		/// テスト対象と依存オブジェクトを生成します。
		/// </summary>
		/// <param name="onRegister">ファイル登録が始まったときの処理</param>
		/// <param name="onCreateDbContext">メタデータ更新が DB を開くときの処理</param>
		public Sut(Action<string> onRegister, Func<CancellationToken, Task>? onCreateDbContext = null) {
			var config = TestConfigModelFactory.Create();
			var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
			dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
				.Returns<CancellationToken>(async ct => {
					await (onCreateDbContext?.Invoke(ct) ?? Task.CompletedTask);
					throw new InvalidOperationException("このテストでは DB を使用しない");
				});
			var unknownFactory = new Mock<IMediaItemFactory>();
			unknownFactory.Setup(x => x.MediaType).Returns(MediaType.Unknown);
			var typeService = new Mock<IMediaItemTypeService>();
			typeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
			typeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Callback(onRegister).Returns(unknownFactory.Object);
			var hashUpdater = new Mock<IFileHashUpdaterService>();
			hashUpdater.SetupGet(x => x.PreHashWorker).Returns(this.PreHashWorker.Object);
			hashUpdater.SetupGet(x => x.FullHashWorker).Returns(this.FullHashWorker.Object);
			var thumbnailRegenerationService = new Mock<IThumbnailRegenerationService>();
			thumbnailRegenerationService.SetupGet(x => x.Worker).Returns(this.ThumbnailRegenerationWorker.Object);
			var configStore = new Mock<IConfigStore>();
			configStore.SetupGet(x => x.Config).Returns(config);
			var stringProvider = new StubStringProvider();

			this.Registrar = new FileRegistrar(config, NullLogger<FileRegistrar>.Instance, typeService.Object);
			this.Metadata = new MediaItemMetadataUpdaterService(dbFactory.Object, typeService.Object, this.Coordinator);
			// 保存は、DB の書き込みがまだ受け付けられる間に呼ばれる必要がある
			this.VideoResumePosition
				.Setup(x => x.FlushAsync())
				.Returns(() => this.Coordinator.ExecuteAsync(_ => {
					this.IsVideoResumePositionSaved = true;
					return Task.CompletedTask;
				}));
			// Web ビューアが止まる直前に届いた分も含めて、書き込みを締め切る前に保存する必要がある
			var isWebViewerStopped = false;
			this.WebViewer.Setup(x => x.StopAsync()).Returns(async () => {
				await Task.Delay(TimeSpan.FromMilliseconds(50));
				isWebViewerStopped = true;
			});
			this.MediaViewHistory
				.Setup(x => x.FlushAsync())
				.Returns(() => this.Coordinator.ExecuteAsync(_ => {
					this.IsMediaViewHistorySaved = isWebViewerStopped;
					return Task.CompletedTask;
				}));
			this._statusUpdater = new FileStatusUpdaterService(dbFactory.Object, hashUpdater.Object, typeService.Object, this.Coordinator);
			this._monitor = new FileChangeMonitorService(
				dbFactory.Object,
				new FileChangeTracker(dbFactory.Object, NullLogger<FileChangeTracker>.Instance, config),
				NullLogger<FileChangeMonitorService>.Instance,
				new AppNotificationDispatcher(),
				this.Registrar,
				this.Coordinator,
				stringProvider,
				Mock.Of<IFilePathService>(),
				TestTagUsageCountUpdater.Create());
			this._scheduler = new AppUpdateCheckScheduler(
				Mock.Of<IAppUpdateService>(),
				configStore.Object,
				Mock.Of<IAppNotificationService>(),
				stringProvider,
				NullLogger<AppUpdateCheckScheduler>.Instance);
			this.Service = new TestableGracefulShutdownService(
				this._monitor,
				this._scheduler,
				this.Registrar,
				this._statusUpdater,
				hashUpdater.Object,
				this.Metadata,
				thumbnailRegenerationService.Object,
				this.Coordinator,
				this.WebViewer.Object,
				this.VideoResumePosition.Object,
				this.MediaViewHistory.Object,
				NullLogger<GracefulShutdownService>.Instance);
		}

		/// <inheritdoc />
		public void Dispose() {
			this.Service.Dispose();
			this._scheduler.Dispose();
			this._monitor.Dispose();
			this._statusUpdater.Dispose();
			this.Metadata.Dispose();
			this.Registrar.Dispose();
			this.Coordinator.Dispose();
		}

		/// <summary>
		/// すぐに停止するワーカーのモックを生成します。
		/// </summary>
		/// <param name="name">ワーカー名</param>
		/// <returns>モック</returns>
		private static Mock<IBackgroundWorker> CreateWorkerMock(string name) {
			var mock = new Mock<IBackgroundWorker>();
			mock.SetupGet(x => x.Name).Returns(name);
			mock.Setup(x => x.StopAsync()).Returns(Task.CompletedTask);
			return mock;
		}

		/// <summary>
		/// すぐに停止する Web ビューアのサービスのモックを生成します。
		/// </summary>
		/// <returns>モック</returns>
		private static Mock<IWebViewerService> CreateWebViewerMock() {
			var mock = new Mock<IWebViewerService>();
			mock.Setup(x => x.StopAsync()).Returns(Task.CompletedTask);
			return mock;
		}
	}

	/// <summary>
	/// 並列実行中の他テストが起動した ffmpeg / ffprobe を強制終了しないよう、外部プロセス終了を回数記録に差し替えたテスト用サブクラスです。
	/// </summary>
	private sealed class TestableGracefulShutdownService : GracefulShutdownService {
		private int _killExternalProcessesCallCount;

		/// <summary>
		/// <see cref="TestableGracefulShutdownService"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		public TestableGracefulShutdownService(
			FileChangeMonitorService fileChangeMonitor,
			AppUpdateCheckScheduler updateCheckScheduler,
			FileRegistrar fileRegistrar,
			FileStatusUpdaterService fileStatusUpdater,
			IFileHashUpdaterService fileHashUpdater,
			MediaItemMetadataUpdaterService metadataUpdater,
			IThumbnailRegenerationService thumbnailRegenerationService,
			IDatabaseWriteCoordinator databaseWriteCoordinator,
			IWebViewerService webViewerService,
			IVideoResumePositionService videoResumePositionService,
			IMediaViewHistoryService mediaViewHistoryService,
			ILogger<GracefulShutdownService> logger)
			: base(
				fileChangeMonitor,
				updateCheckScheduler,
				fileRegistrar,
				fileStatusUpdater,
				fileHashUpdater,
				metadataUpdater,
				thumbnailRegenerationService,
				databaseWriteCoordinator,
				webViewerService,
				videoResumePositionService,
				mediaViewHistoryService,
				logger) {
		}

		/// <summary>
		/// <see cref="KillExternalProcesses"/> が呼ばれた回数
		/// </summary>
		public int KillExternalProcessesCallCount {
			get {
				return Volatile.Read(ref this._killExternalProcessesCallCount);
			}
		}

		/// <inheritdoc />
		protected override void KillExternalProcesses() {
			Interlocked.Increment(ref this._killExternalProcessesCallCount);
		}
	}
}