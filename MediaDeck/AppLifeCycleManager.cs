using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Windows.AppLifecycle;

namespace MediaDeck;

/// <summary>
/// アプリケーションのライフサイクルと単一インスタンス制御を管理するクラス。
/// </summary>
public static class AppLifeCycleManager {
	/// <summary>
	/// 起動要求の転送先が受け取る前に終了した場合に、登録をやり直す回数の上限
	/// </summary>
	private const int MaxAttempts = 5;

	/// <summary>
	/// 単一インスタンスの登録を試みる。
	/// 既にメインインスタンスが存在する場合はリダイレクトして false を返す。
	/// メインインスタンスが要求を受け取る前に終了した場合は、このプロセスをメインインスタンスとして登録し直す。
	/// </summary>
	/// <returns>このプロセスがメインインスタンスになった場合は true</returns>
	public static bool TrySetAsMainInstance() {
		for (var attempt = 0; attempt < MaxAttempts; attempt++) {
			if (TryRegisterOrRedirect() is { } isMainInstance) {
				return isMainInstance;
			}
		}
		return false;
	}

	/// <summary>
	/// メインインスタンスとしての登録、または既存のメインインスタンスへの起動要求の転送を 1 回試みる。
	/// </summary>
	/// <returns>登録した場合は true、転送した場合は false、転送先が受け取る前に終了した場合は null</returns>
	private static bool? TryRegisterOrRedirect() {
		const string appKey = "MediaDeck-SingleInstance-Key";

		// 現在のインスタンス情報を取得
		var currentInstance = AppInstance.FindOrRegisterForKey(appKey);

		if (!currentInstance.IsCurrent) {
			// 別のインスタンスが既にメインとして登録済み
			// 起動引数をリダイレクト
			var activationArgs = AppInstance.GetCurrent().GetActivatedEventArgs();

			// 転送先が終了するとリダイレクトは完了しないままになるため、転送先の終了も同時に待つ
			var redirectTask = currentInstance.RedirectActivationToAsync(activationArgs).AsTask();
			Task.WaitAny(redirectTask, WaitForExitAsync(currentInstance.ProcessId));
			return redirectTask.IsCompletedSuccessfully ? false : null;
		}

		// メインインスタンスとして登録 → リダイレクト受信ハンドラを設定
		currentInstance.Activated += OnRedirectedActivation;
		return true;
	}

	/// <summary>
	/// 指定したプロセスの終了を待つ。既に終了している場合はすぐに完了する。
	/// </summary>
	/// <param name="processId">プロセス ID</param>
	/// <returns>プロセスの終了を表すタスク</returns>
	private static async Task WaitForExitAsync(uint processId) {
		try {
			using var process = Process.GetProcessById((int)processId);
			await process.WaitForExitAsync().ConfigureAwait(false);
		} catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) {
			// 既に終了している
		}
	}

	/// <summary>
	/// 他プロセスからのリダイレクトアクティベーションを受信するハンドラ。
	/// </summary>
	private static void OnRedirectedActivation(object? sender, AppActivationArguments e) {
		// このイベントはバックグラウンドスレッドで発火するため、
		// UIスレッドにディスパッチする必要がある
		if (App.Current is App app) {
			app.HandleRedirectedActivation(e);
		}
	}
}