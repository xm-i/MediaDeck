using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// 1 回の操作で実行した、サムネイルを作り直す対象のまとまりです。
/// 進み具合の通知・件数・キャンセルをこの単位で扱います。
/// </summary>
/// <remarks>
/// <see cref="IThumbnailRegenerationService.Enqueue"/> に渡したあとの破棄はサービスが行います。
/// 画面は <see cref="Progress"/> の購読をやめるだけで、処理を止めずに離れられます。
/// 離れたあとや終わったあとでも、<see cref="Items"/> の <see cref="ThumbnailRegenerationItem.LatestProgress"/> から同じ表示を作り直せます。
/// </remarks>
public sealed class ThumbnailRegenerationBatch : ModelBase {
	/// <summary>
	/// 進み具合の通知元。終わったあとは <see langword="null"/>。
	/// </summary>
	/// <remarks>
	/// Subject は完了しても購読者を持ち続ける。終わったまとまりは画面で開き直せるようサービスが残すため、
	/// 閉じたウィンドウまでメモリに残らないよう、終わったら Subject ごと手放す。
	/// 破棄すると、入れ違いで購読しようとした画面が例外になるため、完了だけさせる。
	/// </remarks>
	private volatile Subject<ThumbnailRegenerationProgress>? _progress = new();
	private readonly CancellationTokenSource _cts;
	private readonly Lock _lock = new();
	private ThumbnailRegenerationItem? _current;
	private int _finishedCount;
	private bool _isCancelRequested;
	private bool _isCompleted;

	/// <summary>
	/// <see cref="ThumbnailRegenerationBatch"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="items">対象の一覧（1 件以上）。</param>
	/// <param name="includeReadErrorItems">読み込みエラー状態のアイテムも対象に含めるかどうか。</param>
	public ThumbnailRegenerationBatch(IEnumerable<ThumbnailRegenerationItem> items, bool includeReadErrorItems) {
		ArgumentNullException.ThrowIfNull(items);
		// フォルダグループは配下のアイテムのサムネイルを複製して使うため、配下のアイテムを作り直したあとに処理する
		this.Items = [.. items.OrderBy(x => x.Target.MediaType == MediaType.FolderGroup ? 1 : 0)];
		ArgumentOutOfRangeException.ThrowIfZero(this.Items.Count, nameof(items));
		this.IncludeReadErrorItems = includeReadErrorItems;
		this._cts = new CancellationTokenSource().AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 処理する順に並べた対象の一覧。
	/// </summary>
	public IReadOnlyList<ThumbnailRegenerationItem> Items {
		get;
	}

	/// <summary>
	/// 読み込みエラー状態のアイテムも対象に含めるかどうか。
	/// </summary>
	public bool IncludeReadErrorItems {
		get;
	}

	/// <summary>
	/// 対象ごとの状態の変化の通知。処理したスレッドで発行し、すべて終わるかキャンセルされると完了します。
	/// 途中から購読する場合は、取りこぼしのないよう、購読したあとに <see cref="ThumbnailRegenerationItem.LatestProgress"/> でそれまでの状態を読み取ってください。
	/// 終わったあとに購読した場合は、すぐに完了します。
	/// </summary>
	public Observable<ThumbnailRegenerationProgress> Progress {
		get {
			return this._progress ?? Observable.Empty<ThumbnailRegenerationProgress>();
		}
	}

	/// <summary>
	/// 作り直した件数。
	/// </summary>
	public int SucceededCount {
		get;
		private set;
	}

	/// <summary>
	/// 作り直さなかった件数。
	/// </summary>
	public int SkippedCount {
		get;
		private set;
	}

	/// <summary>
	/// 失敗した件数。
	/// </summary>
	public int FailedCount {
		get;
		private set;
	}

	/// <summary>
	/// 結果の出ていない対象を残して終わったかどうか。<see cref="Progress"/> の完了後に参照します。
	/// </summary>
	public bool IsCanceled {
		get {
			return this.ProcessedCount < this.Items.Count;
		}
	}

	/// <summary>
	/// 結果（成功・スキップ・失敗）の出た件数。
	/// </summary>
	private int ProcessedCount {
		get {
			return this.SucceededCount + this.SkippedCount + this.FailedCount;
		}
	}

	/// <summary>
	/// このまとまりだけをキャンセルするためのトークン。処理中の対象があるときだけ参照します。
	/// </summary>
	internal CancellationToken CancellationToken {
		get {
			return this._cts.Token;
		}
	}

	/// <summary>
	/// 対象の処理を始めます。
	/// </summary>
	/// <param name="item">処理する対象。</param>
	/// <returns>処理してよい場合は true。キャンセルされていて処理しない場合は false。</returns>
	internal bool TryBegin(ThumbnailRegenerationItem item) {
		lock (this._lock) {
			if (this._isCancelRequested || this._isCompleted) {
				return false;
			}
			this._current = item;
		}
		this.Publish(new ThumbnailRegenerationProgress(item, ThumbnailRegenerationStatus.Processing));
		return true;
	}

	/// <summary>
	/// 対象の結果を記録して通知します。
	/// </summary>
	/// <param name="result">結果。</param>
	internal void Report(ThumbnailRegenerationProgress result) {
		lock (this._lock) {
			switch (result.Status) {
				case ThumbnailRegenerationStatus.Succeeded:
					this.SucceededCount++;
					break;
				case ThumbnailRegenerationStatus.Skipped:
					this.SkippedCount++;
					break;
				case ThumbnailRegenerationStatus.Failed:
					this.FailedCount++;
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(result), result.Status, "結果ではない状態です。");
			}
		}
		this.Publish(result);
	}

