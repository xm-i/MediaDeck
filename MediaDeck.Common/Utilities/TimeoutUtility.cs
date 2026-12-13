namespace MediaDeck.Common.Utilities;

/// <summary>
/// 外部プロセス呼び出しなど、応答しない可能性のある非同期処理にタイムアウトを設けるためのユーティリティです。
/// </summary>
public static class TimeoutUtility {
	/// <summary>
	/// 指定した時間内に完了しない場合はキャンセルし、<see cref="TimeoutException"/> をスローします。
	/// 処理には呼び出し元のキャンセルとタイムアウトの両方で取り消されるトークンが渡されるため、処理側でトークンを監視する必要があります。
	/// </summary>
	/// <typeparam name="T">処理結果の型。</typeparam>
	/// <param name="action">実行する処理。引数のトークンを処理に渡してください。</param>
	/// <param name="timeout">タイムアウト時間。</param>
	/// <param name="operationName">ログや例外メッセージに使用する処理名。</param>
	/// <param name="cancellationToken">呼び出し元のキャンセルトークン。</param>
	/// <returns>処理結果。</returns>
	/// <exception cref="TimeoutException">タイムアウト時間内に処理が完了しなかった場合。</exception>
	/// <exception cref="OperationCanceledException">呼び出し元のトークンでキャンセルされた場合。</exception>
	public static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> action, TimeSpan timeout, string operationName, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(action);
		cancellationToken.ThrowIfCancellationRequested();

		using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeoutCts.CancelAfter(timeout);
		try {
			return await action(timeoutCts.Token).ConfigureAwait(false);
		} catch (Exception ex) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested) {
			// 呼び出し元ではなくタイムアウトで取り消された場合は、上位でシャットダウン由来のキャンセルと区別できるよう TimeoutException に変換する
			throw new TimeoutException($"{operationName} did not complete within {timeout.TotalSeconds:0.###} seconds.", ex);
		}
	}

	/// <summary>
	/// 指定した時間内に完了しない場合はキャンセルし、<see cref="TimeoutException"/> をスローします。
	/// </summary>
	/// <param name="action">実行する処理。引数のトークンを処理に渡してください。</param>
	/// <param name="timeout">タイムアウト時間。</param>
	/// <param name="operationName">ログや例外メッセージに使用する処理名。</param>
	/// <param name="cancellationToken">呼び出し元のキャンセルトークン。</param>
	/// <returns>処理を表すタスク。</returns>
	/// <exception cref="TimeoutException">タイムアウト時間内に処理が完了しなかった場合。</exception>
	/// <exception cref="OperationCanceledException">呼び出し元のトークンでキャンセルされた場合。</exception>
	public static Task RunAsync(Func<CancellationToken, Task> action, TimeSpan timeout, string operationName, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(action);
		return RunAsync(async token => {
			await action(token).ConfigureAwait(false);
			return true;
		}, timeout, operationName, cancellationToken);
	}
}