using MediaDeck.Core.Services.Shutdown;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Shutdown;

/// <summary>
/// <see cref="ShutdownTargetRunner"/> の単体テスト。
/// </summary>
public sealed class ShutdownTargetRunnerTests {
	private readonly Mock<ILogger> _logger = new();

	/// <summary>
	/// 停止処理が失敗しても残りの対象を停止し、停止したものとして扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task StopAllAsync_WhenOneFails_StopsOthersAndReturnsTrue() {
		var stopped = false;

		var result = await ShutdownTargetRunner.StopAllAsync([
			new("Broken", () => throw new InvalidOperationException()),
			new("Normal", () => {
				stopped = true;
				return Task.CompletedTask;
			}),
		], TimeSpan.FromSeconds(5), this._logger.Object);

		result.ShouldBeTrue();
		stopped.ShouldBeTrue();
		this.VerifyLogged(LogLevel.Error, "Broken");
	}

	/// <summary>
	/// 応答しない対象があっても上限時間で待機を打ち切り、どの対象が止まらなかったかを警告に残すことを検証します。
	/// 停止の依頼自体が同期的に戻らない対象も含みます。
	/// </summary>
	[Fact]
	public async Task StopAllAsync_WhenTargetHangs_ReturnsFalseAndLogsTargetName() {
		using var release = new ManualResetEventSlim();
		var never = new TaskCompletionSource();

		var result = await ShutdownTargetRunner.StopAllAsync([
			new("HangAsync", () => never.Task),
			new("HangSync", () => {
				release.Wait();
				return Task.CompletedTask;
			}),
		], TimeSpan.FromMilliseconds(100), this._logger.Object).WaitAsync(TimeSpan.FromSeconds(5));
		release.Set();

		result.ShouldBeFalse();
		this.VerifyLogged(LogLevel.Warning, "HangAsync");
		this.VerifyLogged(LogLevel.Warning, "HangSync");
	}

	/// <summary>
	/// 指定したレベルで、対象名を含むログが 1 回出力されたことを検証します。
	/// </summary>
	/// <param name="level">ログレベル</param>
	/// <param name="targetName">対象名</param>
	private void VerifyLogged(LogLevel level, string targetName) {
		this._logger.Verify(x => x.Log(
			level,
			It.IsAny<EventId>(),
			It.Is<It.IsAnyType>((state, _) => $"{state}".Contains(targetName)),
			It.IsAny<Exception?>(),
			It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
	}
}