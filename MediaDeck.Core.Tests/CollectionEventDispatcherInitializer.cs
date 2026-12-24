using System.Runtime.CompilerServices;
using ObservableCollections;

namespace MediaDeck.Core.Tests;

/// <summary>
/// コレクションの変更通知の送り先を、テストの開始前に固定します。
/// </summary>
/// <remarks>
/// <see cref="SynchronizationContextCollectionEventDispatcher.Current"/> は、プロセスで最初に使われたときの同期コンテキストを使い続けます。
/// 最初に使うのが <see cref="ManualSynchronizationContext"/> のテストだと、ほかのテストへの通知がそこにたまったまま届かず、
/// テストの実行順によって失敗するため、すぐに実行する同期コンテキストで先に初期化します。
/// </remarks>
internal static class CollectionEventDispatcherInitializer {
	/// <summary>
	/// テストのアセンブリが読み込まれたときに、変更通知の送り先を初期化します。
	/// </summary>
	[ModuleInitializer]
	internal static void Initialize() {
		var original = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
		try {
			_ = SynchronizationContextCollectionEventDispatcher.Current;
		} finally {
			SynchronizationContext.SetSynchronizationContext(original);
		}
	}

	/// <summary>
	/// 渡された処理を、呼び出したスレッドですぐに実行する同期コンテキストです。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}