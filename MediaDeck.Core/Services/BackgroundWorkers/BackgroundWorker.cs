using MediaDeck.Common.Base;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// 投入された項目を優先度付きのキューでバックグラウンド処理する共通ワーカーです。
/// </summary>
/// <remarks>
/// <para>
/// 各バックグラウンド処理（ファイル登録・PreHash・FullHash など）が個別に実装していた
/// 「キュー＋R3 の ThrottleFirst による起動＋ドレインループ」を置き換えるための共通基盤です。
/// 投入 1 件ごとにセマフォを解放し、処理ループはその待機で起動するため、投入タイミングによって項目が処理されずに残ることはありません。
/// </para>
/// <para>
/// 提供する機能：
/// <list type="bullet">
/// <item>レーンごとの同時実行数（<see cref="BackgroundWorkerOptions{TItem}.MaxConcurrency"/>）</item>
/// <item>項目ごとの優先度（<see cref="BackgroundItemPriority"/>。同じ優先度の中では投入順）</item>
/// <item>処理待ち項目の重複排除（<see cref="BackgroundWorkerOptions{TItem}.DeduplicatePendingItems"/>）と、重複投入時の優先度の引き上げ</item>
/// <item>統一された件数管理（未処理が 0 の状態から新たに投入されると件数を 0 から数え直す）</item>
/// <item>統一されたキャンセル（<see cref="Cancel"/>）とエラーログ出力</item>
/// <item>レーン間の優先度制御（<see cref="BackgroundWorkerOptions{TItem}.Priority"/> / <see cref="BackgroundWorkPriorityGate"/>）</item>
/// </list>
/// </para>
/// </remarks>
/// <typeparam name="TItem">処理対象項目の型</typeparam>
public sealed class BackgroundWorker<TItem> : ServiceBase, IBackgroundWorker where TItem : notnull {
	/// <summary>
	/// 処理待ちのキュー。優先度が同じ場合は通し番号（投入順）で並べる。<see cref="_stateLock"/> で保護する。
	/// </summary>
	/// <remarks>
	/// 重複投入で優先度を引き上げた項目は、古いエントリーをキューに残したまま新しいエントリーを追加する。
	/// 古いエントリーは取り出したときに <see cref="_pendingItems"/> の通し番号と一致しないため読み飛ばす。
	/// </remarks>
	private readonly PriorityQueue<WorkItem, (BackgroundItemPriority Priority, long Sequence)> _queue = new();
	/// <summary>
	/// キューに追加したエントリー数だけ解放するセマフォ。処理ループはこれを待って起動する。
	/// </summary>
	private readonly SemaphoreSlim _available = new(0);
	private readonly Func<TItem, CancellationToken, Task> _processAsync;
	private readonly BackgroundWorkerOptions<TItem> _options;
	private readonly ILogger _logger;
	/// <summary>
	/// 重複排除が有効な場合の、処理待ち項目と現在有効なエントリーの対応。<see cref="_stateLock"/> で保護する。
	/// </summary>
	private readonly Dictionary<TItem, PendingEntry>? _pendingItems;
	private readonly Lock _stateLock = new();
	private readonly CancellationTokenSource _disposeCts = new();
	private CancellationTokenSource _generationCts = new();
	private long _generation;
	private long _nextSequence;
	private int _outstanding;
	private bool _isDisposed;
	private bool _holdsHighPriority;
	private bool _isStopping;
	/// <summary>
	/// すべての処理ループの終了を表すタスク
	/// </summary>
	private readonly Task _loopsTask;

	/// <inheritdoc />
	public string Name {
		get;
	}

	/// <inheritdoc />
	public ReactiveProperty<long> TargetCount {
		get;
	}

	/// <inheritdoc />
	public ReactiveProperty<long> CompletedCount {
		get;
	}

	/// <inheritdoc />
	public int OutstandingCount {
		get {
			lock (this._stateLock) {
				return this._outstanding;
			}
		}
	}

	/// <inheritdoc />
	public bool IsIdle {
		get {
			return this.OutstandingCount == 0;
		}
	}

