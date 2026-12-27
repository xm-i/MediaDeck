using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 1 本の動画を、指定したセグメントから最後まで HLS のセグメントに変換する ffmpeg のプロセス
/// </summary>
/// <remarks>
/// 変換ごとに専用のフォルダーへ書き出します。シークで変換をやり直した場合に、配信中のセグメントを別のプロセスが上書きしないようにするためです。
/// 状態の参照と変更は <see cref="HlsTranscoder"/> のロックの中で行います。
/// </remarks>
internal sealed class HlsTranscodeJob : IDisposable {
	/// <summary>
	/// ログに残すエラー出力の行数の上限
	/// </summary>
	private const int MaxErrorLines = 20;

	private readonly Process _process;
	private readonly ILogger _logger;
	private readonly Queue<string> _errorLines = new();
	private readonly Lock _errorLinesLock = new();
	private readonly CancellationTokenSource _disposeCancellation = new();
	private int _nextSegment;
	private volatile bool _stopped;
	private readonly TimeProvider _timeProvider;
	private readonly long _startTimestamp;

	/// <summary>
	/// <see cref="HlsTranscodeJob"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="process">開始前の ffmpeg のプロセス</param>
	/// <param name="outputDirectory">セグメントの出力先のフォルダー</param>
	/// <param name="startSegment">変換を始めるセグメントの番号</param>
	/// <param name="encoder">使うエンコーダー</param>
	/// <param name="timeProvider">時刻の提供元</param>
	/// <param name="logger">ロガー</param>
	private HlsTranscodeJob(Process process, string outputDirectory, int startSegment, HlsVideoEncoder encoder, TimeProvider timeProvider, ILogger logger) {
		this._process = process;
		this._timeProvider = timeProvider;
		this._startTimestamp = timeProvider.GetTimestamp();
		this._logger = logger;
		this.OutputDirectory = outputDirectory;
		this.StartSegment = startSegment;
		this.Encoder = encoder;
		this._nextSegment = startSegment;
		this.Positions = new HlsRequestedPositions(timeProvider);
	}

	/// <summary>
	/// セグメントの出力先のフォルダー
	/// </summary>
	public string OutputDirectory {
		get;
	}

	/// <summary>
	/// 変換を始めたセグメントの番号
	/// </summary>
	public int StartSegment {
		get;
	}

	/// <summary>
	/// この変換のセグメントを再生している位置
	/// </summary>
	public HlsRequestedPositions Positions {
		get;
	}

	/// <summary>
	/// 変換が続いているかどうか
	/// </summary>
	public bool IsRunning {
		get {
			if (this._stopped) {
				return false;
			}
			try {
				return !this._process.HasExited;
			} catch (InvalidOperationException) {
				return false;
			}
		}
	}

	/// <summary>
	/// <see cref="Stop"/> で止められたかどうか（最後まで変換して終わった場合や、失敗して終わった場合は false）
	/// </summary>
	public bool WasStopped {
		get {
			return this._stopped;
		}
	}

	/// <summary>
	/// 変換に使っているエンコーダー
	/// </summary>
	public HlsVideoEncoder Encoder {
		get;
	}

	/// <summary>
	/// 止められたのではなく、失敗して終わったかどうか
	/// </summary>
	public bool HasFailed {
		get {
			if (this._stopped) {
				return false;
			}
			try {
				return this._process.HasExited && this._process.ExitCode != 0;
			} catch (InvalidOperationException) {
				return false;
			}
		}
	}

	/// <summary>
	/// ffmpeg が終わるのを待ち、失敗していた場合にログへ残す処理。破棄した場合は、ffmpeg が終わっていなくても完了する
	/// </summary>
	public Task FailureLogging {
		get;
		private set;
	} = Task.CompletedTask;

	/// <summary>
	/// 変換を始めてからの経過時間を取得します。
	/// </summary>
	/// <returns>経過時間</returns>
	public TimeSpan GetElapsedTime() {
		return this._timeProvider.GetElapsedTime(this._startTimestamp);
	}

	/// <summary>
	/// ffmpeg を開始します。
	/// </summary>
	/// <param name="ffmpegPath">ffmpeg のパス</param>
	/// <param name="arguments">引数</param>
	/// <param name="outputDirectory">セグメントの出力先のフォルダー</param>
	/// <param name="startSegment">変換を始めるセグメントの番号</param>
	/// <param name="encoder">引数で指定しているエンコーダー</param>
	/// <param name="timeProvider">時刻の提供元</param>
	/// <param name="logger">ロガー</param>
	/// <returns>開始した変換</returns>
	/// <exception cref="Win32Exception">ffmpeg を起動できなかった場合</exception>
	public static HlsTranscodeJob Start(string ffmpegPath, IReadOnlyList<string> arguments, string outputDirectory, int startSegment, HlsVideoEncoder encoder, TimeProvider timeProvider, ILogger logger) {
		Directory.CreateDirectory(outputDirectory);
		var process = CreateProcess(ffmpegPath, arguments);
		var job = new HlsTranscodeJob(process, outputDirectory, startSegment, encoder, timeProvider, logger);
		process.ErrorDataReceived += job.OnErrorDataReceived;
		try {
			process.Start();
			process.BeginErrorReadLine();
		} catch {
			job.Dispose();
			throw;
		}
		job.FailureLogging = job.LogFailureAsync();
		return job;
	}

