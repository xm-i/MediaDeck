using System.Collections.Concurrent;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 後回しにされた処理をためておき、<see cref="RunAll"/> を呼んだときに実行するテスト用の同期コンテキストです。
/// 生成したスレッドの現在の同期コンテキストになり、破棄すると元に戻ります。
/// 非同期処理の続きが別のスレッドから追加されることもあるため、<see cref="Post"/> はどのスレッドからも呼び出せます。
/// </summary>
/// <remarks>
/// テストクラスのフィールドやコンストラクターではなく、テストメソッドの中で生成してください。
/// 先に生成すると、xUnit は、ここにためた <c>async void</c> の処理（<c>SubscribeAwait</c> など）が終わるまで、テストの本体のあとも待ちます。
/// 本体が終わると <see cref="RunAll"/> を呼ぶものがないため、処理が残っているとテスト全体が止まったままになります。
/// </remarks>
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