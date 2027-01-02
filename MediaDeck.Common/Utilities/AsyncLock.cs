namespace MediaDeck.Common.Utilities;

/// <summary>
/// 非同期で動作する排他制御のためのロッククラスです。
/// using ステートメントを用いた IDisposable パターンによる解放をサポートします。
/// </summary>
public sealed class AsyncLock {
	private readonly SemaphoreSlim _semaphore = new(1, 1);
	private readonly Task<IDisposable> _releaser;

	/// <summary>
	/// <see cref="AsyncLock"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AsyncLock() {
		this._releaser = Task.FromResult((IDisposable)new Releaser(this));
	}

	/// <summary>
	/// ロックを取得できるまで、呼び出したスレッドを止めて待ちます。非同期で待てない場合にだけ使ってください。
	/// </summary>
	/// <returns>ロックを解放するための <see cref="IDisposable"/>。</returns>
	public IDisposable Lock() {
		this._semaphore.Wait();
		return this._releaser.Result;
	}

	/// <summary>
	/// 非同期ロックを取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセル トークン。</param>
	/// <returns>ロックを解放するための <see cref="IDisposable"/> を表すタスク。</returns>
	public async Task<IDisposable> LockAsync(CancellationToken cancellationToken = default) {
		await this._semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
		return this._releaser.Result;
	}

	/// <summary>
	/// ロック解放用の IDisposable 実装クラスです。
	/// </summary>
	private sealed class Releaser : IDisposable {
		private readonly AsyncLock _toRelease;

		internal Releaser(AsyncLock toRelease) {
			this._toRelease = toRelease;
		}

		/// <summary>
		/// セマフォを解放します。
		/// </summary>
		public void Dispose() {
			this._toRelease._semaphore.Release();
		}
	}
}