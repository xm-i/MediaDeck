using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// 実際の ffmpeg を使うテストのためのヘルパー。PATH に ffmpeg / ffprobe がない環境では、テストを何もせずに終えるために使います。
/// GitHub Actions では、何も確かめないまま成功にならないよう、テストを失敗にします。
/// </summary>
internal static class FFmpegTestMedia {
	/// <summary>
	/// ffmpeg / ffprobe が使えるかどうか（初回だけ確認する）
	/// </summary>
	private static readonly Lazy<bool> Available = new(() => CanRun("ffmpeg") && CanRun("ffprobe"));

	/// <summary>
	/// ffmpeg / ffprobe が使えるかどうか。GitHub Actions で使えない場合は例外をスローします。
	/// </summary>
	public static bool IsAvailable {
		get {
			if (!Available.Value && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") {
				throw new InvalidOperationException("ffmpeg / ffprobe がないため、動画を変換するテストを実行できません。ワークフローで tools/setup-ffmpeg.sh を実行してください。");
			}
			return Available.Value;
		}
	}

	/// <summary>
	/// テスト用の映像と音声を持つ MKV（MPEG-4 Part 2 / AAC）を作成します。
	/// </summary>
	/// <param name="path">保存先</param>
	/// <param name="durationSeconds">長さ（秒）</param>
	/// <returns>処理を表すタスク</returns>
	public static async Task CreateMkvAsync(string path, int durationSeconds) {
		var duration = durationSeconds.ToString(CultureInfo.InvariantCulture);
		await RunAsync("ffmpeg",
			"-hide_banner", "-loglevel", "error", "-y",
			"-f", "lavfi", "-i", $"testsrc=s=320x240:r=25:d={duration}",
			"-f", "lavfi", "-i", $"sine=frequency=440:d={duration}",
			"-c:v", "mpeg4", "-c:a", "aac", "-shortest", path);
	}

	/// <summary>
	/// 映像と音声の長さや、フレームレートを指定して、テスト用の MKV（MPEG-4 Part 2 / AAC）を作成します。
	/// </summary>
	/// <param name="path">保存先</param>
	/// <param name="videoSeconds">映像の長さ（秒）</param>
	/// <param name="audioSeconds">音声の長さ（秒）</param>
	/// <param name="frameRate">フレームレート（ffmpeg の書式。1 秒に 1 枚より少ない場合は「1/20」など）</param>
	/// <returns>処理を表すタスク</returns>
	public static async Task CreateMkvAsync(string path, double videoSeconds, double audioSeconds, string frameRate) {
		await RunAsync("ffmpeg",
			"-hide_banner", "-loglevel", "error", "-y",
			"-f", "lavfi", "-i", string.Create(CultureInfo.InvariantCulture, $"testsrc=s=320x240:r={frameRate}:d={videoSeconds}"),
			"-f", "lavfi", "-i", string.Create(CultureInfo.InvariantCulture, $"sine=frequency=440:d={audioSeconds}"),
			"-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", path);
	}

	/// <summary>
	/// 動画を変換せずに繰り返しつなげて、長い動画を短時間で作成します。
	/// </summary>
	/// <param name="sourcePath">元の動画のパス</param>
	/// <param name="path">保存先</param>
	/// <param name="count">繰り返す回数</param>
	/// <returns>処理を表すタスク</returns>
	public static async Task CreateRepeatedAsync(string sourcePath, string path, int count) {
		await RunAsync("ffmpeg",
			"-hide_banner", "-loglevel", "error", "-y",
			"-stream_loop", (count - 1).ToString(CultureInfo.InvariantCulture), "-i", sourcePath,
			"-c", "copy", path);
	}

	/// <summary>
	/// ffprobe で、ファイルの最初のタイムスタンプ（秒）を取得します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <returns>最初のタイムスタンプ（秒）</returns>
	public static async Task<double> GetStartTimeAsync(string path) {
		var output = await RunAsync("ffprobe", "-v", "error", "-show_entries", "format=start_time", "-of", "csv=p=0", path);
		return double.Parse(output.Trim(), CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// プログラムを実行し、標準出力を返します。失敗した場合や、時間内に終わらない場合は例外をスローします。
	/// </summary>
	/// <param name="fileName">プログラム</param>
	/// <param name="arguments">引数</param>
	/// <returns>標準出力</returns>
	private static async Task<string> RunAsync(string fileName, params string[] arguments) {
		var startInfo = new ProcessStartInfo(fileName) {
			UseShellExecute = false,
			// ffmpeg はキー入力でも操作できるため、テストを動かしている端末の入力を渡さない
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
		};
		foreach (var argument in arguments) {
			startInfo.ArgumentList.Add(argument);
		}
		using var process = Process.Start(startInfo)!;
		process.StandardInput.Close();
		var output = process.StandardOutput.ReadToEndAsync();
		var error = process.StandardError.ReadToEndAsync();
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		try {
			await process.WaitForExitAsync(timeout.Token);
		} catch (OperationCanceledException) {
			try {
				process.Kill(true);
			} catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) {
				// ちょうど終わった場合などは、止められなくても時間切れを知らせる
			}
			throw new TimeoutException($"{fileName} が時間内に終わりませんでした: {string.Join(' ', arguments)}");
		}
		if (process.ExitCode != 0) {
			throw new InvalidOperationException($"{fileName} が失敗しました（終了コード {process.ExitCode}）: {await error}");
		}
		return await output;
	}

	/// <summary>
	/// プログラムを起動できるかどうかを確かめます。
	/// </summary>
	/// <param name="fileName">プログラム</param>
	/// <returns>起動できた場合は true</returns>
	private static bool CanRun(string fileName) {
		try {
			using var process = Process.Start(new ProcessStartInfo(fileName, "-version") {
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
			})!;
			process.StandardOutput.ReadToEnd();
			process.WaitForExit();
			return process.ExitCode == 0;
		} catch (Win32Exception) {
			return false;
		}
	}
}