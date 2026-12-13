using MediaDeck.Common.Base;

namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// 高優先度のバックグラウンド処理が動いている間、低優先度の処理を待たせるための関所です。
/// </summary>
/// <remarks>
/// 高優先度のワーカーは未処理が 0 → 1 以上になったときに <see cref="EnterHighPriority"/>、
/// 0 に戻ったときに <see cref="ExitHighPriority"/> を呼びます。
/// 低優先度のワーカーは項目ごとに <see cref="WaitForHighPriorityIdleAsync"/> を待ってから処理します。
/// 処理中の項目を中断するのではなく、次の項目に進むのを待たせるだけなので、処理の正しさには影響しません。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public sealed class BackgroundWorkPriorityGate : ServiceBase {
	private readonly Lock _lock = new();
	private int _highPriorityBusyCount;
	private TaskCompletionSource _idleSource = CreateCompletedSource();

	/// <summary>
	/// 高優先度の処理が動いているかどうか
	/// </summary>
	public bool IsHighPriorityBusy {
		get {
			lock (this._lock) {
				return this._highPriorityBusyCount > 0;
			}
		}
	}

	/// <summary>
	/// 高優先度の処理が動き始めたことを通知します。
	/// </summary>
	public void EnterHighPriority() {
		lock (this._lock) {
			if (this._highPriorityBusyCount++ == 0) {
				// 継続処理がロック内や通知元のスレッドで走らないよう、非同期で継続させる
				this._idleSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			}
		}
	}

	/// <summary>
	/// 高優先度の処理が終わったことを通知します。<see cref="EnterHighPriority"/> と同じ回数だけ呼びます。
	/// </summary>
	public void ExitHighPriority() {
		TaskCompletionSource? released = null;
		lock (this._lock) {
			if (this._highPriorityBusyCount == 0) {
				return;
			}
			if (--this._highPriorityBusyCount == 0) {
				released = this._idleSource;
			}
		}
		released?.TrySetResult();
	}

	/// <summary>
	/// 高優先度の処理が無くなるまで待ちます。動いていなければすぐに完了します。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>待機タスク</returns>
	public Task WaitForHighPriorityIdleAsync(CancellationToken ct = default) {
		Task idleTask;
		lock (this._lock) {
			idleTask = this._idleSource.Task;
		}
		return idleTask.IsCompleted ? Task.CompletedTask : idleTask.WaitAsync(ct);
	}

	/// <summary>
	/// 完了済みの <see cref="TaskCompletionSource"/> を生成します。
	/// </summary>
	/// <returns>完了済みの TaskCompletionSource</returns>
	private static TaskCompletionSource CreateCompletedSource() {
		var source = new TaskCompletionSource();
		source.SetResult();
		return source;
	}
}