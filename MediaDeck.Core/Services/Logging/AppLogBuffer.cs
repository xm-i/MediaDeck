using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.Logging;

/// <summary>
/// 起動中のログを直近の一定件数だけ保持するリングバッファ。
/// ロガーの構築時（DI コンテナの構築前）に生成し、コンテナへはインスタンスとして登録する。
/// </summary>
public class AppLogBuffer : ServiceBase, IAppLogBuffer {
	/// <summary>
	/// 既定の保持件数
	/// </summary>
	public const int DefaultCapacity = 2000;

	// 追加・クリアと、その通知の順序を揃えるため、通知も含めて 1 つのロックで直列化する。
	// 購読側はロックを保持したまま呼ばれるため、UI スレッドへの Post など軽い処理だけにすること。
	private readonly Lock _sync = new();
	private readonly Queue<AppLogEntry> _entries;
	private readonly Subject<AppLogEntry> _entryAdded;
	private readonly Subject<Unit> _cleared;
	private readonly ReactiveProperty<int> _errorCount;
	private long _lastSequence;

	/// <summary>
	/// <see cref="AppLogBuffer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="capacity">保持する最大件数（1 以上）</param>
	public AppLogBuffer(int capacity = DefaultCapacity) {
		ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
		this.Capacity = capacity;
		this._entries = new Queue<AppLogEntry>(Math.Min(capacity, 256));
		this._entryAdded = new Subject<AppLogEntry>().AddTo(this.CompositeDisposable);
		this._cleared = new Subject<Unit>().AddTo(this.CompositeDisposable);
		this._errorCount = new ReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public int Capacity {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<int> ErrorCount {
		get {
			return this._errorCount;
		}
	}

	/// <inheritdoc />
	public Observable<AppLogEntry> EntryAdded {
		get {
			return this._entryAdded;
		}
	}

	/// <inheritdoc />
	public Observable<Unit> Cleared {
		get {
			return this._cleared;
		}
	}

	/// <inheritdoc />
	public AppLogEntry Add(AppLogEntry entry) {
		ArgumentNullException.ThrowIfNull(entry);
		lock (this._sync) {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return entry;
			}

			var sequenced = entry with {
				Sequence = ++this._lastSequence
			};
			this._entries.Enqueue(sequenced);
			var errorDelta = IsError(sequenced) ? 1 : 0;
			while (this._entries.Count > this.Capacity) {
				var removed = this._entries.Dequeue();
				if (IsError(removed)) {
					errorDelta--;
				}
			}

			if (errorDelta != 0) {
				this._errorCount.Value += errorDelta;
			}
			this._entryAdded.OnNext(sequenced);
			return sequenced;
		}
	}

	/// <inheritdoc />
	public IReadOnlyList<AppLogEntry> GetSnapshot() {
		lock (this._sync) {
			return [.. this._entries];
		}
	}

	/// <inheritdoc />
	public void Clear() {
		lock (this._sync) {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}

			this._entries.Clear();
			this._errorCount.Value = 0;
			this._cleared.OnNext(Unit.Default);
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		// 別スレッドからの追加と、通知先の破棄が重ならないようにする
		lock (this._sync) {
			base.Dispose(disposing);
		}
	}

	/// <summary>
	/// エラー件数の対象（エラー以上）かどうかを判定します。
	/// </summary>
	/// <param name="entry">判定するログ</param>
	/// <returns>エラー以上であれば <c>true</c></returns>
	private static bool IsError(AppLogEntry entry) {
		return entry.Level >= AppLogLevel.Error;
	}
}