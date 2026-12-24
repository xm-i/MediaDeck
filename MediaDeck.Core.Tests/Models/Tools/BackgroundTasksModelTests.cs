using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Tools;
using MediaDeck.Core.Services.FileStatusUpdater;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tools;

/// <summary>
/// <see cref="BackgroundTasksModel"/> の単体テスト。
/// </summary>
public sealed class BackgroundTasksModelTests : IDisposable {
	private readonly CompositeDisposable _disposables;
	private readonly BackgroundTasksModel _sut;

	/// <summary>
	/// テストインスタンスを初期化します。
	/// </summary>
	public BackgroundTasksModelTests() {
		(this._sut, _, this._disposables) = CreateSutWithMock();
	}

	/// <summary>
	/// リソースを解放します。
	/// </summary>
	public void Dispose() {
		if (this._sut.DisposeState == DisposeState.NotDisposed) {
			this._sut.Dispose();
		}
		this._disposables.Dispose();
	}

	private const int FileStatusIndex = 0;
	private const int RegisterFilesIndex = 1;
	private const int PreHashIndex = 2;
	private const int FullHashIndex = 3;
	private const int MetadataIndex = 4;
	private const int ThumbnailRegenerationIndex = 5;

	/// <summary>
	/// テスト対象と、検証に使うモック・ワーカーの組です。
	/// </summary>
	private sealed record SutContext(
		BackgroundTasksModel Sut,
		Mock<IFileHashUpdaterService> HashService,
		Mock<IBackgroundWorker> PreHashWorker,
		Mock<IBackgroundWorker> FullHashWorker,
		FileRegistrar FileRegistrar,
		FileStatusUpdaterService FileStatusUpdater,
		MediaItemMetadataUpdaterService MetadataUpdater,
		Mock<IBackgroundWorker> ThumbnailRegenerationWorker,
		CompositeDisposable Disposables);

	private static (BackgroundTasksModel Sut, Mock<IFileHashUpdaterService> HashService, CompositeDisposable Disposables) CreateSutWithMock() {
		var context = CreateSutContext();
		return (context.Sut, context.HashService, context.Disposables);
	}

	/// <summary>
	/// テスト対象を生成します。PreHash / FullHash ワーカーはモック、ファイル登録は実際の <see cref="FileRegistrar"/> を使用します。
	/// </summary>
	/// <returns>テスト対象と検証用オブジェクト</returns>
	private static SutContext CreateSutContext() {
		var disposables = new CompositeDisposable();
		var dbFactory = new Mock<Microsoft.EntityFrameworkCore.IDbContextFactory<MediaDeck.Composition.Database.MediaDeckDbContext>>();
		var preHashWorker = CreateWorkerMock(disposables);
		var fullHashWorker = CreateWorkerMock(disposables);
		var hashService = new Mock<IFileHashUpdaterService>();
		hashService.Setup(x => x.PreHashWorker).Returns(preHashWorker.Object);
		hashService.Setup(x => x.FullHashWorker).Returns(fullHashWorker.Object);

		var mediaItemTypeService = new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		var dbWriteCoord = new Mock<IDatabaseWriteCoordinator>();
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString("BackgroundTask_UpdateFileStatus")).Returns("Update file status");
		stringProvider.Setup(x => x.GetString("BackgroundTask_RegisterFiles")).Returns("Register files");
		stringProvider.Setup(x => x.GetString("BackgroundTask_UpdateFileHash")).Returns("Update file hash");
		stringProvider.Setup(x => x.GetString("BackgroundTask_UpdateFullHash")).Returns("Update full hash");
		stringProvider.Setup(x => x.GetString("BackgroundTask_UpdateMetadata")).Returns("Update metadata");
		stringProvider.Setup(x => x.GetString("BackgroundTask_RegenerateThumbnails")).Returns("Regenerate thumbnails");

		var fileStatusUpdater = new FileStatusUpdaterService(dbFactory.Object, hashService.Object, mediaItemTypeService.Object, dbWriteCoord.Object).AddTo(disposables);
		var metadataUpdater = new MediaItemMetadataUpdaterService(dbFactory.Object, mediaItemTypeService.Object, dbWriteCoord.Object).AddTo(disposables);
		var fileRegistrar = new FileRegistrar(
			TestConfigModelFactory.Create(),
			new Mock<ILogger<FileRegistrar>>().Object,
			mediaItemTypeService.Object).AddTo(disposables);

		var thumbnailRegenerationWorker = CreateWorkerMock(disposables);
		var thumbnailRegenerationService = new Mock<IThumbnailRegenerationService>();
		thumbnailRegenerationService.Setup(x => x.Worker).Returns(thumbnailRegenerationWorker.Object);
		thumbnailRegenerationService.Setup(x => x.CurrentBatch).Returns(new ReactiveProperty<ThumbnailRegenerationBatch?>().AddTo(disposables));

