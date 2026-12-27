using MediaDeck.WebViewer.Media;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="HlsTranscodeJob"/> の単体テスト。
/// ffmpeg の代わりにシェルなどを動かすため、Windows では何もせずに終えます。
/// </summary>
public sealed class HlsTranscodeJobTests : IDisposable {
	/// <summary>
	/// 失敗して終わる偽の ffmpeg。終わったあとも、子のプロセスがエラー出力を開いたままにする。
	/// 子のプロセスは release ファイルができるか 60 秒が経つと、finished ファイルを残して終わる
	/// </summary>
	private const string FailingFFmpegScript = """
		echo "invalid data" >&2
		(
			i=0
			while [ ! -f "$1/release" ] && [ "$i" -lt 600 ]; do
				sleep 0.1
				i=$((i + 1))
			done
			: > "$1/finished"
		) > /dev/null &
		exit 1
		""";

	private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeckHlsJobTest_{Guid.NewGuid():N}");

	/// <summary>
	/// テストで使う一時フォルダーを作成します。
	/// </summary>
	public HlsTranscodeJobTests() {
		Directory.CreateDirectory(this._tempDirectory);
	}

	/// <inheritdoc />
	public void Dispose() {
		try {
			Directory.Delete(this._tempDirectory, true);
		} catch (IOException) {
			// 後片付けの失敗はテスト結果に影響させない
		}
	}

	/// <summary>
	/// ffmpeg が終わったら、エラー出力を最後まで受け取っていなくても、状態の参照がすぐに戻ることを検証します。
	/// 状態は <see cref="HlsTranscoder"/> のロックの中で参照するため、ここで待つとすべての動画の要求が止まります。
	/// エラー出力は、最後まで受け取ってからログに残すことも検証します。
	/// </summary>
	[Fact]
	public async Task IsRunning_ExitedWhileErrorOutputIsOpen_ReturnsWithoutWaiting() {
		if (OperatingSystem.IsWindows()) {
			return;
		}
		var scriptPath = Path.Combine(this._tempDirectory, "fake-ffmpeg.sh");
		await File.WriteAllTextAsync(scriptPath, FailingFFmpegScript.ReplaceLineEndings("\n"));
		var logger = new CaptureLogger();
		using var job = HlsTranscodeJob.Start("/bin/sh", [scriptPath, this._tempDirectory], this._tempDirectory, 0, HlsVideoEncoder.Software, TimeProvider.System, logger);

		SpinWait.SpinUntil(() => !job.IsRunning, TestTimeouts.Wait).ShouldBeTrue();

		File.Exists(Path.Combine(this._tempDirectory, "finished")).ShouldBeFalse();
		job.HasFailed.ShouldBeTrue();
		logger.Warning.IsCompleted.ShouldBeFalse();

		await File.WriteAllTextAsync(Path.Combine(this._tempDirectory, "release"), string.Empty);
		(await logger.Warning.WaitAsync(TestTimeouts.Wait)).ShouldContain("invalid data");
	}

	/// <summary>
	/// 変換の途中で破棄したとき、ffmpeg が終わるのを待つ処理も終わり、警告を残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task Dispose_WhileRunning_StopsWaiting() {
		if (OperatingSystem.IsWindows()) {
			return;
		}
		var logger = new CaptureLogger();
		var job = HlsTranscodeJob.Start("/bin/sleep", ["60"], this._tempDirectory, 0, HlsVideoEncoder.Software, TimeProvider.System, logger);

		job.Dispose();

		await job.FailureLogging.WaitAsync(TestTimeouts.Wait);
		logger.Warning.IsCompleted.ShouldBeFalse();
	}

	/// <summary>
	/// 最初の警告を取り出すロガー
	/// </summary>
	private sealed class CaptureLogger : ILogger {
		private readonly TaskCompletionSource<string> _warning = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>
		/// 最初の警告の文章
		/// </summary>
		public Task<string> Warning {
			get {
				return this._warning.Task;
			}
		}

		/// <inheritdoc />
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull {
			return null;
		}

		/// <inheritdoc />
		public bool IsEnabled(LogLevel logLevel) {
			return true;
		}

		/// <inheritdoc />
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) {
			if (logLevel == LogLevel.Warning) {
				this._warning.TrySetResult(formatter(state, exception));
			}
		}
	}
}