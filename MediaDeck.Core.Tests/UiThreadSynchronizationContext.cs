using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace MediaDeck.Core.Tests;

/// <summary>
/// アプリの UI スレッドと同じように、処理を 1 つのスレッドで順番に実行するテスト用の同期コンテキストです。
/// テストメソッドの最初で <c>await</c> すると、そのあとの処理と、そこから始めた非同期処理の続きが、すべてこのスレッドで動きます。
/// </summary>
/// <remarks>
/// 同期コンテキストがないと、非同期処理の続きは別のスレッドで動きます。画面の操作と読み込んだ値の表示が同時に走り、
/// アプリでは起きない順番で値が書き換わることがあるため、入力欄のような双方向の値を確かめるテストで使います。
/// </remarks>
public sealed class UiThreadSynchronizationContext : SynchronizationContext, IDisposable {
	private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = [];

	/// <summary>
	/// <see cref="UiThreadSynchronizationContext"/> クラスの新しいインスタンスを初期化し、スレッドを始めます。
	/// </summary>
	public UiThreadSynchronizationContext() {
		new Thread(this.Run) { IsBackground = true, Name = "UI (test)" }.Start();
	}

	/// <summary>
	/// このスレッドに移るための awaiter を取得します。
	/// </summary>
	/// <returns>awaiter</returns>
	public Awaiter GetAwaiter() {
		return new Awaiter(this);
	}

	/// <inheritdoc />
	public override void Post(SendOrPostCallback d, object? state) {
		try {
			this._queue.Add((d, state));
		} catch (InvalidOperationException) {
			// テストが終わったあとに届いた続きは、待っている処理が止まったままにならないよう、別のスレッドで動かす
			base.Post(d, state);
		}
	}

	/// <summary>
	/// スレッドを終えます。すでに受け付けた処理は最後まで実行します。
	/// </summary>
	public void Dispose() {
		this._queue.CompleteAdding();
	}

	/// <summary>
	/// 受け付けた処理を順番に実行します。
	/// </summary>
	private void Run() {
		SetSynchronizationContext(this);
		foreach (var (callback, state) in this._queue.GetConsumingEnumerable()) {
			callback(state);
		}
	}

	/// <summary>
	/// 続きを <see cref="UiThreadSynchronizationContext"/> のスレッドで実行する awaiter です。
	/// </summary>
	/// <param name="context">移る先の同期コンテキスト</param>
	public readonly struct Awaiter(UiThreadSynchronizationContext context) : INotifyCompletion {
		/// <summary>
		/// すでにそのスレッドで動いているかどうかを取得します。
		/// </summary>
		public bool IsCompleted {
			get {
				return Current == context;
			}
		}

		/// <summary>
		/// 待つ結果はないため、何もしません。
		/// </summary>
		public void GetResult() {
		}

		/// <inheritdoc />
		public void OnCompleted(Action continuation) {
			context.Post(_ => continuation(), null);
		}
	}
}