using System.Collections.Concurrent;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 後回しにされた処理をためておき、<see cref="RunAll"/> を呼んだときに実行するテスト用の同期コンテキストです。
/// 生成したスレッドの現在の同期コンテキストになり、破棄すると元に戻ります。
/// 非同期処理の続きが別のスレッドから追加されることもあるため、<see cref="Post"/> はどのスレッドからも呼び出せます。
/// </summary>
public sealed class ManualSynchronizationContext : SynchronizationContext, IDisposable {
	private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
	private readonly SynchronizationContext? _original = Current;

	/// <summary>
	/// 現在のスレッドの同期コンテキストとして設定します。
	/// </summary>
	public ManualSynchronizationContext() {
		SetSynchronizationContext(this);
	}

	/// <inheritdoc />
	public override void Post(SendOrPostCallback d, object? state) {
		this._queue.Enqueue((d, state));
	}

	/// <summary>
	/// ためた処理を、実行中に追加されたものも含めてすべて実行します。
	/// </summary>
	public void RunAll() {
		while (this._queue.TryDequeue(out var item)) {
			item.Callback(item.State);
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		SetSynchronizationContext(this._original);
	}
}