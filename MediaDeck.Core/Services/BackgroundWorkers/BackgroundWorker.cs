using System.Threading.Channels;

using MediaDeck.Common.Base;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// 投入された項目を <see cref="Channel{T}"/> 経由でバックグラウンド処理する共通ワーカーです。
/// </summary>
/// <remarks>
/// <para>
/// 各バックグラウンド処理（ファイル登録・PreHash・FullHash など）が個別に実装していた
/// 「キュー＋R3 の ThrottleFirst による起動＋ドレインループ」を置き換えるための共通基盤です。
/// Channel の読み取り待ちで起動するため、投入タイミングによって項目が処理されずに残ることはありません。
/// </para>
/// <para>
/// 提供する機能：
/// <list type="bullet">
/// <item>レーンごとの同時実行数（<see cref="BackgroundWorkerOptions{TItem}.MaxConcurrency"/>）</item>
/// <item>処理待ち項目の重複排除（<see cref="BackgroundWorkerOptions{TItem}.DeduplicatePendingItems"/>）</item>
/// <item>統一された件数管理（未処理が 0 の状態から新たに投入されると件数を 0 から数え直す）</item>
/// <item>統一されたキャンセル（<see cref="Cancel"/>）とエラーログ出力</item>
/// <item>レーン間の優先度制御（<see cref="BackgroundWorkerOptions{TItem}.Priority"/> / <see cref="BackgroundWorkPriorityGate"/>）</item>
/// </list>
/// </para>
/// </remarks>
/// <typeparam name="TItem">処理対象項目の型</typeparam>
public sealed class BackgroundWorker<TItem> : ServiceBase, IBackgroundWorker where TItem : notnull {
	private readonly Channel<WorkItem> _channel;
	private readonly Func<TItem, CancellationToken, Task> _processAsync;
	private readonly BackgroundWorkerOptions<TItem> _options;
	private readonly ILogger _logger;
	private readonly HashSet<TItem>? _pendingItems;
	private readonly Lock _stateLock = new();
	private readonly CancellationTokenSource _disposeCts = new();
	private CancellationTokenSource _generationCts = new();
	private long _generation;
	private int _outstanding;
	private bool _isDisposed;
	private bool _holdsHighPriority;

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
			this._pendingItems = new HashSet<TItem>(this._options.ItemComparer ?? EqualityComparer<TItem>.Default);
		}

		this.TargetCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);
		this.CompletedCount = new ReactiveProperty<long>().AddTo(this.CompositeDisposable);

		this._channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions {
			SingleReader = this._options.MaxConcurrency == 1,
			SingleWriter = false,
		});

		var disposeToken = this._disposeCts.Token;
		for (var i = 0; i < this._options.MaxConcurrency; i++) {
			_ = Task.Run(() => this.RunLoopAsync(disposeToken), disposeToken);
		}
	}

	/// <summary>
	/// 項目を 1 件投入します。
	/// </summary>
	/// <param name="item">投入する項目</param>
	/// <returns>受け付けた場合は true、重複または破棄済みで受け付けなかった場合は false</returns>
	public bool Enqueue(TItem item) {
		return this.EnqueueRange([item]) == 1;
	}

	/// <summary>
	/// 複数の項目を投入順を保って一括投入します。
	/// </summary>
	/// <param name="items">投入する項目</param>
	/// <returns>受け付けた件数</returns>
	public int EnqueueRange(IEnumerable<TItem> items) {
		ArgumentNullException.ThrowIfNull(items);
		var accepted = 0;
		lock (this._stateLock) {
			if (this._isDisposed) {
				return 0;
			}
			foreach (var item in items) {
				if (this._pendingItems != null && !this._pendingItems.Add(item)) {
					continue;
				}
				if (this._outstanding == 0) {
					// 未処理が無い状態からの投入は新しいバッチとして件数を数え直す
					this.TargetCount.Value = 0;
					this.CompletedCount.Value = 0;
					this.UpdateHighPriorityState(busy: true);
				}
				this._outstanding++;
				accepted++;
				// 上限なしの Channel のため TryWrite は完了済みでない限り必ず成功する
				this._channel.Writer.TryWrite(new WorkItem(item, this._generation));
			}
			if (accepted > 0) {
				this.TargetCount.Value += accepted;
			}
		}
		return accepted;
	}

	/// <inheritdoc />
	public void Cancel() {
		List<TItem> dropped = [];
		CancellationTokenSource oldCts;
		lock (this._stateLock) {
			if (this._isDisposed) {
				return;
			}
			this._generation++;
			oldCts = this._generationCts;
			this._generationCts = new CancellationTokenSource();
			while (this._channel.Reader.TryRead(out var work)) {
				dropped.Add(work.Item);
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

		foreach (var item in dropped) {
			this.InvokeOnItemFinished(item);
		}
	}

	/// <summary>
	/// Channel から項目を取り出して処理し続けるループです。
	/// </summary>
	/// <param name="disposeToken">破棄時にキャンセルされるトークン</param>
	private async Task RunLoopAsync(CancellationToken disposeToken) {
		var reader = this._channel.Reader;
		try {
			while (await reader.WaitToReadAsync(disposeToken).ConfigureAwait(false)) {
				while (reader.TryRead(out var work)) {
					await this.ProcessWorkItemAsync(work).ConfigureAwait(false);
				}
			}
		} catch (OperationCanceledException) {
			// 破棄による終了
		} catch (Exception ex) {
			this._logger.LogError(ex, "Background worker loop terminated unexpectedly. Worker={WorkerName}", this.Name);
		}
	}

	/// <summary>
	/// 取り出した 1 項目を処理し、件数更新・後始末・アイドル時処理を行います。
	/// </summary>
	/// <param name="work">取り出した項目</param>
	private async Task ProcessWorkItemAsync(WorkItem work) {
		CancellationToken token = default;
		bool isStale;
		lock (this._stateLock) {
			// キャンセル前に投入された項目は処理しない（件数は Cancel でリセット済み）
			isStale = this._isDisposed || work.Generation != this._generation;
			if (!isStale) {
				this._pendingItems?.Remove(work.Item);
				token = this._generationCts.Token;
			}
		}
		if (isStale) {
			this.InvokeOnItemFinished(work.Item);
			return;
		}

		try {
			if (this._options.Priority == BackgroundWorkPriority.Low && this._options.PriorityGate is { } gate) {
				// 高優先度の処理が動いている間は次の項目に進まない
				await gate.WaitForHighPriorityIdleAsync(token).ConfigureAwait(false);
			}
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
				this._channel.Writer.TryComplete();
				// 破棄後も低優先度のワーカーを待たせ続けないよう、関所を解放する
				this.UpdateHighPriorityState(busy: false);
			}
			// _isDisposed 設定後は Cancel による _generationCts の差し替えが起きないため、ロック外で破棄してよい
			this._disposeCts.Cancel();
			this._generationCts.Cancel();
			this._disposeCts.Dispose();
			this._generationCts.Dispose();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 投入された項目と、投入時点のキャンセル世代の組です。
	/// </summary>
	/// <param name="Item">処理対象項目</param>
	/// <param name="Generation">投入時点のキャンセル世代</param>
	private readonly record struct WorkItem(TItem Item, long Generation);
}