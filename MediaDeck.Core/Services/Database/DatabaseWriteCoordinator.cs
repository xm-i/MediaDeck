using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// SQLiteへの書き込み処理をアプリケーション内で直列化するサービスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IDatabaseWriteCoordinator))]
public class DatabaseWriteCoordinator : ServiceBase, IDatabaseWriteCoordinator {
	private readonly AsyncLock _writeLock = new();
	private readonly Lock _stateLock = new();
	private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private int _acceptedCount;
	private bool _isStopping;

	/// <inheritdoc />
	public async Task ExecuteAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default) {
		ArgumentNullException.ThrowIfNull(operation);

		this.Accept();
		try {
			using var _ = await this._writeLock.LockAsync(ct).ConfigureAwait(false);
			await operation(ct).ConfigureAwait(false);
		} finally {
			this.Complete();
		}
	}

	/// <inheritdoc />
	public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default) {
		ArgumentNullException.ThrowIfNull(operation);

		this.Accept();
		try {
			using var _ = await this._writeLock.LockAsync(ct).ConfigureAwait(false);
			return await operation(ct).ConfigureAwait(false);
		} finally {
			this.Complete();
		}
	}

	/// <inheritdoc />
	public Task StopAsync() {
		lock (this._stateLock) {
			this._isStopping = true;
			if (this._acceptedCount == 0) {
				this._drained.TrySetResult();
			}
		}
		return this._drained.Task;
	}

	/// <summary>
	/// 書き込みを 1 件受け付けます。
	/// </summary>
	/// <exception cref="OperationCanceledException">アプリの終了処理が始まっている場合</exception>
	private void Accept() {
		lock (this._stateLock) {
			if (this._isStopping) {
				// 例外のメッセージは開発者向け（ログ用）のため英語にする。画面には出さない
				throw new OperationCanceledException("Database writes are not accepted because the app is shutting down.");
			}
			this._acceptedCount++;
		}
	}

	/// <summary>
	/// 受け付けた書き込みの終了を記録します。
	/// </summary>
	private void Complete() {
		lock (this._stateLock) {
			this._acceptedCount--;
			if (this._isStopping && this._acceptedCount == 0) {
				this._drained.TrySetResult();
			}
		}
	}
}