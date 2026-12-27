using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウを閉じるときの保存と後片付けのためのヘルパークラス。
/// </summary>
public static class WindowCloseHelper {
	/// <summary>
	/// 閉じられるウィンドウのタイトルバーを既定の状態に戻します。
	/// </summary>
	/// <remarks>
	/// <see cref="Window.ExtendsContentIntoTitleBar"/> でタイトルバーまで表示を広げたまま閉じると、タイトルバーの描画に使われた
	/// ハンドルと GDI オブジェクトが解放されず、開閉のたびにそれぞれ 50 個ほど増えていくため。
	/// <see cref="Window.ExtendsContentIntoTitleBar"/> を <see langword="false"/> に戻すだけでは解放されない。
	/// </remarks>
	/// <param name="window">対象のウィンドウ</param>
	public static void ResetTitleBar(Window window) {
		window.AppWindow.TitleBar.ResetToDefault();
	}

	/// <summary>
	/// ウィンドウが閉じられたときに保存し、入力中の値の確定を待ってから、もう一度保存して ViewModel などを破棄するよう登録します。
	/// </summary>
	/// <remarks>
	/// NumberBox や TextBox に入力したままウィンドウを閉じると、値の確定（双方向バインディングの書き戻し）が
	/// Closed イベントの後に行われる。Closed の中ですぐ破棄すると、破棄済みのプロパティに書き込まれて例外になり、
	/// 入力した値も保存されないため、確定が済んだあとの優先度の低いタイミングで保存と破棄を行う。
	/// 閉じた直後にも一度保存しておくのは、アプリの終了時など、後回しにした処理が実行されない場合に備えるため。
	/// </remarks>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="save">保存処理</param>
	/// <param name="disposable">保存後に破棄するもの</param>
	public static void SaveAndDisposeOnClosed(Window window, Action save, IDisposable disposable) {
		window.Closed += (_, _) => {
			save();
			var dispatcherQueue = window.DispatcherQueue;
			if (dispatcherQueue is null || !dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
				save();
				disposable.Dispose();
			})) {
				disposable.Dispose();
			}
		};
	}

	/// <summary>
	/// ウィンドウが閉じられたときに、入力中の値の確定を待ってから ViewModel などを破棄するよう登録します。
	/// 閉じるときの保存が要らないウィンドウに使います。待つ理由は <see cref="SaveAndDisposeOnClosed"/> を参照してください。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="disposable">破棄するもの</param>
	public static void DisposeOnClosed(Window window, IDisposable disposable) {
		SaveAndDisposeOnClosed(window, static () => { }, disposable);
	}
}