using MediaDeck.Composition.Interfaces.Threading;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 処理を UI スレッドの代わりのキューに積む、テスト用のディスパッチャー。
/// </summary>
/// <param name="uiThread">UI スレッドの代わりのキュー。</param>
internal sealed class QueueUiDispatcher(ManualSynchronizationContext uiThread) : IUiDispatcher {
	/// <inheritdoc />
	public Task RunAsync(Action action) {
		return this.RunAsync(() => {
			action();
			return Task.CompletedTask;
		});
	}

	/// <inheritdoc />
	public Task RunAsync(Func<Task> func) {
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		uiThread.Post(async _ => {
			try {
				await func();
				completion.SetResult();
			} catch (Exception ex) {
				completion.SetException(ex);
			}
		}, null);
		return completion.Task;
	}
}