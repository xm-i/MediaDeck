using System.Collections.Concurrent;

using MediaDeck.Core.Services.BackgroundWorkers;

using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

namespace MediaDeck.Core.Tests.Services.BackgroundWorkers;

/// <summary>
/// <see cref="BackgroundWorkPriorityGate"/> と、<see cref="BackgroundWorker{TItem}"/> の優先度制御の単体テスト。
/// </summary>
public sealed class BackgroundWorkPriorityTests {
	private static readonly TimeSpan NotRunWait = TimeSpan.FromMilliseconds(200);
	private readonly Mock<ILogger> _loggerMock = new();

	/// <summary>
	/// 高優先度の処理が無いときは、待機がすぐに完了することを確認する。
	/// </summary>
	[Fact]
	public void Gate_WhenIdle_WaitCompletesImmediately() {
		using var gate = new BackgroundWorkPriorityGate();

		gate.IsHighPriorityBusy.ShouldBeFalse();
		gate.WaitForHighPriorityIdleAsync().IsCompleted.ShouldBeTrue();
	}

	/// <summary>
	/// 高優先度の処理が複数重なった場合、すべて終わるまで待機が続くことを確認する。
	/// </summary>
	[Fact]
	public async Task Gate_NestedEnter_WaitsUntilAllExited() {
		using var gate = new BackgroundWorkPriorityGate();
		gate.EnterHighPriority();
		gate.EnterHighPriority();

		var wait = gate.WaitForHighPriorityIdleAsync();
		gate.ExitHighPriority();
		await Task.Delay(50);
		wait.IsCompleted.ShouldBeFalse();
		gate.IsHighPriorityBusy.ShouldBeTrue();

		gate.ExitHighPriority();
		await wait.WaitAsync(TimeSpan.FromSeconds(5));
		gate.IsHighPriorityBusy.ShouldBeFalse();
	}

	/// <summary>
	/// 対応する Enter が無い Exit は無視され、件数が負にならないことを確認する。
	/// </summary>
	[Fact]
	public void Gate_ExitWithoutEnter_IsIgnored() {
		using var gate = new BackgroundWorkPriorityGate();
		gate.ExitHighPriority();
		gate.EnterHighPriority();

		gate.IsHighPriorityBusy.ShouldBeTrue();
	}

	/// <summary>
	/// 待機中にキャンセルされた場合、待機が取り消されることを確認する。
	/// </summary>
	[Fact]
	public async Task Gate_WaitIsCancellable() {
		using var gate = new BackgroundWorkPriorityGate();
		gate.EnterHighPriority();
		using var cts = new CancellationTokenSource();

		var wait = gate.WaitForHighPriorityIdleAsync(cts.Token);
		await cts.CancelAsync();

		await Should.ThrowAsync<OperationCanceledException>(() => wait);
	}

	/// <summary>
	/// 高優先度のワーカーに未処理がある間、低優先度のワーカーは次の項目に進まず、
	/// 高優先度の処理が終わると再開することを確認する。
	/// </summary>
	[Fact]
	public async Task LowPriorityWorker_WaitsWhileHighPriorityWorkerIsBusy() {
		using var gate = new BackgroundWorkPriorityGate();
		var releaseHigh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var highStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var lowProcessed = new ConcurrentQueue<int>();
		using var high = this.CreateWorker(gate, BackgroundWorkPriority.High, async (_, ct) => {
			highStarted.TrySetResult();
			await releaseHigh.Task;
		});
		using var low = this.CreateWorker(gate, BackgroundWorkPriority.Low, (item, ct) => {
			lowProcessed.Enqueue(item);
			return Task.CompletedTask;
		});

		high.Enqueue(1);
		await highStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		low.EnqueueRange([10, 11]);
		await Task.Delay(NotRunWait);

		lowProcessed.ShouldBeEmpty();
		low.IsIdle.ShouldBeFalse();

		releaseHigh.SetResult();
		await WaitUntilAsync(() => low.IsIdle);

		lowProcessed.ShouldBe([10, 11]);
		gate.IsHighPriorityBusy.ShouldBeFalse();
	}

	/// <summary>
	/// 低優先度のワーカーは、処理中の項目を中断せず、次の項目から高優先度の処理を待つことを確認する。
	/// </summary>
	[Fact]
	public async Task LowPriorityWorker_RunningItemIsNotInterrupted() {
		using var gate = new BackgroundWorkPriorityGate();
		var lowStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseLow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseHigh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var lowProcessed = new ConcurrentQueue<int>();
		using var high = this.CreateWorker(gate, BackgroundWorkPriority.High, (_, ct) => releaseHigh.Task);
		using var low = this.CreateWorker(gate, BackgroundWorkPriority.Low, async (item, ct) => {
			if (item == 1) {
				lowStarted.TrySetResult();
				await releaseLow.Task;
			}
			lowProcessed.Enqueue(item);
		});

		low.EnqueueRange([1, 2]);
		await lowStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		high.Enqueue(100);
		releaseLow.SetResult();
		await WaitUntilAsync(() => lowProcessed.Count == 1);
		await Task.Delay(NotRunWait);

		// 処理中だった 1 は完了し、2 は高優先度の処理が終わるまで待つ
		lowProcessed.ShouldBe([1]);

		releaseHigh.SetResult();
		await WaitUntilAsync(() => low.IsIdle);
		lowProcessed.ShouldBe([1, 2]);
	}

