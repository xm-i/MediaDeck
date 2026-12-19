using System.Diagnostics;
using System.Globalization;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 1 本の動画の変換の状態（変換のプロセスと、書き出したセグメント）
/// </summary>
/// <remarks>
/// 状態の参照と変更は <see cref="HlsTranscoder"/> のロックの中で行います。
/// </remarks>
/// <param name="key">キャッシュのキー（メディアアイテム ID・更新日時・サイズ）</param>
/// <param name="directory">セグメントを保存するフォルダー</param>
internal sealed class HlsItemCache(string key, string directory) : IDisposable {
	private readonly List<HlsTranscodeJob> _jobs = [];

	/// <summary>
	/// キャッシュのキー
	/// </summary>
	public string Key {
		get;
	} = key;

	/// <summary>
	/// セグメントを保存するフォルダー（変換ごとのフォルダーの親）
	/// </summary>
	public string Directory {
		get;
	} = directory;

	/// <summary>
	/// 最後に要求されたセグメントの番号
	/// </summary>
	public int LastRequestedSegment {
		get;
		private set;
	}

	/// <summary>
	/// 最後に要求された時刻（<see cref="Stopwatch.GetTimestamp"/> の値）
	/// </summary>
	public long LastAccessTimestamp {
		get;
		private set;
	} = Stopwatch.GetTimestamp();

	/// <summary>
	/// 最後に開始した変換。まだ変換していない場合は <c>null</c>
	/// </summary>
	public HlsTranscodeJob? CurrentJob {
		get {
			return this._jobs.Count == 0 ? null : this._jobs[^1];
		}
	}

	/// <summary>
	/// 変換が続いているかどうか
	/// </summary>
	public bool IsRunning {
		get {
			return this.CurrentJob?.IsRunning == true;
		}
	}

	/// <summary>
	/// セグメントが要求されたことを記録します。
	/// </summary>
	/// <param name="segmentIndex">要求されたセグメントの番号</param>
	public void MarkRequested(int segmentIndex) {
		this.LastRequestedSegment = segmentIndex;
		this.LastAccessTimestamp = Stopwatch.GetTimestamp();
	}

	/// <summary>
	/// 最後に要求されてからの時間を取得します。
	/// </summary>
	/// <returns>経過時間</returns>
	public TimeSpan GetIdleTime() {
		return Stopwatch.GetElapsedTime(this.LastAccessTimestamp);
	}

	/// <summary>
	/// 変換を追加します。それまでの変換は止め、書き出したセグメントは引き続き配信に使います。
	/// </summary>
	/// <param name="job">開始した変換</param>
	public void AddJob(HlsTranscodeJob job) {
		this.CurrentJob?.Stop();
		this._jobs.Add(job);
	}

	/// <summary>
	/// 書き出し済みのセグメントを、新しい変換から順に探します。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>セグメントのパス。まだない場合は <c>null</c></returns>
	public string? FindSegment(int segmentIndex) {
		for (var i = this._jobs.Count - 1; i >= 0; i--) {
			var job = this._jobs[i];
			if (job.StartSegment > segmentIndex) {
				continue;
			}
			var path = job.GetSegmentPath(segmentIndex);
			if (File.Exists(path)) {
				return path;
			}
		}
		return null;
	}

	/// <summary>
	/// 最後に要求された位置より前の古いセグメントを削除し、セグメントが残っていない終了済みの変換を片付けます。
	/// </summary>
	/// <param name="keepSegmentsBehind">最後に要求された位置より前に残すセグメントの数</param>
	public void PruneSegments(int keepSegmentsBehind) {
		var threshold = this.LastRequestedSegment - keepSegmentsBehind;
		for (var i = this._jobs.Count - 1; i >= 0; i--) {
			var job = this._jobs[i];
			var remaining = 0;
			foreach (var path in EnumerateSegmentFiles(job.OutputDirectory)) {
				if (TryGetSegmentIndex(path, out var index) && index < threshold) {
					TryDeleteFile(path);
				} else {
					remaining++;
				}
			}
			if (remaining == 0 && !job.IsRunning && job != this.CurrentJob) {
				job.Dispose();
				TryDeleteDirectory(job.OutputDirectory);
				this._jobs.RemoveAt(i);
			}
		}
	}

	/// <summary>
	/// すべての変換を止めます。
	/// </summary>
	public void Dispose() {
		foreach (var job in this._jobs) {
			job.Dispose();
		}
		this._jobs.Clear();
	}

	/// <summary>
	/// セグメントのファイル名から番号を取り出します。
	/// </summary>
	/// <param name="path">セグメントのパス</param>
	/// <param name="segmentIndex">番号</param>
	/// <returns>取り出せた場合は true</returns>
	internal static bool TryGetSegmentIndex(string path, out int segmentIndex) {
		return int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out segmentIndex);
	}

	/// <summary>
	/// フォルダー内のセグメントのファイルを列挙します。
	/// </summary>
	/// <param name="directory">フォルダー</param>
	/// <returns>セグメントのパス</returns>
	private static IEnumerable<string> EnumerateSegmentFiles(string directory) {
		try {
			return System.IO.Directory.Exists(directory) ? System.IO.Directory.GetFiles(directory, "*.ts") : [];
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return [];
		}
	}

	/// <summary>
	/// ファイルを削除します。配信中で削除できない場合は、次の機会に削除します。
	/// </summary>
	/// <param name="path">パス</param>
	private static void TryDeleteFile(string path) {
		try {
			File.Delete(path);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// 配信中のファイルは削除できないため、次の機会に削除する
		}
	}

	/// <summary>
	/// フォルダーを削除します。削除できない場合は、サーバーの停止時に削除します。
	/// </summary>
	/// <param name="directory">フォルダー</param>
	internal static void TryDeleteDirectory(string directory) {
		try {
			if (System.IO.Directory.Exists(directory)) {
				System.IO.Directory.Delete(directory, true);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// 配信中のファイルがある場合は、サーバーの停止時に削除する
		}
	}
}