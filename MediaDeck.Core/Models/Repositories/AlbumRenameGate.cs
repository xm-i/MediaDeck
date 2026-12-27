using MediaDeck.Common.Base;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// アルバムのリネームの途中の状態が、アルバムツリーの読み込みに混ざらないようにするための関所です。
/// </summary>
/// <remarks>
/// リネームは、DB の保存と、全タブの展開状態のパスの書き換えの 2 つに分かれます。
/// 片方だけが済んだ状態でツリーを反映すると、名前を変えたアルバムが「開いているアルバム」の一覧に見つからず、閉じてしまいます。
/// 読み込む側は、リネームが終わるのを <see cref="WaitForIdleAsync"/> で待ってから読み込み、反映する直前に
/// <see cref="IsCurrent"/> で、読み込みを始めてからリネームが始まっていないことを確かめます。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public sealed class AlbumRenameGate : ServiceBase {
	private readonly Lock _lock = new();
	private int _renamingCount;
	private long _version;
	private TaskCompletionSource _idleSource = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>
	/// リネームを始めることを通知します。DB の保存と展開状態のパスの書き換えの両方が終わったら、戻り値を破棄します。
	/// </summary>
	/// <returns>破棄するとリネームの終わりを通知するオブジェクト。</returns>
	public IDisposable BeginRename() {
		lock (this._lock) {
			this._version++;
			this._renamingCount++;
		}
		return Disposable.Create(this, x => x.EndRename());
	}

	/// <summary>
	/// 進行中のリネームが終わるまで待ちます。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>待ち終わった時点の版。<see cref="IsCurrent"/> に渡します。</returns>
	public async Task<long> WaitForIdleAsync(CancellationToken cancellationToken = default) {
		while (true) {
			Task idleTask;
			lock (this._lock) {
				if (this._renamingCount == 0) {
					return this._version;
				}
				idleTask = this._idleSource.Task;
			}
			await idleTask.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// 指定した版を受け取ったあとに、リネームが始まっていないかどうかを判定します。
	/// </summary>
	/// <param name="version"><see cref="WaitForIdleAsync"/> で受け取った版。</param>
	/// <returns>リネームが始まっていない場合は <c>true</c>。</returns>
	public bool IsCurrent(long version) {
		lock (this._lock) {
			return this._version == version;
		}
	}

	/// <summary>
	/// リネームの終わりを記録し、待っている読み込みを再開させます。
	/// </summary>
	private void EndRename() {
		TaskCompletionSource released;
		lock (this._lock) {
			if (--this._renamingCount > 0) {
				return;
			}
			released = this._idleSource;
			// 継続処理がロック内や通知元のスレッドで走らないよう、非同期で継続させる
			this._idleSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		}
		released.SetResult();
	}
}