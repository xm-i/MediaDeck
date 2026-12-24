using MediaDeck.Composition.Startup;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="UpdateShutdownSequence"/> の終了手順を検証するテストクラスです。
/// </summary>
public sealed class UpdateShutdownSequenceTests {
	/// <summary>
	/// 終了処理を済ませてから更新プログラムを起動し、最後にアプリを終了することを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_RunsCleanupThenLaunchesUpdaterThenExits() {
		var calls = new List<string>();

		await UpdateShutdownSequence.RunAsync(
			async () => {
				await Task.Yield();
				calls.Add("cleanup");
			},
			() => calls.Add("launch"),
			() => calls.Add("exit"),
			_ => calls.Add("failed"));

		calls.ShouldBe(["cleanup", "launch", "exit"]);
	}

	/// <summary>
	/// 更新プログラムの起動に失敗しても、失敗を通知したうえでアプリを終了することを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenLaunchFails_ReportsFailureAndStillExits() {
		var calls = new List<string>();
		var error = new InvalidOperationException("launch failed");
		Exception? reported = null;

		await UpdateShutdownSequence.RunAsync(
			async () => {
				await Task.Yield();
				calls.Add("cleanup");
			},
			() => throw error,
			() => calls.Add("exit"),
			ex => reported = ex);

		calls.ShouldBe(["cleanup", "exit"]);
		reported.ShouldBeSameAs(error);
	}

	/// <summary>
	/// 終了処理に失敗しても、失敗を通知したうえで更新プログラムの起動とアプリの終了まで進むことを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenCleanupFails_ReportsFailureAndStillExits() {
		var calls = new List<string>();
		var error = new InvalidOperationException("cleanup failed");
		Exception? reported = null;

		await UpdateShutdownSequence.RunAsync(
			() => Task.FromException(error),
			() => calls.Add("launch"),
			() => calls.Add("exit"),
			ex => reported = ex);

		calls.ShouldBe(["launch", "exit"]);
		reported.ShouldBeSameAs(error);
	}

	/// <summary>
	/// 起動引数が無い場合は再起動に引数を渡さず、ある場合はそのまま渡すことを検証します。
	/// </summary>
	[Fact]
	public void GetRestartArguments_ReturnsNullOnlyWhenEmpty() {
		UpdateShutdownSequence.GetRestartArguments([]).ShouldBeNull();
		UpdateShutdownSequence.GetRestartArguments(["--base", "C:\\data dir"]).ShouldBe(["--base", "C:\\data dir"]);
	}
}