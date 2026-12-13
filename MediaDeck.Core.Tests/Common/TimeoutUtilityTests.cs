using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="TimeoutUtility"/> の単体テスト。
/// </summary>
public sealed class TimeoutUtilityTests {
	/// <summary>
	/// 時間内に完了した処理の結果がそのまま返ることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenCompletedInTime_ReturnsResult() {
		var result = await TimeoutUtility.RunAsync(_ => Task.FromResult(42), TimeSpan.FromSeconds(30), "test");

		result.ShouldBe(42);
	}

	/// <summary>
	/// 応答しない処理はタイムアウトで取り消され、<see cref="TimeoutException"/> に変換されることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenActionHangs_ThrowsTimeoutExceptionAndCancelsAction() {
		var observedCancellation = false;

		var exception = await Should.ThrowAsync<TimeoutException>(async () => await TimeoutUtility.RunAsync(async token => {
			try {
				await Task.Delay(Timeout.InfiniteTimeSpan, token);
			} catch (OperationCanceledException) {
				observedCancellation = true;
				throw;
			}
			return 0;
		}, TimeSpan.FromMilliseconds(50), "hanging-process"));

		observedCancellation.ShouldBeTrue();
		exception.Message.ShouldContain("hanging-process");
		exception.InnerException.ShouldBeAssignableTo<OperationCanceledException>();
	}

	/// <summary>
	/// 呼び出し元のキャンセルはタイムアウト扱いにせず、<see cref="OperationCanceledException"/> のまま伝わることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenCallerCancels_ThrowsOperationCanceledException() {
		using var cts = new CancellationTokenSource();

		var task = TimeoutUtility.RunAsync(async token => {
			await Task.Delay(Timeout.InfiniteTimeSpan, token);
		}, TimeSpan.FromMinutes(5), "test", cts.Token);
		cts.Cancel();

		Exception? caught = null;
		try {
			await task;
		} catch (Exception ex) {
			caught = ex;
		}

		caught.ShouldNotBeNull();
		caught.ShouldBeAssignableTo<OperationCanceledException>();
	}
}