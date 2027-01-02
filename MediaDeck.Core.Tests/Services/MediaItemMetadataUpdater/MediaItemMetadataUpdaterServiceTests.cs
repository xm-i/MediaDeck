using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.MetadataKeys;
using MediaDeck.Core.Services.PropertyValues;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.MediaItemMetadataUpdater;

/// <summary>
/// <see cref="MediaItemMetadataUpdaterService"/> のユニットテスト。
/// </summary>
public sealed class MediaItemMetadataUpdaterServiceTests : IDisposable {
	private readonly List<SqliteTestDbFactory> _dbFactories = [];
	private readonly List<IDisposable> _disposables = [];

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		foreach (var disposable in this._disposables) {
			disposable.Dispose();
		}
		foreach (var factory in this._dbFactories) {
			factory.Dispose();
		}
	}

	/// <summary>
	/// 指定件数のメディアアイテムを登録したテスト用データベースファクトリを生成します。
	/// </summary>
	/// <param name="count">登録するメディアアイテム数（ID は 1 から連番）</param>
	/// <returns>テスト用データベースファクトリ</returns>
	private async Task<SqliteTestDbFactory> CreateDbWithItemsAsync(int count) {
		var factory = new SqliteTestDbFactory();
		this._dbFactories.Add(factory);
		await using var db = await factory.CreateDbContextAsync();
		for (var i = 1; i <= count; i++) {
			db.MediaItems.Add(new MediaItem { MediaItemId = i, MediaType = MediaType.Image, FilePath = $"test{i}", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
		}
		await db.SaveChangesAsync();
		return factory;
	}

	/// <summary>
	/// 画像を対象とするオペレーターのモックを生成します。
	/// </summary>
	/// <returns>オペレーターのモック</returns>
	private static Mock<IMediaItemOperator> CreateOperatorMock() {
		var operatorMock = new Mock<IMediaItemOperator>();
		operatorMock.SetupGet(x => x.TargetMediaType).Returns(MediaType.Image);
		operatorMock.Setup(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
		return operatorMock;
	}

	/// <summary>
	/// テスト対象のサービスを生成します。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ</param>
	/// <param name="operatorMock">オペレーターのモック</param>
	/// <param name="coordinator">書き込み直列化サービス（省略時は実装を使用）</param>
	/// <param name="metadataKeyProvider">メタデータキー一覧プロバイダー（省略可）</param>
	/// <param name="propertyValueSuggestionProvider">プロパティ値サジェストプロバイダー（省略可）</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略可）</param>
	/// <returns>テスト対象のサービス</returns>
	private MediaItemMetadataUpdaterService CreateService(
		SqliteTestDbFactory dbFactory,
		Mock<IMediaItemOperator> operatorMock,
		IDatabaseWriteCoordinator? coordinator = null,
		IMetadataKeyProvider? metadataKeyProvider = null,
		IPropertyValueSuggestionProvider? propertyValueSuggestionProvider = null,
		CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		var typeServiceMock = new Mock<IMediaItemTypeService>();
		typeServiceMock.Setup(x => x.CreateMediaItemOperators()).Returns([operatorMock.Object]);
		typeServiceMock.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>())).Returns((IQueryable<MediaItem> q) => q);

		if (coordinator == null) {
			var realCoordinator = new DatabaseWriteCoordinator();
			this._disposables.Add(realCoordinator);
			coordinator = realCoordinator;
		}
		var service = new MediaItemMetadataUpdaterService(
			dbFactory,
			typeServiceMock.Object,
			coordinator,
			metadataKeyProvider,
			propertyValueSuggestionProvider: propertyValueSuggestionProvider,
			cloudOnlyFiles: cloudOnlyFiles);
		this._disposables.Add(service);
		return service;
	}

	/// <summary>
	/// ワーカーの未処理が無くなるまで待機します。
	/// </summary>
	/// <param name="service">対象のサービス</param>
	private static async Task WaitUntilIdleAsync(MediaItemMetadataUpdaterService service) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!service.Worker.IsIdle && DateTime.UtcNow < timeout) {
			await Task.Delay(10);
		}
		service.Worker.IsIdle.ShouldBeTrue();
	}

	/// <summary>
	/// 条件が満たされるまで待機します。
	/// </summary>
	/// <param name="condition">待機条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition() && DateTime.UtcNow < timeout) {
			await Task.Delay(10);
		}
		condition().ShouldBeTrue();
	}

	/// <summary>
	/// 全件投入で全アイテムが処理されることを検証します。
	/// </summary>
	[Fact]
	public async Task EnqueueAllAsync_ShouldUpdateAllItems() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		var operatorMock = CreateOperatorMock();
		var service = this.CreateService(dbFactory, operatorMock);

		await service.EnqueueAllAsync();
		await WaitUntilIdleAsync(service);

		operatorMock.Verify(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
		service.Worker.CompletedCount.Value.ShouldBe(2);
		service.Worker.TargetCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 指定したIDのみが更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WithIds_ShouldUpdateOnlySpecificItems() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		var operatorMock = CreateOperatorMock();
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1]);
		await WaitUntilIdleAsync(service);

		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()), Times.Once);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Never);
		service.Worker.CompletedCount.Value.ShouldBe(1);
		service.Worker.TargetCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// 全件の更新では、クラウドにしかないファイルを、ダウンロードしてよい設定の場合だけ更新することを検証します。
	/// 記録が古くても、ファイルの今の状態で判断します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い</param>
	/// <param name="expectedIds">更新するアイテムの ID</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, new[] { 1L })]
	[InlineData(CloudOnlyFileScanMode.Download, new[] { 1L, 2L, 3L })]
	public async Task EnqueueAllAsync_UpdatesCloudOnlyFilesOnlyWhenDownloadIsAllowed(CloudOnlyFileScanMode scanMode, long[] expectedIds) {
		var dbFactory = await this.CreateDbWithItemsAsync(3);
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId == 2).ExecuteUpdateAsync(x => x.SetProperty(m => m.IsCloudOnly, true));
		}
		var operatorMock = CreateOperatorMock();
		var cloudOnlyFiles = new TestCloudOnlyFiles("test2", "test3");
		var service = this.CreateService(dbFactory, operatorMock, cloudOnlyFiles: cloudOnlyFiles.CreatePolicy(TestConfigModelFactory.Create(), scanMode));

		await service.EnqueueAllAsync();
		await WaitUntilIdleAsync(service);

		operatorMock.Invocations.Where(x => x.Method.Name == nameof(IMediaItemOperator.UpdateMetadata)).Select(x => ((MediaItem)x.Arguments[0]!).MediaItemId).Order().ShouldBe(expectedIds);
		cloudOnlyFiles.Downloaded.Length.ShouldBe(expectedIds.Length - 1);
	}

	/// <summary>
	/// 選んだファイルの更新では、設定によらずダウンロードし、未読み込みのファイルはまとめて読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_DownloadsCloudOnlyFilesAndReadsUnreadFiles() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId == 2).ExecuteUpdateAsync(x => x.SetProperty(m => m.HealthStatus, FileHealthStatus.NotRead));
		}
		var operatorMock = CreateOperatorMock();
		var cloudOnlyFiles = new TestCloudOnlyFiles("test1", "test2");
		var service = this.CreateService(dbFactory, operatorMock, cloudOnlyFiles: cloudOnlyFiles.CreatePolicy(TestConfigModelFactory.Create(), CloudOnlyFileScanMode.Exclude));

		service.Enqueue([1, 2]);
		await WaitUntilIdleAsync(service);

		cloudOnlyFiles.Downloaded.ShouldBe(["test1", "test2"], ignoreOrder: true);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()), Times.Once);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Never);
		operatorMock.Verify(x => x.ReanalyzeMediaItemAsync(2, It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 抽出したメタデータが、書き込み直列化サービス経由で DB に保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_ShouldSaveChangesThroughWriteCoordinator() {
		var dbFactory = await this.CreateDbWithItemsAsync(1);
		var operatorMock = CreateOperatorMock();
		operatorMock.Setup(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()))
			.Callback((MediaItem m, CancellationToken _) => m.Description = "updated")
			.Returns(Task.CompletedTask);
		var coordinatorMock = new Mock<IDatabaseWriteCoordinator>();
		coordinatorMock
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task> operation, CancellationToken ct) => operation(ct));
		var service = this.CreateService(dbFactory, operatorMock, coordinatorMock.Object);

		service.Enqueue([1]);
		await WaitUntilIdleAsync(service);

		coordinatorMock.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Once);
		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItems.SingleAsync(x => x.MediaItemId == 1)).Description.ShouldBe("updated");
	}

	/// <summary>
	/// メタデータ更新完了後に <see cref="IMetadataKeyProvider.Invalidate"/> および <see cref="IPropertyValueSuggestionProvider.Invalidate"/> が呼ばれることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_ShouldInvalidateMetadataKeyProviderAfterSave() {
		var dbFactory = await this.CreateDbWithItemsAsync(1);
		var operatorMock = CreateOperatorMock();
		var metadataKeyProviderMock = new Mock<IMetadataKeyProvider>();
		var propertyValueSuggestionProviderMock = new Mock<IPropertyValueSuggestionProvider>();
		var service = this.CreateService(
			dbFactory,
			operatorMock,
			metadataKeyProvider: metadataKeyProviderMock.Object,
			propertyValueSuggestionProvider: propertyValueSuggestionProviderMock.Object);

		service.Enqueue([1]);
		await WaitUntilIdleAsync(service);

		metadataKeyProviderMock.Verify(x => x.Invalidate(), Times.Once);
		propertyValueSuggestionProviderMock.Verify(x => x.Invalidate(), Times.Once);
	}

	/// <summary>
	/// キャンセルで処理待ちが破棄され、件数が 0 に戻ることを検証します。
	/// </summary>
	[Fact]
	public async Task WorkerCancel_ShouldDropPendingItems() {
		var dbFactory = await this.CreateDbWithItemsAsync(10);
		var operatorMock = CreateOperatorMock();
		var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		operatorMock.Setup(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()))
			.Returns(() => {
				firstStarted.TrySetResult();
				return release.Task;
			});
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue(Enumerable.Range(1, 10).Select(x => (long)x));
		await firstStarted.Task.WaitAsync(TestTimeouts.Wait);

		service.Worker.Cancel();
		release.SetResult();
		await WaitUntilIdleAsync(service);

		operatorMock.Verify(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()), Times.Once);
		service.Worker.TargetCount.Value.ShouldBe(0);
		service.Worker.CompletedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 処理中に追加の投入があった場合に、対象件数が加算されることを検証します。
	/// </summary>
	[Fact]
	public async Task TargetCount_ShouldBeAdditive_WhenMultipleRequestsAreMade() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		var operatorMock = CreateOperatorMock();
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		operatorMock.Setup(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>())).Returns(release.Task);
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1]);
		service.Worker.TargetCount.Value.ShouldBe(1);

		service.Enqueue([2]);
		service.Worker.TargetCount.Value.ShouldBe(2);

		release.SetResult();
		await WaitUntilIdleAsync(service);

		service.Worker.CompletedCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 処理待ちの同じ ID は重複して投入されないことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_DuplicatePendingIds_AreIgnored() {
		var dbFactory = await this.CreateDbWithItemsAsync(3);
		var operatorMock = CreateOperatorMock();
		var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		operatorMock.Setup(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()))
			.Returns(() => {
				firstStarted.TrySetResult();
				return release.Task;
			});
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1]);
		await firstStarted.Task.WaitAsync(TestTimeouts.Wait);
		service.Enqueue([2, 2, 3]);
		service.Enqueue([3]);

		service.Worker.TargetCount.Value.ShouldBe(3);

		release.SetResult();
		await WaitUntilIdleAsync(service);

		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Once);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 3), It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 一部のファイルでメタデータ更新時に例外が発生しても、他のファイルが正常に処理され完了数がインクリメントされることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_ShouldContinueProcessing_WhenOneItemFails() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		var operatorMock = CreateOperatorMock();
		operatorMock.Setup(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("Corrupted file"));
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1, 2]);
		await WaitUntilAsync(() => service.Worker.CompletedCount.Value == 2);

		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()), Times.Once);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Once);
		service.Worker.TargetCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// ファイルを読み取っている間に利用者が評価を変えても、読み取り結果の保存で評価が元に戻らないことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WhenRateIsChangedWhileReading_KeepsNewRate() {
		var dbFactory = await this.CreateDbWithItemsAsync(1);
		var operatorMock = CreateOperatorMock();
		operatorMock.Setup(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()))
			.Returns<MediaItem, CancellationToken>(async (item, ct) => {
				await using var other = await dbFactory.CreateDbContextAsync(ct);
				await other.MediaItems.ExecuteUpdateAsync(x => x.SetProperty(m => m.Rate, 5), ct);
				item.Width = 640;
			});
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1]);
		await WaitUntilIdleAsync(service);

		await using var db = await dbFactory.CreateDbContextAsync();
		var saved = await db.MediaItems.SingleAsync();
		saved.Rate.ShouldBe(5);
		saved.Width.ShouldBe(640);
	}

	/// <summary>
	/// ファイルを読み取っている間に登録が削除されても、登録が復活せず、残りのファイルの処理が続くことを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WhenItemIsDeletedWhileReading_ContinuesWithoutRestoringItem() {
		var dbFactory = await this.CreateDbWithItemsAsync(2);
		var operatorMock = CreateOperatorMock();
		operatorMock.Setup(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()))
			.Returns<MediaItem, CancellationToken>(async (item, ct) => {
				await using var other = await dbFactory.CreateDbContextAsync(ct);
				await other.MediaItems.Where(x => x.MediaItemId == 1).ExecuteDeleteAsync(ct);
				item.Width = 640;
			});
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1, 2]);
		await WaitUntilIdleAsync(service);

		await using var db = await dbFactory.CreateDbContextAsync();
		var remaining = await db.MediaItems.SingleAsync();
		remaining.MediaItemId.ShouldBe(2);
		remaining.Width.ShouldBe(640);
	}

	/// <summary>
	/// 読み取りの途中でキャンセルすると、途中までの結果が保存されないことを検証します。
	/// </summary>
	[Fact]
	public async Task WorkerCancel_WhileReading_DoesNotSavePartialResult() {
		var dbFactory = await this.CreateDbWithItemsAsync(1);
		var operatorMock = CreateOperatorMock();
		var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		operatorMock.Setup(x => x.UpdateMetadata(It.IsAny<MediaItem>(), It.IsAny<CancellationToken>()))
			.Returns<MediaItem, CancellationToken>(async (item, _) => {
				item.Width = 640;
				reading.TrySetResult();
				await resume.Task;
			});
		var service = this.CreateService(dbFactory, operatorMock);

		service.Enqueue([1]);
		await reading.Task.WaitAsync(TestTimeouts.Wait);
		service.Worker.Cancel();
		resume.SetResult();
		// 処理ループが終わるまで待てば、保存されるならその時点で終わっている
		await service.Worker.StopAsync().WaitAsync(TestTimeouts.Wait);

		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItems.SingleAsync()).Width.ShouldBe(0);
	}

	/// <summary>
	/// <see cref="MediaItemMetadataUpdaterService.EnqueueAllAsync"/> が読み込みエラー状態のアイテムをスキップし、
	/// 明示的な <see cref="MediaItemMetadataUpdaterService.Enqueue"/> では処理できることを検証します。
	/// </summary>
	[Fact]
	public async Task EnqueueAllAsync_SkipsReadErrorItems_WhileExplicitEnqueueAllowsThem() {
		var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = "/img/normal.jpg",
					DirectoryPath = "/img",
					Description = "",
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.Normal
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = "/img/broken.jpg",
					DirectoryPath = "/img",
					Description = "",
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.ReadError
				});
			await db.SaveChangesAsync();
		}

		var operatorMock = CreateOperatorMock();
		var service = this.CreateService(dbFactory, operatorMock);

		await service.EnqueueAllAsync();
		await WaitUntilIdleAsync(service);

		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 1), It.IsAny<CancellationToken>()), Times.Once);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Never);

		service.Enqueue([2]);
		await WaitUntilIdleAsync(service);
		operatorMock.Verify(x => x.UpdateMetadata(It.Is<MediaItem>(m => m.MediaItemId == 2), It.IsAny<CancellationToken>()), Times.Once);
	}
}