	/// <summary>
	/// 対象がワーカーから離れた（処理が終わった、または処理されずに破棄された）ことを記録します。
	/// </summary>
	/// <param name="item">ワーカーから離れた対象。</param>
	/// <returns>これでまとまり全体が終わった場合は true。</returns>
	internal bool Leave(ThumbnailRegenerationItem item) {
		lock (this._lock) {
			this._finishedCount++;
			if (this._current == item) {
				this._current = null;
				if (item.LatestProgress?.Status == ThumbnailRegenerationStatus.Processing) {
					// 処理中にキャンセルした対象は、サムネイルが元のままのため未処理に戻す
					item.LatestProgress = null;
				}
			}
			if (this.ProcessedCount < this._finishedCount) {
				// 結果が出ないまま離れた対象がある場合は、ワーカーごとキャンセルされている
				this._isCancelRequested = true;
			}
			return this.TryComplete();
		}
	}

	/// <summary>
	/// キャンセルを要求します。処理中の対象がなければ、順番待ちの対象が残っていてもすぐに終わったものとして扱います。
	/// </summary>
	/// <returns>これでまとまり全体が終わった場合は true。</returns>
	internal bool RequestCancel() {
		bool isCompleted;
		lock (this._lock) {
			if (this._isCompleted) {
				return false;
			}
			this._isCancelRequested = true;
			isCompleted = this.TryComplete();
		}
		try {
			// トークンのコールバックがロック内で走らないよう、ロックの外でキャンセルする
			this._cts.Cancel();
		} catch (ObjectDisposedException) {
			// 同時に処理が終わって破棄された場合は、止めるものがない
		}
		return isCompleted;
	}

	/// <summary>
	/// 進み具合の通知を完了させ、リソースを解放します。結果は画面で開き直せるよう、このあとも読み取れます。
	/// </summary>
	internal void Complete() {
		var progress = this._progress;
		this._progress = null;
		progress?.OnCompleted();
		this.Dispose();
	}

	/// <summary>
	/// 対象の状態を記録して通知します。途中から購読した側が取りこぼさないよう、通知より先に記録します。
	/// </summary>
	/// <param name="progress">新しい状態。</param>
	private void Publish(ThumbnailRegenerationProgress progress) {
		progress.Item.LatestProgress = progress;
		this._progress?.OnNext(progress);
	}

	/// <summary>
	/// 終わりの条件を満たしていれば、終わったことを記録します。<see cref="_lock"/> の中で呼び出します。
	/// </summary>
	/// <returns>今回の呼び出しで終わった場合は true。すでに終わっている場合や、まだ終わっていない場合は false。</returns>
	private bool TryComplete() {
		if (this._isCompleted || this._current != null) {
			return false;
		}
		if (!this._isCancelRequested && this._finishedCount < this.Items.Count) {
			return false;
		}
		this._isCompleted = true;
		return true;
	}
}