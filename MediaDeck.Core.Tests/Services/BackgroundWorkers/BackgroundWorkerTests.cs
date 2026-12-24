using System.Collections.Concurrent;
using System.Diagnostics;

using MediaDeck.Core.Services.BackgroundWorkers;

using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

namespace MediaDeck.Core.Tests.Services.BackgroundWorkers;

/// <summary>
/// <see cref="BackgroundWorker{TItem}"/> の単体テスト。
/// </summary>
public sealed class BackgroundWorkerTests {
	private readonly Mock<ILogger> _loggerMock = new();

	/// <summary>
	/// 投入した項目が投入順にすべて処理され、件数が更新されることを確認する。
	/// </summary>
	[Fact]
	public async Task EnqueueRange_ProcessesAllItemsInOrder() {
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => {
			processed.Enqueue(item);
			return Task.CompletedTask;
		});

		worker.EnqueueRange(Enumerable.Range(1, 100)).ShouldBe(100);
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ShouldBe(Enumerable.Range(1, 100));
		worker.TargetCount.Value.ShouldBe(100);
		worker.CompletedCount.Value.ShouldBe(100);
	}

	/// <summary>
	/// 処理完了直後に短い間隔で投入された項目も取りこぼさずに処理されることを確認する
	/// （旧実装の ThrottleFirst による起動漏れの回帰テスト）。
	/// </summary>
	[Fact]
	public async Task Enqueue_RightAfterDrain_IsNotMissed() {
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => {
			processed.Enqueue(item);
			return Task.CompletedTask;
		});

		for (var i = 0; i < 50; i++) {
			worker.Enqueue(i);
			await WaitUntilAsync(() => worker.IsIdle);
		}

		processed.Count.ShouldBe(50);
	}

	/// <summary>
	/// 重複排除が有効な場合、処理待ちの同一項目は 1 件にまとめられることを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_DuplicatePendingItem_IsIgnored() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			await gate.Task;
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true });

		// 1 はゲート待ちで処理が止まり、2 は処理待ちに残る
		worker.Enqueue(1).ShouldBeTrue();
		worker.Enqueue(2).ShouldBeTrue();
		worker.Enqueue(2).ShouldBeFalse();

		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ToArray().ShouldBe([1, 2]);
		worker.TargetCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 重複排除が有効でも、処理中（取り出し済み）の項目と同じ項目は再投入として受け付けることを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_SameAsProcessingItem_IsAccepted() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			started.TrySetResult();
			await gate.Task;
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true });

		worker.Enqueue(1).ShouldBeTrue();
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.Enqueue(1).ShouldBeTrue();

		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ToArray().ShouldBe([1, 1]);
	}

	/// <summary>
	/// 処理中に例外が発生してもエラーログを出力して次の項目へ進むことを確認する。
	/// </summary>
	[Fact]
	public async Task ProcessAsync_WhenThrows_LogsErrorAndContinues() {
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => {
			if (item == 2) {
				throw new InvalidOperationException("test");
			}
			processed.Enqueue(item);
			return Task.CompletedTask;
		});

		worker.EnqueueRange([1, 2, 3]);
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ToArray().ShouldBe([1, 3]);
		worker.CompletedCount.Value.ShouldBe(3);
		this._loggerMock.Verify(
			x => x.Log(
				LogLevel.Error,
				It.IsAny<EventId>(),
				It.Is<It.IsAnyType>((v, t) => true),
				It.IsAny<InvalidOperationException>(),
				It.Is<Func<It.IsAnyType, Exception?, string>>((v, t) => true)),
			Times.Once);
	}

	/// <summary>
	/// OnItemFinished が成功・失敗のいずれでも 1 回ずつ呼ばれることを確認する。
	/// </summary>
	[Fact]
	public async Task OnItemFinished_IsCalledForEachItem() {
		var finished = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => {
			if (item == 2) {
				throw new InvalidOperationException("test");
			}
			return Task.CompletedTask;
		}, new BackgroundWorkerOptions<int> { OnItemFinished = finished.Enqueue });

		worker.EnqueueRange([1, 2, 3]);
		await WaitUntilAsync(() => worker.IsIdle);

		finished.ToArray().ShouldBe([1, 2, 3]);
	}

	/// <summary>
	/// 未処理が無くなったときに OnIdleAsync が呼ばれることを確認する。
	/// </summary>
	[Fact]
	public async Task OnIdleAsync_IsCalledWhenDrained() {
		var idleCount = 0;
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => Task.CompletedTask, new BackgroundWorkerOptions<int> {
			OnIdleAsync = ct => {
				Interlocked.Increment(ref idleCount);
				return Task.CompletedTask;
			},
		});

		worker.EnqueueRange([1, 2, 3]);
		await WaitUntilAsync(() => Volatile.Read(ref idleCount) >= 1);
		await Task.Delay(100);

		// 一括投入した 3 件の処理後に 1 回だけ呼ばれる
		Volatile.Read(ref idleCount).ShouldBe(1);
	}

	/// <summary>
	/// Cancel で処理待ちの項目が破棄され、処理中の項目にキャンセルが通知され、件数が 0 に戻ることを確認する。
	/// </summary>
	[Fact]
	public async Task Cancel_DropsPendingItemsAndCancelsProcessingItem() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processingCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		var finished = new ConcurrentQueue<int>();
		var idleCount = 0;
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			if (item == 1) {
				started.TrySetResult();
				try {
					await Task.Delay(Timeout.Infinite, ct);
				} catch (OperationCanceledException) {
					processingCanceled.TrySetResult();
					throw;
				}
			}
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> {
			OnItemFinished = finished.Enqueue,
			OnIdleAsync = ct => {
				Interlocked.Increment(ref idleCount);
				return Task.CompletedTask;
			},
		});

		worker.EnqueueRange([1, 2, 3]);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

		worker.Cancel();

		await processingCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
		await WaitUntilAsync(() => finished.Count == 3);

		processed.ShouldBeEmpty();
		worker.IsIdle.ShouldBeTrue();
		worker.TargetCount.Value.ShouldBe(0);
		worker.CompletedCount.Value.ShouldBe(0);
		// キャンセル時は OnIdleAsync を呼ばない
		Volatile.Read(ref idleCount).ShouldBe(0);

		// キャンセル後も新しい項目は処理できる
		worker.Enqueue(4);
		await WaitUntilAsync(() => worker.IsIdle);
		processed.ToArray().ShouldBe([4]);
		worker.TargetCount.Value.ShouldBe(1);
		worker.CompletedCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// 未処理が 0 の状態から新たに投入すると、件数が 0 から数え直されることを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_AfterIdle_ResetsCounts() {
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => Task.CompletedTask);

		worker.EnqueueRange([1, 2, 3]);
		await WaitUntilAsync(() => worker.IsIdle);
		worker.CompletedCount.Value.ShouldBe(3);

		worker.Enqueue(4);
		worker.TargetCount.Value.ShouldBe(1);
		await WaitUntilAsync(() => worker.IsIdle);
		worker.CompletedCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// MaxConcurrency を 2 以上にすると複数項目が同時に処理されることを確認する。
	/// </summary>
	[Fact]
	public async Task MaxConcurrency_ProcessesItemsInParallel() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var running = 0;
		var maxRunning = 0;
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			var current = Interlocked.Increment(ref running);
			int observed;
			do {
				observed = Volatile.Read(ref maxRunning);
			} while (current > observed && Interlocked.CompareExchange(ref maxRunning, current, observed) != observed);
			await gate.Task;
			Interlocked.Decrement(ref running);
		}, new BackgroundWorkerOptions<int> { MaxConcurrency = 3 });

		worker.EnqueueRange([1, 2, 3, 4, 5]);
		await WaitUntilAsync(() => Volatile.Read(ref running) == 3);
		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		Volatile.Read(ref maxRunning).ShouldBe(3);
		worker.CompletedCount.Value.ShouldBe(5);
	}

	/// <summary>
	/// 破棄後の投入は受け付けられないことを確認する。
	/// </summary>
	[Fact]
	public void Enqueue_AfterDispose_IsRejected() {
		var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => Task.CompletedTask);
		worker.Dispose();

		worker.Enqueue(1).ShouldBeFalse();
		Should.NotThrow(worker.Cancel);
	}

	/// <summary>
	/// 優先度の高い項目が、先に投入された優先度の低い項目より先に処理されることを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_HigherPriority_IsProcessedFirst() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			if (item == 0) {
				started.TrySetResult();
				await gate.Task;
			}
			processed.Enqueue(item);
		});

		// 0 の処理中に、優先度の異なる項目を投入する
		worker.Enqueue(0);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.EnqueueRange([1, 2], BackgroundItemPriority.Bulk).ShouldBe(2);
		worker.EnqueueRange([3, 4]).ShouldBe(2);
		worker.EnqueueRange([5, 6], BackgroundItemPriority.Interactive).ShouldBe(2);

		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		// 優先度の高い順、同じ優先度の中では投入順
		processed.ToArray().ShouldBe([0, 5, 6, 3, 4, 1, 2]);
		worker.TargetCount.Value.ShouldBe(7);
		worker.CompletedCount.Value.ShouldBe(7);
	}

	/// <summary>
	/// 重複排除が有効な場合、処理待ちの項目をより高い優先度で投入すると、件数を増やさずに優先度だけが引き上げられることを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_DuplicateWithHigherPriority_RaisesPriority() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		var finished = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			if (item == 0) {
				started.TrySetResult();
				await gate.Task;
			}
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true, OnItemFinished = finished.Enqueue });

		worker.Enqueue(0);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.EnqueueRange([1, 2, 3], BackgroundItemPriority.Bulk).ShouldBe(3);

		// 引き上げは新たな受け付けではないため false を返し、件数も増えない
		worker.Enqueue(3, BackgroundItemPriority.Interactive).ShouldBeFalse();
		worker.TargetCount.Value.ShouldBe(4);

		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ToArray().ShouldBe([0, 3, 1, 2]);
		finished.ToArray().ShouldBe([0, 3, 1, 2]);
		worker.CompletedCount.Value.ShouldBe(4);
	}

	/// <summary>
	/// 重複排除が有効な場合、処理待ちの項目を同じか低い優先度で投入しても、優先度は下がらないことを確認する。
	/// </summary>
	[Fact]
	public async Task Enqueue_DuplicateWithLowerPriority_KeepsPriority() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			if (item == 0) {
				started.TrySetResult();
				await gate.Task;
			}
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true });

		worker.Enqueue(0);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.Enqueue(1).ShouldBeTrue();
		worker.Enqueue(2, BackgroundItemPriority.Interactive).ShouldBeTrue();
		worker.Enqueue(2, BackgroundItemPriority.Bulk).ShouldBeFalse();
		worker.Enqueue(2, BackgroundItemPriority.Interactive).ShouldBeFalse();

		gate.SetResult();
		await WaitUntilAsync(() => worker.IsIdle);

		processed.ToArray().ShouldBe([0, 2, 1]);
		worker.CompletedCount.Value.ShouldBe(3);
	}

	/// <summary>
	/// 優先度を引き上げた項目をキャンセルで破棄しても、後始末コールバックは 1 回だけ呼ばれることを確認する。
	/// </summary>
	[Fact]
	public async Task Cancel_AfterPriorityRaised_CallsOnItemFinishedOnce() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var finished = new ConcurrentQueue<int>();
		var processed = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			if (item == 0) {
				started.TrySetResult();
				await Task.Delay(Timeout.Infinite, ct);
			}
			processed.Enqueue(item);
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true, OnItemFinished = finished.Enqueue });

		worker.Enqueue(0);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.EnqueueRange([1, 2], BackgroundItemPriority.Bulk);
		worker.Enqueue(2, BackgroundItemPriority.Interactive);

		worker.Cancel();
		await WaitUntilAsync(() => finished.Count == 3);
		await Task.Delay(50);

		finished.Count.ShouldBe(3);
		finished.Count(x => x == 2).ShouldBe(1);
		processed.ShouldBeEmpty();
		worker.IsIdle.ShouldBeTrue();

		// キャンセル後に同じ項目を投入しても処理される
		worker.Enqueue(2).ShouldBeTrue();
		await WaitUntilAsync(() => worker.IsIdle);
		processed.ToArray().ShouldBe([2]);
	}

	/// <summary>
	/// 条件が満たされるまで待機する。
	/// </summary>
	/// <param name="condition">待機条件</param>
	/// <param name="timeoutMs">タイムアウト（ミリ秒）</param>
	private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000) {
		var stopwatch = Stopwatch.StartNew();
		while (!condition()) {
			if (stopwatch.ElapsedMilliseconds > timeoutMs) {
				throw new TimeoutException("Timed out waiting for condition.");
			}
			await Task.Delay(5);
		}
	}

	/// <summary>
	/// 停止すると、処理中の項目が区切りまで終わるのを待ち、処理待ちの項目を破棄して以後の投入を受け付けないことを確認する。
	/// </summary>
	[Fact]
	public async Task StopAsync_WaitsForRunningItemAndDropsPendingItems() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var finished = new ConcurrentQueue<int>();
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			started.TrySetResult();
			try {
				await Task.Delay(Timeout.Infinite, ct);
			} finally {
				await cleanup.Task;
			}
		}, new BackgroundWorkerOptions<int> { DeduplicatePendingItems = true, OnItemFinished = finished.Enqueue });
		worker.EnqueueRange([1, 2, 3]);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.Enqueue(4, BackgroundItemPriority.Interactive);

		var stop = worker.StopAsync();

		stop.IsCompleted.ShouldBeFalse();
		worker.Enqueue(5).ShouldBeFalse();
		cleanup.SetResult();
		await stop.WaitAsync(TimeSpan.FromSeconds(5));
		worker.IsIdle.ShouldBeTrue();
		finished.Order().ShouldBe([1, 2, 3, 4]);
	}

	/// <summary>
	/// キャンセル直後でも停止が完了し、二重に停止しても問題ないことを確認する。
	/// </summary>
	[Fact]
	public async Task StopAsync_AfterCancel_CompletesAndIsIdempotent() {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var worker = new BackgroundWorker<int>("Test", this._loggerMock.Object, async (item, ct) => {
			started.TrySetResult();
			await Task.Delay(Timeout.Infinite, ct);
		}, new BackgroundWorkerOptions<int> { MaxConcurrency = 2 });
		worker.EnqueueRange([1, 2, 3]);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		worker.Cancel();

		await worker.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
		await worker.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));

		worker.IsIdle.ShouldBeTrue();
		worker.Enqueue(9).ShouldBeFalse();
	}
}