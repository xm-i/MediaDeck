using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウを閉じるときの保存と、閉じたあとの解放のためのヘルパークラス。
/// </summary>
/// <remarks>
/// WinUI 3 の <see cref="Window"/> は、イベントに登録したハンドラーを閉じても手放さない。ハンドラーが自分のウィンドウを参照していると、
/// ウィンドウとハンドラーが互いに参照し合ったままになり、画面で使っていたデータごとアプリの終了まで残る。
/// そのため、ウィンドウのイベントに登録したハンドラーは閉じたときに必ず外す。
/// </remarks>
public static class WindowCloseHelper {
	/// <summary>
	/// 自動生成された x:Bind のコードが、ウィンドウに持たせるフィールドの名前。
	/// </summary>
	private const string BindingsFieldName = "Bindings";

	/// <summary>
	/// ウィンドウが閉じられたときに一度だけ処理を実行し、<see cref="Window.Closed"/> に登録したハンドラーを外します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="action">閉じられたときの処理</param>
	public static void RunOnClosed(Window window, Action action) {
		void OnClosed(object sender, WindowEventArgs args) {
			window.Closed -= OnClosed;
			action();
		}

		window.Closed += OnClosed;
	}

	/// <summary>
	/// 自動生成された x:Bind のコードが <see cref="Window.Activated"/> に登録したハンドラーを外します。
	/// </summary>
	/// <remarks>
	/// 自動生成されたコードは登録だけを行い、外す手段を公開していないため、リフレクションで外す
	/// （https://github.com/microsoft/microsoft-ui-xaml/issues/7282）。
	/// </remarks>
	/// <param name="window">対象のウィンドウ</param>
	/// <returns>x:Bind を使っていないか、ハンドラーを外せた場合は <see langword="true"/>。自動生成されたコードの形が変わって外せない場合は <see langword="false"/>。</returns>
	public static bool TryDetachGeneratedBindings(Window window) {
		var bindings = window.GetType().GetField(BindingsFieldName, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(window);
		if (bindings is null) {
			return true;
		}
		var activated = bindings.GetType().GetMethod(nameof(Window.Activated), [typeof(object), typeof(WindowActivatedEventArgs)]);
		if (activated is null) {
			return false;
		}
		window.Activated -= activated.CreateDelegate<TypedEventHandler<object, WindowActivatedEventArgs>>(bindings);
		return true;
	}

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
		RunOnClosed(window, () => {
			save();
			var dispatcherQueue = window.DispatcherQueue;
			if (dispatcherQueue is null || !dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
				save();
				disposable.Dispose();
			})) {
				disposable.Dispose();
			}
		});
	}
}