	/// <summary>
	/// 高優先度のワーカーをキャンセルすると、待っていた低優先度のワーカーが再開することを確認する。
	/// </summary>
	[Fact]
	public async Task HighPriorityWorkerCancel_ReleasesLowPriorityWorker() {
		using var gate = new BackgroundWorkPriorityGate();
		var highStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var lowProcessed = new ConcurrentQueue<int>();
		using var high = this.CreateWorker(gate, BackgroundWorkPriority.High, async (_, ct) => {
			highStarted.TrySetResult();
			await Task.Delay(Timeout.Infinite, ct);
		});
		using var low = this.CreateWorker(gate, BackgroundWorkPriority.Low, (item, ct) => {
			lowProcessed.Enqueue(item);
			return Task.CompletedTask;
		});

		high.EnqueueRange([1, 2]);
		await highStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		low.Enqueue(10);
		await Task.Delay(NotRunWait);
		lowProcessed.ShouldBeEmpty();

		high.Cancel();

		await WaitUntilAsync(() => low.IsIdle);
		lowProcessed.ShouldBe([10]);
		gate.IsHighPriorityBusy.ShouldBeFalse();
	}

	/// <summary>
	/// 高優先度のワーカーを破棄すると、関所が解放されることを確認する。
	/// </summary>
	[Fact]
	public async Task HighPriorityWorkerDispose_ReleasesGate() {
		using var gate = new BackgroundWorkPriorityGate();
		var highStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var high = this.CreateWorker(gate, BackgroundWorkPriority.High, async (_, ct) => {
			highStarted.TrySetResult();
			await Task.Delay(Timeout.Infinite, ct);
		});

		high.Enqueue(1);
		await highStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		gate.IsHighPriorityBusy.ShouldBeTrue();

		high.Dispose();

		gate.IsHighPriorityBusy.ShouldBeFalse();
	}

	/// <summary>
	/// 高優先度の処理を待っている低優先度のワーカーをキャンセルすると、待っていた項目は処理されないことを確認する。
	/// </summary>
	[Fact]
	public async Task LowPriorityWorkerCancel_WhileWaiting_DropsItems() {
		using var gate = new BackgroundWorkPriorityGate();
		gate.EnterHighPriority();
		var lowProcessed = new ConcurrentQueue<int>();
		var lowFinished = new ConcurrentQueue<int>();
		using var low = new BackgroundWorker<int>("Test", this._loggerMock.Object, (item, ct) => {
			lowProcessed.Enqueue(item);
			return Task.CompletedTask;
		}, new BackgroundWorkerOptions<int> {
			Priority = BackgroundWorkPriority.Low,
			PriorityGate = gate,
			DeduplicatePendingItems = true,
			OnItemFinished = lowFinished.Enqueue,
		});

		low.EnqueueRange([1, 2, 3]);
		// 1 が取り出されて高優先度の処理を待ち始めると、同じ項目をもう一度投入できるようになる
		var taken = false;
		await WaitUntilAsync(() => taken = taken || low.Enqueue(1));
		low.Cancel();
		gate.ExitHighPriority();
		await WaitUntilAsync(() => lowFinished.Count == 4);

		lowProcessed.ShouldBeEmpty();
		low.IsIdle.ShouldBeTrue();
		low.TargetCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 優先度が Normal のワーカーは関所の状態に関係なく処理されることを確認する。
	/// </summary>
	[Fact]
	public async Task NormalPriorityWorker_IgnoresGate() {
		using var gate = new BackgroundWorkPriorityGate();
		gate.EnterHighPriority();
		var processed = new ConcurrentQueue<int>();
		using var normal = this.CreateWorker(gate, BackgroundWorkPriority.Normal, (item, ct) => {
			processed.Enqueue(item);
			return Task.CompletedTask;
		});

		normal.Enqueue(1);
		await WaitUntilAsync(() => normal.IsIdle);

		processed.ShouldBe([1]);
		gate.IsHighPriorityBusy.ShouldBeTrue();
	}

	/// <summary>
	/// 優先度を指定したテスト用ワーカーを生成する。
	/// </summary>
	/// <param name="gate">優先度の関所</param>
	/// <param name="priority">優先度</param>
	/// <param name="processAsync">1 項目の処理</param>
	/// <returns>ワーカー</returns>
	private BackgroundWorker<int> CreateWorker(BackgroundWorkPriorityGate gate, BackgroundWorkPriority priority, Func<int, CancellationToken, Task> processAsync) {
		return new BackgroundWorker<int>("Test", this._loggerMock.Object, processAsync, new BackgroundWorkerOptions<int> {
			Priority = priority,
			PriorityGate = gate,
		});
	}

	/// <summary>
	/// 条件が満たされるまで待機する。
	/// </summary>
	/// <param name="condition">待機条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var timeout = DateTime.UtcNow.AddSeconds(5);
		while (!condition() && DateTime.UtcNow < timeout) {
			await Task.Delay(10);
		}
		condition().ShouldBeTrue();
	}
}