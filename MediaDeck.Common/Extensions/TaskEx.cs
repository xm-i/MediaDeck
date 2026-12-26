namespace MediaDeck.Common.Extensions;

/// <summary>
/// <see cref="Task"/> の拡張メソッド。
/// </summary>
public static class TaskEx {
	/// <summary>
	/// 完了を待たない処理の失敗を、R3 の未処理例外ハンドラー（ログ出力と画面への通知）へ渡します。
	/// Dispose の中など、待機できない場所で始めた処理の失敗を握りつぶさないために使います。
	/// </summary>
	/// <param name="task">監視する処理</param>
	public static void ReportFailure(this Task task) {
		_ = task.ContinueWith(
			t => ObservableSystem.GetUnhandledExceptionHandler()(t.Exception!.GetBaseException()),
			CancellationToken.None,
			TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
			TaskScheduler.Default);
	}
}