	/// <summary>
	/// <see cref="BackgroundWorker{TItem}"/> の新しいインスタンスを初期化し、処理ループを開始します。
	/// </summary>
	/// <param name="name">ワーカー名（ログ出力用）</param>
	/// <param name="logger">ロガー</param>
	/// <param name="processAsync">1 項目を処理するデリゲート</param>
	/// <param name="options">動作オプション（省略時は既定値）</param>
	public BackgroundWorker(string name, ILogger logger, Func<TItem, CancellationToken, Task> processAsync, BackgroundWorkerOptions<TItem>? options = null) {
		ArgumentNullException.ThrowIfNull(logger);
		ArgumentNullException.ThrowIfNull(processAsync);
		this.Name = name;
		this._logger = logger;
		this._processAsync = processAsync;
		this._options = options ?? new BackgroundWorkerOptions<TItem>();
		ArgumentOutOfRangeException.ThrowIfLessThan(this._options.MaxConcurrency, 1);

		if (this._options.DeduplicatePendingItems) {
			this._pendingItems = new Dictionary<TItem, PendingEntry>(this._options.ItemComparer ?? EqualityComparer<TItem>.Default);
		}

		this.TargetCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);
		this.CompletedCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);

		var disposeToken = this._disposeCts.Token;
		// 停止時に終了を待てるよう、ループのタスクを保持する（キャンセルはループ内で処理するため、タスク自体は取り消さない）
		this._loopsTask = Task.WhenAll(Enumerable.Range(0, this._options.MaxConcurrency)
			.Select(_ => Task.Run(() => this.RunLoopAsync(disposeToken), CancellationToken.None))
			.ToArray());
	}

	/// <summary>
	/// 項目を 1 件投入します。
	/// </summary>
	/// <param name="item">投入する項目</param>
	/// <param name="priority">項目の優先度</param>
	/// <returns>新たに受け付けた場合は true、重複（優先度の引き上げのみ行った場合を含む）または破棄済みで受け付けなかった場合は false</returns>
	public bool Enqueue(TItem item, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		return this.EnqueueRange([item], priority) == 1;
	}

	/// <summary>
	/// 複数の項目を、同じ優先度で投入順を保って一括投入します。
	/// </summary>
	/// <remarks>
	/// 重複排除が有効で、同じ項目がより低い優先度で処理待ちになっている場合は、その項目の優先度を引き上げます
	/// （件数には数えません）。引き上げた項目は、指定した優先度の中では今回の投入順の位置に並びます。
	/// </remarks>
	/// <param name="items">投入する項目</param>
	/// <param name="priority">項目の優先度</param>
	/// <returns>新たに受け付けた件数</returns>
	public int EnqueueRange(IEnumerable<TItem> items, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		ArgumentNullException.ThrowIfNull(items);
		var accepted = 0;
		var pushed = 0;
		lock (this._stateLock) {
			if (this._isDisposed || this._isStopping) {
				return 0;
			}
			foreach (var item in items) {
				var sequence = this._nextSequence++;
				if (this._pendingItems != null) {
					if (this._pendingItems.TryGetValue(item, out var pending)) {
						if (priority >= pending.Priority) {
							// 同じかより高い優先度で処理待ちになっているため無視する
							continue;
						}
						// 優先度を引き上げる。古いエントリーはキューに残り、取り出し時に読み飛ばされる
						this._pendingItems[item] = new PendingEntry(priority, sequence);
						this._queue.Enqueue(new WorkItem(item, this._generation, sequence), (priority, sequence));
						pushed++;
						continue;
					}
					this._pendingItems[item] = new PendingEntry(priority, sequence);
				}
				if (this._outstanding == 0) {
					// 未処理が無い状態からの投入は新しいバッチとして件数を数え直す
					this.TargetCount.Value = 0;
					this.CompletedCount.Value = 0;
					this.UpdateHighPriorityState(busy: true);
				}
				this._outstanding++;
				accepted++;
				this._queue.Enqueue(new WorkItem(item, this._generation, sequence), (priority, sequence));
				pushed++;
			}
			if (accepted > 0) {
				this.TargetCount.Value += accepted;
			}
			if (pushed > 0) {
				// 破棄（セマフォの破棄）と競合しないようロック内で解放する。待機側の継続は非同期で走るためロック内で処理されることはない
				this._available.Release(pushed);
			}
		}
		return accepted;
	}

	/// <inheritdoc />
	public void Cancel() {
		this.CancelCore(stopping: false);
	}

	/// <inheritdoc />
	public Task StopAsync() {
		this.CancelCore(stopping: true);
		return this._loopsTask;
	}

	/// <summary>
	/// 処理待ちの項目をすべて破棄し、処理中の項目にキャンセルを通知します。
	/// </summary>
	/// <param name="stopping">アプリ終了に向けて停止する場合は true。以後の投入を受け付けず、処理ループも終了させる</param>
	private void CancelCore(bool stopping) {
		List<TItem> dropped = [];
		CancellationTokenSource oldCts;
		lock (this._stateLock) {
			if (this._isDisposed || this._isStopping) {
				return;
			}
			this._isStopping = stopping;
			this._generation++;
			oldCts = this._generationCts;
			this._generationCts = new CancellationTokenSource();
			// 処理順に後始末コールバックを呼べるよう、優先度順に取り出す
			while (this._queue.TryDequeue(out var work, out _)) {
				if (this.IsCurrentEntry(work)) {
					dropped.Add(work.Item);
				}
			}
			this._pendingItems?.Clear();
			this._outstanding = 0;
			this.TargetCount.Value = 0;
			this.CompletedCount.Value = 0;
			this.UpdateHighPriorityState(busy: false);
		}

		// トークンのコールバックがロック内で走らないよう、ロック外でキャンセルする
		oldCts.Cancel();
		oldCts.Dispose();
		if (stopping) {
			try {
				this._disposeCts.Cancel();
			} catch (ObjectDisposedException) {
				// 同時に破棄された場合は、破棄側で処理ループが止まる
			}
		}

		foreach (var item in dropped) {
			this.InvokeOnItemFinished(item);
		}
	}

	/// <summary>
	/// キューから項目を取り出して処理し続けるループです。
	/// </summary>
	/// <param name="disposeToken">破棄時にキャンセルされるトークン</param>
	private async Task RunLoopAsync(CancellationToken disposeToken) {
		try {
			while (true) {
				// キャンセルでキューを空にした後はセマフォの解放数がキューの件数より多くなるため、取り出せないこともある
				await this._available.WaitAsync(disposeToken).ConfigureAwait(false);
				if (this.TryTakeNext(out var work, out var token)) {
					await this.ProcessWorkItemAsync(work, token).ConfigureAwait(false);
				}
			}
		} catch (OperationCanceledException) {
			// 破棄による終了
		} catch (ObjectDisposedException) when (disposeToken.IsCancellationRequested) {
			// 破棄による終了（キャンセル確認とセマフォの待機の間に破棄された場合）
		} catch (Exception ex) {
			this._logger.LogError(ex, "Background worker loop terminated unexpectedly. Worker={WorkerName}", this.Name);
		}
	}

	/// <summary>
	/// キューから最も優先度の高い項目を 1 件取り出し、処理待ちから処理中に移します。
	/// </summary>
	/// <param name="work">取り出した項目</param>
	/// <param name="token">取り出した項目の処理に使うキャンセルトークン</param>
	/// <returns>処理すべき項目を取り出せた場合は true。キューが空か、取り出したのが優先度引き上げ前の古いエントリーだった場合は false</returns>
	private bool TryTakeNext(out WorkItem work, out CancellationToken token) {
		lock (this._stateLock) {
			token = default;
			if (this._isDisposed) {
				work = default;
				return false;
			}
			if (!this._queue.TryDequeue(out work, out _)) {
				return false;
			}
			if (!this.IsCurrentEntry(work)) {
				// 優先度を引き上げた項目の古いエントリー。新しいエントリーの方で処理する
				return false;
			}
			this._pendingItems?.Remove(work.Item);
			token = this._generationCts.Token;
			return true;
		}
	}

	/// <summary>
	/// キューのエントリーが、その項目の現在有効なエントリーかどうかを返します。<see cref="_stateLock"/> 内で呼び出します。
	/// </summary>
	/// <param name="work">キューのエントリー</param>
	/// <returns>有効なエントリーの場合は true</returns>
	private bool IsCurrentEntry(WorkItem work) {
		if (this._pendingItems == null) {
			return true;
		}
		return this._pendingItems.TryGetValue(work.Item, out var pending) && pending.Sequence == work.Sequence;
	}

	/// <summary>
	/// 取り出した 1 項目を処理し、件数更新・後始末・アイドル時処理を行います。
	/// </summary>
	/// <param name="work">取り出した項目</param>
	/// <param name="token">処理に使うキャンセルトークン</param>
	private async Task ProcessWorkItemAsync(WorkItem work, CancellationToken token) {
		try {
			if (this._options.Priority == BackgroundWorkPriority.Low && this._options.PriorityGate is { } gate) {
				// 高優先度の処理が動いている間は次の項目に進まない
				await gate.WaitForHighPriorityIdleAsync(token).ConfigureAwait(false);
			}
			// 取り出してからここまでの間にキャンセルされた項目は、処理を始めない
			token.ThrowIfCancellationRequested();
			await this._processAsync(work.Item, token).ConfigureAwait(false);
		} catch (OperationCanceledException) when (token.IsCancellationRequested) {
			// キャンセルによる中断
		} catch (Exception ex) {
			this._logger.LogError(ex, "Error while processing background work item. Worker={WorkerName}, Item={Item}", this.Name, work.Item);
		} finally {
			this.InvokeOnItemFinished(work.Item);
		}

		bool becameIdle;
		lock (this._stateLock) {
			if (this._isDisposed || work.Generation != this._generation) {
				// 処理中にキャンセルされた項目は件数に含めない
				return;
			}
			this.CompletedCount.Value++;
			this._outstanding--;
			becameIdle = this._outstanding == 0;
			if (becameIdle) {
				this.UpdateHighPriorityState(busy: false);
			}
		}

		if (becameIdle && this._options.OnIdleAsync is { } onIdleAsync && !token.IsCancellationRequested) {
			try {
				await onIdleAsync(token).ConfigureAwait(false);
			} catch (OperationCanceledException) when (token.IsCancellationRequested) {
				// キャンセルによる中断
			} catch (Exception ex) {
				this._logger.LogError(ex, "Error while running idle callback. Worker={WorkerName}", this.Name);
			}
		}
	}

	/// <summary>
	/// 高優先度ワーカーの場合に、未処理の有無を優先度の関所へ通知します。<see cref="_stateLock"/> 内で呼び出します。
	/// </summary>
	/// <param name="busy">未処理があるかどうか</param>
	private void UpdateHighPriorityState(bool busy) {
		if (this._options.Priority != BackgroundWorkPriority.High || this._options.PriorityGate is not { } gate) {
			return;
		}
		if (busy == this._holdsHighPriority) {
			return;
		}
		this._holdsHighPriority = busy;
		if (busy) {
			gate.EnterHighPriority();
		} else {
			gate.ExitHighPriority();
		}
	}

	/// <summary>
	/// 項目ごとの後始末コールバックを例外を握りつぶして呼び出します。
	/// </summary>
	/// <param name="item">対象項目</param>
	private void InvokeOnItemFinished(TItem item) {
		if (this._options.OnItemFinished is not { } onItemFinished) {
			return;
		}
		try {
			onItemFinished(item);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Error in item finished callback. Worker={WorkerName}, Item={Item}", this.Name, item);
		}
	}

	/// <summary>
	/// リソースを解放します。処理ループを停止し、処理中の項目にキャンセルを通知します。
	/// </summary>
	/// <param name="disposing">マネージドリソースを解放するかどうか</param>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			lock (this._stateLock) {
				if (this._isDisposed) {
					return;
				}
				this._isDisposed = true;
				this._queue.Clear();
				this._pendingItems?.Clear();
				// 破棄後も低優先度のワーカーを待たせ続けないよう、関所を解放する
				this.UpdateHighPriorityState(busy: false);
			}
			// _isDisposed 設定後は Cancel による _generationCts の差し替えが起きないため、ロック外で破棄してよい
			// セマフォの待機は _disposeCts のキャンセルで同期的に外れるため、その後にセマフォを破棄してよい
			this._disposeCts.Cancel();
			this._generationCts.Cancel();
			this._disposeCts.Dispose();
			this._generationCts.Dispose();
			this._available.Dispose();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// キューのエントリーです。
	/// </summary>
	/// <param name="Item">処理対象項目</param>
	/// <param name="Generation">投入時点のキャンセル世代</param>
	/// <param name="Sequence">投入時の通し番号（同じ優先度の中での並び順、および重複排除時の有効なエントリーの識別に使う）</param>
	private readonly record struct WorkItem(TItem Item, long Generation, long Sequence);

	/// <summary>
	/// 重複排除が有効な場合の、処理待ち項目の現在の優先度と有効なエントリーの通し番号です。
	/// </summary>
	/// <param name="Priority">現在の優先度</param>
	/// <param name="Sequence">現在有効なエントリーの通し番号</param>
	private readonly record struct PendingEntry(BackgroundItemPriority Priority, long Sequence);
}