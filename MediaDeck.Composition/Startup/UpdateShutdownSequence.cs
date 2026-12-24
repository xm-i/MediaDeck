namespace MediaDeck.Composition.Startup;

/// <summary>
/// 更新を適用するためにアプリを終了するときの手順を表します。
/// </summary>
/// <remarks>
/// Velopack の更新プログラムはアプリの終了を 60 秒しか待たないため、時間のかかる終了処理を済ませてから更新プログラムを起動し、すぐに終了する。
/// </remarks>
public static class UpdateShutdownSequence {
	/// <summary>
	/// 終了処理、更新プログラムの起動、アプリの終了をこの順で実行します。終了処理や更新プログラムの起動に失敗しても、稼働は続けられないためアプリは終了する。
	/// </summary>
	/// <param name="cleanup">アプリの終了処理（状態の保存や DB 接続の解放など）</param>
	/// <param name="launchUpdater">更新プログラムを起動する処理</param>
	/// <param name="exit">アプリを終了する処理</param>
	/// <param name="onFailed">終了処理または更新プログラムの起動に失敗したときに呼ぶ処理（記録用）</param>
	/// <returns>一連の手順を表すタスク</returns>
	public static async Task RunAsync(Func<Task> cleanup, Action launchUpdater, Action exit, Action<Exception> onFailed) {
		try {
			// アプリの終了は UI スレッドで行う必要があるため、呼び出し元のコンテキストに戻る
			await cleanup();
		} catch (Exception ex) {
			onFailed(ex);
		}
		try {
			launchUpdater();
		} catch (Exception ex) {
			onFailed(ex);
		}
		exit();
	}

	/// <summary>
	/// 更新後の再起動で渡す起動引数を取得します。
	/// </summary>
	/// <param name="startupArguments">今回の起動引数</param>
	/// <returns>再起動で渡す起動引数。引数が無い場合は <c>null</c></returns>
	public static string[]? GetRestartArguments(string[] startupArguments) {
		return startupArguments.Length > 0 ? startupArguments : null;
	}
}