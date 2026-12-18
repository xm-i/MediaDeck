using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Shutdown;

/// <summary>
/// 終了時の停止対象を並行して停止し、上限時間まで待機します。
/// </summary>
public static class ShutdownTargetRunner {
	/// <summary>
	/// すべての対象へ同時に停止を依頼し、上限時間まで待ちます。どの対象に時間がかかったか、終わらなかったかをログに残します。
	/// </summary>
	/// <param name="targets">停止する対象</param>
	/// <param name="timeout">待ち時間の上限</param>
	/// <param name="logger">ロガー</param>
	/// <returns>すべての対象が時間内に停止した場合は true（停止処理の失敗は停止したものとして扱う）</returns>
	public static async Task<bool> StopAllAsync(IEnumerable<ShutdownTarget> targets, TimeSpan timeout, ILogger logger) {
		var results = await Task.WhenAll(targets.Select(x => StopOneAsync(x, timeout, logger))).ConfigureAwait(false);
		return results.All(static x => x);
	}

	/// <summary>
	/// 1 つの対象を停止し、上限時間まで待ちます。
	/// </summary>
	/// <param name="target">停止する対象</param>
	/// <param name="timeout">待ち時間の上限</param>
	/// <param name="logger">ロガー</param>
	/// <returns>時間内に停止した場合は true</returns>
	private static async Task<bool> StopOneAsync(ShutdownTarget target, TimeSpan timeout, ILogger logger) {
		var stopwatch = Stopwatch.StartNew();
		// 停止の依頼自体が時間のかかる同期処理（キャンセルのコールバックなど）でも他の対象を待たせないよう、スレッドプールで実行する
		var stopTask = Task.Run(target.StopAsync);
		// 停止処理自体の失敗と区別するため、例外は抑止して完了したかどうかで時間切れを判定する
		await stopTask.WaitAsync(timeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		if (!stopTask.IsCompleted) {
			logger.LogWarning("終了処理: {Target} が {TimeoutMs}ms 以内に停止しなかったため、待機を打ち切ります。", target.Name, (long)timeout.TotalMilliseconds);
			return false;
		}

		try {
			await stopTask.ConfigureAwait(false);
			logger.LogInformation("終了処理: {Target} を停止しました。Elapsed={ElapsedMs}ms", target.Name, stopwatch.ElapsedMilliseconds);
		} catch (Exception ex) {
			logger.LogError(ex, "終了処理: {Target} の停止中にエラーが発生しました。Elapsed={ElapsedMs}ms", target.Name, stopwatch.ElapsedMilliseconds);
		}
		return true;
	}
}