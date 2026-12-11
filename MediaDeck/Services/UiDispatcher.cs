using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.Threading;
using Microsoft.UI.Dispatching;

namespace MediaDeck.Services;

/// <summary>
/// Windows App SDK の DispatcherQueue を利用した UI スレッド同期ディスパッチャーの実装。
/// </summary>
/// <remarks>
/// 生成したスレッドの DispatcherQueue を UI スレッドとして使うため、必ず UI スレッドで生成すること
/// （<see cref="App"/> の DI 構築直後に生成している）。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IUiDispatcher))]
public class UiDispatcher : IUiDispatcher {
	private readonly DispatcherQueue _dispatcherQueue;

	/// <summary>
	/// 現在のスレッド（UI スレッド）の DispatcherQueue を使うディスパッチャーを初期化します。
	/// </summary>
	/// <exception cref="InvalidOperationException">UI スレッド以外で生成された場合。</exception>
	public UiDispatcher() {
		// UI スレッド以外で生成されると DispatcherQueue が取得できず、以前は以降のすべての処理を
		// 呼び出し元のスレッド（バックグラウンド）でそのまま実行していたため、生成時に検出する
		this._dispatcherQueue = DispatcherQueue.GetForCurrentThread()
			?? throw new InvalidOperationException("UiDispatcher must be created on the UI thread.");
	}

	/// <inheritdoc />
	public async Task RunAsync(Action action) {
		if (this._dispatcherQueue.HasThreadAccess) {
			action();
			return;
		}

		var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var success = this._dispatcherQueue.TryEnqueue(() => {
			try {
				action();
				tcs.SetResult(null);
			} catch (Exception ex) {
				tcs.SetException(ex);
			}
		});

		if (!success) {
			throw new InvalidOperationException("Failed to enqueue action to the DispatcherQueue.");
		}

		await tcs.Task.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task RunAsync(Func<Task> action) {
		if (this._dispatcherQueue.HasThreadAccess) {
			await action().ConfigureAwait(false);
			return;
		}

		var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var success = this._dispatcherQueue.TryEnqueue(async () => {
			try {
				await action().ConfigureAwait(false);
				tcs.SetResult(null);
			} catch (Exception ex) {
				tcs.SetException(ex);
			}
		});

		if (!success) {
			throw new InvalidOperationException("Failed to enqueue action to the DispatcherQueue.");
		}

		await tcs.Task.ConfigureAwait(false);
	}
}