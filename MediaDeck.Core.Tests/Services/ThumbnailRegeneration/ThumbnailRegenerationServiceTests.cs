using System.Runtime.CompilerServices;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.ThumbnailRegeneration;

/// <summary>
/// <see cref="ThumbnailRegenerationService"/> と <see cref="ThumbnailRegenerationBatch"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class ThumbnailRegenerationServiceTests : IDisposable {
	private readonly ThumbnailRegenerationTestHost _host = new();

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._host.Dispose();
	}

	/// <summary>
	/// 投入順（フォルダグループは最後）に、対象ごとの設定値で処理し、件数を成功として通知することを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_ProcessesInOrderWithFolderGroupLastAndNotifiesResult() {
		var settings = new ThumbnailRegenerationSettings();
		using var batch = new ThumbnailRegenerationBatch([
			this.CreateItem("folder", MediaType.FolderGroup),
			this.CreateItem("a.jpg", MediaType.Image, settings),
			this.CreateItem("b.mp4", MediaType.Video)
		], false);
		var notification = this._host.NextNotificationAsync();

		var progress = await this.RunAsync(batch);

		this._host.Calls.Select(x => x.FilePath).ShouldBe(["a.jpg", "b.mp4", "folder"]);
		this._host.Calls.Select(x => x.Settings).ShouldBe([settings, null, null]);
		progress.Select(x => (x.Item, x.Status)).ShouldBe(batch.Items.SelectMany(x => new[] {
			(x, ThumbnailRegenerationStatus.Processing),
			(x, ThumbnailRegenerationStatus.Succeeded)
		}));
		batch.IsCanceled.ShouldBeFalse();
		this._host.Service.HasActiveBatch.ShouldBeFalse();
		var result = await notification;
		result.Severity.ShouldBe(NotificationSeverity.Success);
		result.Title.ShouldBe("BulkThumbnailRegeneration_Notify_CompletedTitle");
		result.Message.ShouldBe("BulkThumbnailRegeneration_Notify_ResultFormat(3,0,0)");
	}

	/// <summary>
	/// 作り直したサムネイルの情報が、進み具合と表示中のモデルへの通知の両方で渡されることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_PublishesRegeneratedThumbnail() {
		this._host.OnRegenerate = (model, _) => {
			model.ThumbnailFilePath = "new.jpg";
			model.ThumbnailSize = 240;
			return Task.FromResult(true);
		};
		var item = this.CreateItem("a.jpg", MediaType.Image);
		var published = new List<MediaItemThumbnail>();
		using var subscription = FileNotifications.ThumbnailRegenerated
			.Where(x => x.MediaItemId == item.Target.MediaItemId)
			.Subscribe(published.Add);
		using var batch = new ThumbnailRegenerationBatch([item], false);

		var progress = await this.RunAsync(batch);

		progress.Last().ThumbnailFilePath.ShouldBe("new.jpg");
		var thumbnail = published.ShouldHaveSingleItem();
		thumbnail.FilePath.ShouldBe("new.jpg");
		thumbnail.Size.ShouldBe(240);
	}

	/// <summary>
	/// 処理のない種別・削除済み・同じ方法で作り直せないアイテムをスキップし、読み込みエラーのアイテムは指定時だけ処理することを検証します。
	/// </summary>
	/// <param name="includeReadErrorItems">読み込みエラー状態のアイテムも対象に含めるかどうか。</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Enqueue_SkipsItemsThatCannotBeRegenerated(bool includeReadErrorItems) {
		this._host.OnRegenerate = (model, _) => Task.FromResult(model.FilePath != "external.pdf");
		using var batch = new ThumbnailRegenerationBatch([
			this.CreateItem("unknown.bin", MediaType.Unknown),
			new ThumbnailRegenerationItem(new ThumbnailRegenerationTarget(-1, MediaType.Image, "deleted.jpg"), null),
			this.CreateItem("external.pdf", MediaType.Pdf),
			this.CreateItem("broken.jpg", MediaType.Image, healthStatus: FileHealthStatus.ReadError)
		], includeReadErrorItems);

		await this.RunAsync(batch);

		this._host.Calls.Select(x => x.FilePath).ShouldBe(includeReadErrorItems ? ["external.pdf", "broken.jpg"] : ["external.pdf"]);
		batch.SucceededCount.ShouldBe(includeReadErrorItems ? 1 : 0);
		batch.SkippedCount.ShouldBe(includeReadErrorItems ? 3 : 4);
		batch.FailedCount.ShouldBe(0);
		batch.IsCanceled.ShouldBeFalse();
	}

	/// <summary>
	/// クラウドにしかないファイルは、ダウンロードしてよい設定の場合だけ作り直し、それ以外はスキップすることを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="canDownload">ダウンロードして作り直すかどうか。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false)]
	[InlineData(CloudOnlyFileScanMode.Download, true)]
	public async Task Enqueue_RegeneratesCloudOnlyFilesOnlyWhenDownloadIsAllowed(CloudOnlyFileScanMode scanMode, bool canDownload) {
		var cloudOnlyFiles = new TestCloudOnlyFiles("cloud.jpg");
		using var host = new ThumbnailRegenerationTestHost(cloudOnlyFiles.CreatePolicy(TestConfigModelFactory.Create(), scanMode));
		using var batch = new ThumbnailRegenerationBatch([
			.. ((string[])["cloud.jpg", "local.jpg"]).Select(x => new ThumbnailRegenerationItem(new ThumbnailRegenerationTarget(host.AddMediaItem(x, MediaType.Image), MediaType.Image, x), null))
		], false);
		var progress = batch.Progress.ToArrayAsync();

		host.Service.Enqueue(batch);
		await progress.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);

		host.Calls.Select(x => x.FilePath).ShouldBe(canDownload ? ["cloud.jpg", "local.jpg"] : ["local.jpg"]);
		cloudOnlyFiles.Downloaded.ShouldBe(canDownload ? ["cloud.jpg"] : []);
		(batch.SucceededCount, batch.SkippedCount, batch.FailedCount).ShouldBe(canDownload ? (2, 0, 0) : (1, 1, 0));
	}

	/// <summary>
	/// 1 件が失敗しても残りを続け、失敗を含む結果として知らせることを検証します。
	/// </summary>
	[Fact]
	public async Task Enqueue_WhenItemFails_ContinuesAndNotifiesWarning() {
		var error = new InvalidOperationException("decode error");
		this._host.OnRegenerate = (model, _) => model.FilePath == "bad.jpg" ? Task.FromException<bool>(error) : Task.FromResult(true);
		using var batch = new ThumbnailRegenerationBatch([this.CreateItem("bad.jpg", MediaType.Image), this.CreateItem("ok.jpg", MediaType.Image)], false);
		var notification = this._host.NextNotificationAsync();

		var progress = await this.RunAsync(batch);

		progress.Single(x => x.Status == ThumbnailRegenerationStatus.Failed).Exception.ShouldBeSameAs(error);
		batch.SucceededCount.ShouldBe(1);
		batch.FailedCount.ShouldBe(1);
		var result = await notification;
		result.Severity.ShouldBe(NotificationSeverity.Warning);
		result.Title.ShouldBe("BulkThumbnailRegeneration_Notify_CompletedWithErrorsTitle");
		result.Message.ShouldBe("BulkThumbnailRegeneration_Notify_ResultFormat(1,0,1)");
	}

	/// <summary>
	/// 処理中にキャンセルすると、生成処理にキャンセルが伝わって残りを処理せずに終わり、
	/// 生成処理がキャンセル以外の例外を投げても失敗には数えず、結果も通知しないことを検証します。
	/// </summary>
	/// <param name="throwsOtherException">キャンセル時に、キャンセル以外の例外を投げるかどうか。</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task Cancel_WhileProcessing_StopsWithoutFailureOrNotification(bool throwsOtherException) {
		var started = this.BlockUntilCanceled("a.mp4", throwsOtherException);
		using var batch = new ThumbnailRegenerationBatch([this.CreateItem("a.mp4", MediaType.Video), this.CreateItem("b.mp4", MediaType.Video)], false);

		var run = this.RunAsync(batch);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		this._host.Service.Worker.TargetCount.Value.ShouldBe(2);
		this._host.Service.Cancel(batch);
		var progress = await run;

		progress.Select(x => x.Status).ShouldBe([ThumbnailRegenerationStatus.Processing]);
		// 中断した対象は、開き直したときに未処理として表示する
		batch.Items.ShouldAllBe(x => x.LatestProgress == null);
		batch.IsCanceled.ShouldBeTrue();
		batch.FailedCount.ShouldBe(0);
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["a.mp4"]);
		this._host.Notifications.ShouldBeEmpty();
		// ステータスバーの件数も待機中に戻る
		this._host.Service.Worker.TargetCount.Value.ShouldBe(0);
		this._host.Service.HasActiveBatch.ShouldBeFalse();
	}

	/// <summary>
	/// 順番待ちのまとまりをキャンセルするとすぐに終わり、処理中のまとまりは最後まで続くことを検証します。
	/// </summary>
	[Fact]
	public async Task Cancel_WaitingBatch_CompletesImmediatelyAndKeepsRunningBatch() {
		var (started, release) = this.BlockUntilReleased("first.jpg");
		using var running = new ThumbnailRegenerationBatch([this.CreateItem("first.jpg", MediaType.Image), this.CreateItem("second.jpg", MediaType.Image)], false);
		using var waiting = new ThumbnailRegenerationBatch([this.CreateItem("waiting.jpg", MediaType.Image)], false);

		var runningTask = this.RunAsync(running);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		var waitingTask = this.RunAsync(waiting);
		this._host.Service.Cancel(waiting);

		(await waitingTask).ShouldBeEmpty();
		waiting.IsCanceled.ShouldBeTrue();
		this._host.Service.HasActiveBatch.ShouldBeTrue();

		release.SetResult();
		await runningTask;
		running.SucceededCount.ShouldBe(2);
		running.IsCanceled.ShouldBeFalse();
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.jpg", "second.jpg"]);
	}

	/// <summary>
	/// 処理中のまとまりをキャンセルしても、順番待ちの別のまとまりは続けて処理されることを検証します。
	/// </summary>
	[Fact]
	public async Task Cancel_RunningBatch_ContinuesWithWaitingBatch() {
		var started = this.BlockUntilCanceled("first.mp4");
		using var running = new ThumbnailRegenerationBatch([this.CreateItem("first.mp4", MediaType.Video), this.CreateItem("second.mp4", MediaType.Video)], false);
		using var waiting = new ThumbnailRegenerationBatch([this.CreateItem("waiting.jpg", MediaType.Image)], false);

		var runningTask = this.RunAsync(running);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		var waitingTask = this.RunAsync(waiting);
		this._host.Service.Cancel(running);
		await Task.WhenAll(runningTask, waitingTask);

		running.IsCanceled.ShouldBeTrue();
		waiting.IsCanceled.ShouldBeFalse();
		waiting.SucceededCount.ShouldBe(1);
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.mp4", "waiting.jpg"]);
	}

	/// <summary>
	/// ステータスバーのキャンセル（ワーカー全体のキャンセル）で、処理中と順番待ちのまとまりがすべて終わることを検証します。
	/// </summary>
	[Fact]
	public async Task WorkerCancel_CancelsAllBatches() {
		var started = this.BlockUntilCanceled("first.mp4");
		using var running = new ThumbnailRegenerationBatch([this.CreateItem("first.mp4", MediaType.Video)], false);
		using var waiting = new ThumbnailRegenerationBatch([this.CreateItem("waiting.jpg", MediaType.Image)], false);

		var runningTask = this.RunAsync(running);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		var waitingTask = this.RunAsync(waiting);
		this._host.Service.Worker.Cancel();
		await Task.WhenAll(runningTask, waitingTask);

		running.IsCanceled.ShouldBeTrue();
		waiting.IsCanceled.ShouldBeTrue();
		this._host.Service.HasActiveBatch.ShouldBeFalse();
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.mp4"]);
		this._host.Notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// アプリの終了でワーカーが止まると処理中のまとまりを中断し、以後に投入したまとまりもキャンセルとして終わることを検証します。
	/// </summary>
	[Fact]
	public async Task StopAsync_CancelsRunningBatchAndRejectsNewBatch() {
		var started = this.BlockUntilCanceled("first.mp4");
		using var running = new ThumbnailRegenerationBatch([this.CreateItem("first.mp4", MediaType.Video), this.CreateItem("second.mp4", MediaType.Video)], false);
		var runningTask = this.RunAsync(running);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);

		await this._host.Service.Worker.StopAsync().WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		await runningTask;
		using var late = new ThumbnailRegenerationBatch([this.CreateItem("late.jpg", MediaType.Image)], false);
		(await this.RunAsync(late)).ShouldBeEmpty();

		running.IsCanceled.ShouldBeTrue();
		late.IsCanceled.ShouldBeTrue();
		this._host.Service.HasActiveBatch.ShouldBeFalse();
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.mp4"]);
		this._host.Notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 終わったまとまりをキャンセルしても、ほかに影響せず例外にもならないことを検証します。
	/// </summary>
	[Fact]
	public async Task Cancel_CompletedBatch_DoesNothing() {
		using var batch = new ThumbnailRegenerationBatch([this.CreateItem("a.jpg", MediaType.Image)], false);
		await this.RunAsync(batch);

		Should.NotThrow(() => this._host.Service.Cancel(batch));

		batch.IsCanceled.ShouldBeFalse();
		batch.SucceededCount.ShouldBe(1);
	}

	/// <summary>
	/// 画面で開くまとまりが、処理中のもの、次のもの、最後に終わったものの順に変わることを検証します。
	/// </summary>
	[Fact]
	public async Task CurrentBatch_FollowsRunningBatchAndKeepsLastFinishedBatch() {
		this._host.Service.CurrentBatch.CurrentValue.ShouldBeNull();
		var (started, release) = this.BlockUntilReleased("first.jpg");
		using var first = new ThumbnailRegenerationBatch([this.CreateItem("first.jpg", MediaType.Image)], false);
		using var second = new ThumbnailRegenerationBatch([this.CreateItem("second.jpg", MediaType.Image)], false);
		var changes = new List<ThumbnailRegenerationBatch?>();
		using var subscription = this._host.Service.CurrentBatch.Subscribe(changes.Add);

		var firstTask = this.RunAsync(first);
		await started.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
		var secondTask = this.RunAsync(second);
		this._host.Service.CurrentBatch.CurrentValue.ShouldBeSameAs(first);
		release.SetResult();
		await Task.WhenAll(firstTask, secondTask);

		changes.ShouldBe([null, first, second]);
		this._host.Service.HasActiveBatch.ShouldBeFalse();
	}

	/// <summary>
	/// 終わったまとまりからも対象ごとの結果を読み取れ、進み具合を購読するとすぐに完了することを検証します。
	/// </summary>
	[Fact]
	public async Task FinishedBatch_KeepsResultsAndCompletesNewSubscription() {
		var error = new InvalidOperationException("decode error");
		this._host.OnRegenerate = (model, _) => {
			model.ThumbnailFilePath = "new.jpg";
			return model.FilePath == "bad.jpg" ? Task.FromException<bool>(error) : Task.FromResult(true);
		};
		using var batch = new ThumbnailRegenerationBatch([this.CreateItem("bad.jpg", MediaType.Image), this.CreateItem("ok.jpg", MediaType.Image)], false);
		await this.RunAsync(batch);

		batch.Items.Select(x => x.LatestProgress).ShouldBe([
			new ThumbnailRegenerationProgress(batch.Items[0], ThumbnailRegenerationStatus.Failed, Exception: error),
			new ThumbnailRegenerationProgress(batch.Items[1], ThumbnailRegenerationStatus.Succeeded, "new.jpg")
		]);
		(await batch.Progress.ToArrayAsync().WaitAsync(ThumbnailRegenerationTestHost.WaitLimit)).ShouldBeEmpty();
	}

	/// <summary>
	/// 終わったまとまりをサービスが残していても、進み具合を表示していた画面はメモリに残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task FinishedBatch_DoesNotKeepSubscriberAlive() {
		var batch = new ThumbnailRegenerationBatch([this.CreateItem("a.jpg", MediaType.Image)], false);
		var subscriber = SubscribeWithNewObject(batch);

		await this.RunAsync(batch);

		// 処理したスレッドのスタックに参照が残っていることがあるため、解放されるまで待つ
		var deadline = DateTime.UtcNow + ThumbnailRegenerationTestHost.WaitLimit;
		while (subscriber.IsAlive && DateTime.UtcNow < deadline) {
			GC.Collect();
			GC.WaitForPendingFinalizers();
			await Task.Delay(20);
		}
		subscriber.IsAlive.ShouldBeFalse();
		this._host.Service.CurrentBatch.CurrentValue.ShouldBeSameAs(batch);
	}

	/// <summary>
	/// 対象が 0 件のまとまりは作れないことを検証します。
	/// </summary>
	[Fact]
	public void Batch_WithoutItems_Throws() {
		Should.Throw<ArgumentOutOfRangeException>(() => new ThumbnailRegenerationBatch([], false));
	}

	/// <summary>
	/// DB に登録したアイテムを、作り直す対象にします。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <param name="settings">設定値。今と同じ方法で作り直す場合は <see langword="null"/>。</param>
	/// <param name="healthStatus">読み込みの状態。</param>
	/// <returns>対象。</returns>
	private ThumbnailRegenerationItem CreateItem(string filePath, MediaType mediaType, ThumbnailRegenerationSettings? settings = null, FileHealthStatus healthStatus = FileHealthStatus.Normal) {
		return new ThumbnailRegenerationItem(new ThumbnailRegenerationTarget(this._host.AddMediaItem(filePath, mediaType, healthStatus), mediaType, filePath), settings);
	}

	/// <summary>
	/// 新しいオブジェクトから進み具合を購読します。呼び出し元のスタックに参照が残らないよう、別のメソッドにしています。
	/// </summary>
	/// <param name="batch">購読するまとまり。</param>
	/// <returns>購読したオブジェクトへの弱い参照。</returns>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference SubscribeWithNewObject(ThumbnailRegenerationBatch batch) {
		var received = new List<ThumbnailRegenerationProgress>();
		batch.Progress.Subscribe(received.Add);
		return new WeakReference(received);
	}

	/// <summary>
	/// まとまりを投入し、終わるまでに受け取った進み具合を返します。
	/// </summary>
	/// <param name="batch">投入するまとまり。</param>
	/// <returns>受け取った進み具合（受け取った順）。</returns>
	private Task<ThumbnailRegenerationProgress[]> RunAsync(ThumbnailRegenerationBatch batch) {
		var result = batch.Progress.ToArrayAsync();
		this._host.Service.Enqueue(batch);
		return result.WaitAsync(ThumbnailRegenerationTestHost.WaitLimit);
	}

	/// <summary>
	/// 指定したファイルの作り直しを、キャンセルされるまで終わらないようにします。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="throwsOtherException">キャンセル時に、キャンセル以外の例外を投げるかどうか。</param>
	/// <returns>作り直しが始まると完了するタスク。</returns>
	private Task BlockUntilCanceled(string filePath, bool throwsOtherException = false) {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this._host.OnRegenerate = async (model, ct) => {
			if (model.FilePath == filePath) {
				started.TrySetResult();
				try {
					await Task.Delay(Timeout.InfiniteTimeSpan, ct);
				} catch (OperationCanceledException) when (throwsOtherException) {
					throw new InvalidOperationException("ffmpeg exited");
				}
			}
			return true;
		};
		return started.Task;
	}

	/// <summary>
	/// 指定したファイルの作り直しを、合図するまで終わらないようにします。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <returns>作り直しが始まると完了するタスクと、終わらせる合図。</returns>
	private (Task Started, TaskCompletionSource Release) BlockUntilReleased(string filePath) {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this._host.OnRegenerate = async (model, _) => {
			if (model.FilePath == filePath) {
				started.TrySetResult();
				await release.Task;
			}
			return true;
		};
		return (started.Task, release);
	}
}