		var sut = new BackgroundTasksModel(fileStatusUpdater, hashService.Object, metadataUpdater, fileRegistrar, thumbnailRegenerationService.Object, stringProvider.Object);
		return new SutContext(sut, hashService, preHashWorker, fullHashWorker, fileRegistrar, fileStatusUpdater, metadataUpdater, thumbnailRegenerationWorker, disposables);
	}

	/// <summary>
	/// 件数プロパティを持つ <see cref="IBackgroundWorker"/> のモックを生成します。
	/// </summary>
	/// <param name="disposables">件数プロパティの破棄先</param>
	/// <returns>ワーカーのモック</returns>
	private static Mock<IBackgroundWorker> CreateWorkerMock(CompositeDisposable disposables) {
		var worker = new Mock<IBackgroundWorker>();
		worker.Setup(x => x.CompletedCount).Returns(new ReactiveProperty<long>().AddTo(disposables));
		worker.Setup(x => x.TargetCount).Returns(new ReactiveProperty<long>().AddTo(disposables));
		return worker;
	}

	[Fact]
	public void TaskItems_HasSixItems() {
		this._sut.TaskItems.Count.ShouldBe(6);
	}

	[Fact]
	public void TaskItems_FirstIsUpdateFileStatus() {
		this._sut.TaskItems[FileStatusIndex].DisplayName.ShouldBe("Update file status");
	}

	/// <summary>
	/// 2 番目がファイル登録で、件数がファイル登録ワーカーと連動し、再実行処理を持たないことを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_SecondIsRegisterFiles_BoundToRegistrarWorkerWithoutReRun() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			var item = context.Sut.TaskItems[RegisterFilesIndex];
			item.DisplayName.ShouldBe("Register files");
			item.TargetCount.ShouldBeSameAs(context.FileRegistrar.Worker.TargetCount);
			item.CompletedCount.ShouldBeSameAs(context.FileRegistrar.Worker.CompletedCount);
			item.ReRun.ShouldBeNull();
			item.Cancel.ShouldNotBeNull();
		}
	}

	/// <summary>
	/// ファイル登録タスクのキャンセルで、ファイル登録ワーカーの件数が 0 に戻ることを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_RegisterFilesCancel_ResetsRegistrarWorkerCounts() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			context.FileRegistrar.Worker.TargetCount.Value = 3;
			context.FileRegistrar.Worker.CompletedCount.Value = 1;

			context.Sut.TaskItems[RegisterFilesIndex].Cancel!();

			context.FileRegistrar.Worker.TargetCount.Value.ShouldBe(0);
			context.FileRegistrar.Worker.CompletedCount.Value.ShouldBe(0);
		}
	}

	[Fact]
	public void TaskItems_ThirdIsUpdateFileHash() {
		this._sut.TaskItems[PreHashIndex].DisplayName.ShouldBe("Update file hash");
	}

	[Fact]
	public void TaskItems_FourthIsUpdateFullHash() {
		this._sut.TaskItems[FullHashIndex].DisplayName.ShouldBe("Update full hash");
	}

	[Fact]
	public void TaskItems_FifthIsUpdateMetadata() {
		this._sut.TaskItems[MetadataIndex].DisplayName.ShouldBe("Update metadata");
	}

	/// <summary>
	/// 6 番目がサムネイルの再生成で、件数とキャンセルがワーカーと連動し、再実行処理を持たないことを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_SixthIsRegenerateThumbnails_BoundToWorkerWithoutReRun() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			var item = context.Sut.TaskItems[ThumbnailRegenerationIndex];
			item.DisplayName.ShouldBe("Regenerate thumbnails");
			item.TargetCount.ShouldBeSameAs(context.ThumbnailRegenerationWorker.Object.TargetCount);
			item.CompletedCount.ShouldBeSameAs(context.ThumbnailRegenerationWorker.Object.CompletedCount);
			item.ReRun.ShouldBeNull();

			item.Cancel!();

			context.ThumbnailRegenerationWorker.Verify(x => x.Cancel(), Times.Once);
		}
	}

	/// <summary>
	/// PreHash / FullHash の項目の件数が、それぞれのワーカーの件数と連動することを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_HashItems_AreBoundToHashWorkers() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			context.Sut.TaskItems[PreHashIndex].TargetCount.ShouldBeSameAs(context.PreHashWorker.Object.TargetCount);
			context.Sut.TaskItems[PreHashIndex].CompletedCount.ShouldBeSameAs(context.PreHashWorker.Object.CompletedCount);
			context.Sut.TaskItems[FullHashIndex].TargetCount.ShouldBeSameAs(context.FullHashWorker.Object.TargetCount);
			context.Sut.TaskItems[FullHashIndex].CompletedCount.ShouldBeSameAs(context.FullHashWorker.Object.CompletedCount);
		}
	}

	/// <summary>
	/// PreHash / FullHash の項目のキャンセルで、それぞれのワーカーの <see cref="IBackgroundWorker.Cancel"/> が呼ばれることを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_HashItemsCancel_CallsWorkerCancel() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			context.Sut.TaskItems[PreHashIndex].Cancel!();
			context.PreHashWorker.Verify(x => x.Cancel(), Times.Once);
			context.FullHashWorker.Verify(x => x.Cancel(), Times.Never);

			context.Sut.TaskItems[FullHashIndex].Cancel!();
			context.FullHashWorker.Verify(x => x.Cancel(), Times.Once);
		}
	}

	[Fact]
	public void Actions_IsNotNull() {
		this._sut.Actions.ShouldNotBeNull();
	}

	[Fact]
	public void Dispose_DoesNotThrow() {
		Should.NotThrow(() => this._sut.Dispose());
	}

	/// <summary>
	/// ハッシュ更新タスクの ReRun 実行時に <see cref="IFileHashUpdaterService.EnqueueAllHashUpdatesAsync(CancellationToken)"/> が
	/// <see cref="CancellationToken.None"/> で呼び出されることを検証します。
	/// </summary>
	[Fact]
	public async Task TaskItems_UpdateFileHashReRun_ShouldCallEnqueueAllHashUpdatesAsync() {
		var (sut, hashService, disposables) = CreateSutWithMock();
		using (disposables)
		using (sut) {
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			hashService
				.Setup(x => x.EnqueueAllHashUpdatesAsync(CancellationToken.None))
				.Returns(() => {
					tcs.TrySetResult();
					return Task.CompletedTask;
				});

			sut.TaskItems[PreHashIndex].ReRun!();
			await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

			tcs.Task.IsCompletedSuccessfully.ShouldBeTrue();
			hashService.Verify(x => x.EnqueueAllHashUpdatesAsync(CancellationToken.None), Times.Once);
		}
	}

	/// <summary>
	/// フルハッシュ更新タスクの ReRun 実行時に <see cref="IFileHashUpdaterService.CheckAndEnqueueFullHashUpdatesAsync(CancellationToken)"/> が
	/// <see cref="CancellationToken.None"/> で呼び出されることを検証します。
	/// </summary>
	[Fact]
	public async Task TaskItems_UpdateFullHashReRun_ShouldCallCheckAndEnqueueFullHashUpdatesAsync() {
		var (sut, hashService, disposables) = CreateSutWithMock();
		using (disposables)
		using (sut) {
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			hashService
				.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(CancellationToken.None))
				.Returns(() => {
					tcs.TrySetResult();
					return Task.CompletedTask;
				});

			sut.TaskItems[FullHashIndex].ReRun!();
			await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

			tcs.Task.IsCompletedSuccessfully.ShouldBeTrue();
			hashService.Verify(x => x.CheckAndEnqueueFullHashUpdatesAsync(CancellationToken.None), Times.Once);
		}
	}

	/// <summary>
	/// ファイル状態更新とメタデータ更新の項目の件数が、それぞれのサービス・ワーカーの件数と連動することを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_FileStatusAndMetadata_AreBoundToTheirWorkers() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			context.Sut.TaskItems[FileStatusIndex].TargetCount.ShouldBeSameAs(context.FileStatusUpdater.TargetCount);
			context.Sut.TaskItems[FileStatusIndex].CompletedCount.ShouldBeSameAs(context.FileStatusUpdater.CompletedCount);
			context.Sut.TaskItems[MetadataIndex].TargetCount.ShouldBeSameAs(context.MetadataUpdater.Worker.TargetCount);
			context.Sut.TaskItems[MetadataIndex].CompletedCount.ShouldBeSameAs(context.MetadataUpdater.Worker.CompletedCount);
			context.Sut.TaskItems[FileStatusIndex].ReRun.ShouldNotBeNull();
			context.Sut.TaskItems[MetadataIndex].ReRun.ShouldNotBeNull();
		}
	}

	/// <summary>
	/// ファイル状態更新のキャンセルで、ファイル単位の件数表示が 0 に戻ることを確認します。
	/// </summary>
	[Fact]
	public void TaskItems_FileStatusCancel_ResetsCounts() {
		var context = CreateSutContext();
		using (context.Disposables)
		using (context.Sut) {
			context.FileStatusUpdater.TargetCount.Value = 10;
			context.FileStatusUpdater.CompletedCount.Value = 3;

			context.Sut.TaskItems[FileStatusIndex].Cancel!();

			context.FileStatusUpdater.TargetCount.Value.ShouldBe(0);
			context.FileStatusUpdater.CompletedCount.Value.ShouldBe(0);
		}
	}
}