	/// <summary>
	/// ffmpeg を起動するプロセスを作成します。引数はシェルを通さずに渡します。
	/// </summary>
	/// <param name="ffmpegPath">ffmpeg のパス</param>
	/// <param name="arguments">引数</param>
	/// <returns>開始前のプロセス</returns>
	public static Process CreateProcess(string ffmpegPath, IReadOnlyList<string> arguments) {
		var startInfo = new ProcessStartInfo(ffmpegPath) {
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardError = true,
			RedirectStandardOutput = false,
			RedirectStandardInput = false,
		};
		foreach (var argument in arguments) {
			startInfo.ArgumentList.Add(argument);
		}
		return new Process { StartInfo = startInfo };
	}

	/// <summary>
	/// セグメントのパスを取得します。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>パス</returns>
	public string GetSegmentPath(int segmentIndex) {
		return Path.Combine(this.OutputDirectory, HlsTranscodeArguments.GetSegmentFileName(segmentIndex));
	}

	/// <summary>
	/// 書き出しが終わったセグメントのうち、開始位置から途切れずに続いている最後の番号を取得します。
	/// </summary>
	/// <returns>最後のセグメントの番号。まだ 1 つもない場合は <see cref="StartSegment"/> - 1</returns>
	public int GetLastCompletedSegment() {
		while (File.Exists(this.GetSegmentPath(this._nextSegment))) {
			this._nextSegment++;
		}
		return this._nextSegment - 1;
	}

	/// <summary>
	/// 指定したセグメントが、待っていればまもなく書き出されるかどうかを判定します。
	/// 書き出したあとで削除したセグメントは、この変換ではもう書き出されないため含めません。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <param name="maxDistance">変換中の位置から、待つほうが早いとみなすセグメント数</param>
	/// <returns>まもなく書き出される場合は true</returns>
	public bool WillWriteSoon(int segmentIndex, int maxDistance) {
		if (!this.IsRunning || segmentIndex < this.StartSegment) {
			return false;
		}
		var lastCompleted = this.GetLastCompletedSegment();
		return segmentIndex > lastCompleted && segmentIndex <= lastCompleted + maxDistance;
	}

	/// <summary>
	/// 次に書き出すはずだった指定のセグメントを書き出さずに、自分で終わったかどうかを判定します
	/// （動画の終わりに達した場合や、変換に失敗した場合）。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>書き出さずに終わった場合は true</returns>
	public bool EndedBefore(int segmentIndex) {
		return !this.IsRunning
			&& !this.WasStopped
			&& segmentIndex >= this.StartSegment
			&& segmentIndex == this.GetLastCompletedSegment() + 1;
	}

	/// <summary>
	/// 変換を止めます。書き出し済みのセグメントは残します。
	/// </summary>
	public void Stop() {
		this._stopped = true;
		try {
			if (!this._process.HasExited) {
				this._process.Kill(true);
			}
		} catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) {
			// すでに終了している場合は何もしない
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (this._disposeCancellation.IsCancellationRequested) {
			return;
		}
		this.Stop();
		// 終わる前にプロセスを破棄すると、終わったことが知らされず、待つ処理が完了しなくなる
		this._disposeCancellation.Cancel();
		this._disposeCancellation.Dispose();
		this._process.Dispose();
	}

	/// <summary>
	/// ffmpeg のエラー出力を、終了時にログへ残すため直近の行だけ保持します。
	/// </summary>
	/// <param name="sender">送信元</param>
	/// <param name="e">出力された行</param>
	private void OnErrorDataReceived(object sender, DataReceivedEventArgs e) {
		if (string.IsNullOrEmpty(e.Data)) {
			return;
		}
		lock (this._errorLinesLock) {
			this._errorLines.Enqueue(e.Data);
			while (this._errorLines.Count > MaxErrorLines) {
				this._errorLines.Dequeue();
			}
		}
	}

	/// <summary>
	/// ffmpeg が終わるのを待ち、失敗していた場合はエラー出力をログへ残します。
	/// </summary>
	/// <remarks>
	/// <see cref="Process.Exited"/> の処理の中で待つと、<see cref="Process.HasExited"/> を参照したスレッドが、
	/// <see cref="HlsTranscoder"/> のロックを取得したまま待つことがあり、すべての動画の要求が止まります。そのため、変換を始めたときから非同期で待ちます。
	/// </remarks>
	/// <returns>処理を表すタスク</returns>
	private async Task LogFailureAsync() {
		int exitCode;
		try {
			// エラー出力を最後まで受け取ってから参照する
			await this._process.WaitForExitAsync(this._disposeCancellation.Token).ConfigureAwait(false);
			exitCode = this._process.ExitCode;
		} catch (Exception ex) when (ex is InvalidOperationException or OperationCanceledException) {
			// 待っている間に破棄された
			return;
		}
		if (this._stopped || exitCode == 0) {
			return;
		}
		string errors;
		lock (this._errorLinesLock) {
			errors = string.Join(Environment.NewLine, this._errorLines);
		}
		this._logger.LogWarning("Web ビューア向けの動画の変換に失敗しました。ExitCode={ExitCode}, StartSegment={StartSegment}, Errors={Errors}", exitCode, this.StartSegment, errors);
	}
}