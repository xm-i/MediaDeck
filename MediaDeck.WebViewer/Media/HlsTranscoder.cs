using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using FFMpegCore;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Stores.Config.Model;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ブラウザで再生できない形式の動画（MKV / WMV / AVI 等）を、HLS のセグメント（H.264 / AAC の MPEG-TS）に変換しながら配信するクラス
/// </summary>
/// <remarks>
/// <para>
/// セグメントは要求されてから変換します。要求された位置から最後まで変換する ffmpeg を 1 本の動画につき 1 つ動かし、
/// 変換中の位置から離れた位置が要求された場合（シーク）は、その位置から変換をやり直します。
/// </para>
/// <para>
/// PC の負荷とディスクの使用量を抑えるため、同時に変換する動画の数を制限し、再生位置から離れすぎた変換や要求のなくなった変換は止め、
/// 再生位置より前の古いセグメントは削除します。セグメントはサーバーの開始・停止時にすべて削除します。
/// </para>
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class HlsTranscoder : ServiceBase {
	/// <summary>
	/// 一時フォルダー内のキャッシュフォルダー名
	/// </summary>
	private const string CacheFolderName = "web-viewer-hls";

	private readonly PathConfigModel _pathConfig;
	private readonly ILogger<HlsTranscoder> _logger;
	private readonly HlsTranscoderOptions _options;
	private readonly string? _ffmpegPath;
	private readonly Lock _lock = new();
	private readonly Dictionary<string, HlsItemCache> _items = new(StringComparer.OrdinalIgnoreCase);
	private readonly ConcurrentDictionary<string, Lazy<Task<HlsMediaInfo?>>> _mediaInfo = new(StringComparer.OrdinalIgnoreCase);
	private Lazy<Task<HlsVideoEncoder?>> _encoder;
	private int _jobSequence;

	/// <summary>
	/// <see cref="HlsTranscoder"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パス設定</param>
	/// <param name="logger">ロガー</param>
	public HlsTranscoder(PathConfigModel pathConfig, ILogger<HlsTranscoder> logger) : this(pathConfig, logger, HlsTranscoderOptions.Default, null) {
	}

	/// <summary>
	/// 上限と待ち時間を指定して、<see cref="HlsTranscoder"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パス設定</param>
	/// <param name="logger">ロガー</param>
	/// <param name="options">上限と待ち時間の設定</param>
	/// <param name="ffmpegPath">ffmpeg のパス。<c>null</c> の場合はアプリに同梱した ffmpeg（FFMpegCore の設定）を使う</param>
	internal HlsTranscoder(PathConfigModel pathConfig, ILogger<HlsTranscoder> logger, HlsTranscoderOptions options, string? ffmpegPath) {
		this._pathConfig = pathConfig;
		this._logger = logger;
		this._options = options;
		this._ffmpegPath = ffmpegPath;
		this._encoder = this.CreateEncoderDetection();
		Observable.Interval(options.MaintenanceInterval)
			.Subscribe(_ => this.RunMaintenance())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// セグメントを保存するフォルダー
	/// </summary>
	public string CacheDirectory {
		get {
			return Path.Combine(this._pathConfig.TemporaryFolderPath.Value, CacheFolderName);
		}
	}

	/// <summary>
	/// この PC で使える H.264 エンコーダーを取得します。初回はエンコーダーを順に試すため時間がかかります。
	/// </summary>
	/// <param name="cancellationToken">待機をやめるためのキャンセルトークン（確認自体は続ける）</param>
	/// <returns>エンコーダー。ffmpeg がない場合や使えるエンコーダーがない場合は <c>null</c></returns>
	public Task<HlsVideoEncoder?> GetEncoderAsync(CancellationToken cancellationToken) {
		Lazy<Task<HlsVideoEncoder?>> encoder;
		lock (this._lock) {
			encoder = this._encoder;
		}
		return encoder.Value.WaitAsync(cancellationToken);
	}

	/// <summary>
	/// 変換しながら再生するために必要な動画の情報を取得します。
	/// </summary>
	/// <param name="record">動画のメディアアイテム</param>
	/// <param name="cancellationToken">待機をやめるためのキャンセルトークン（解析自体は続ける）</param>
	/// <returns>動画の情報。解析できない場合や映像がない場合は <c>null</c></returns>
	public Task<HlsMediaInfo?> GetMediaInfoAsync(WebViewerMediaRecord record, CancellationToken cancellationToken) {
		var info = this._mediaInfo.GetOrAdd(
			CreateCacheKey(record),
			_ => new Lazy<Task<HlsMediaInfo?>>(() => Task.Run(() => this.ProbeMediaInfoAsync(record), CancellationToken.None)));
		return info.Value.WaitAsync(cancellationToken);
	}

	/// <summary>
	/// 変換したセグメントのパスを取得します。まだ変換していない場合は、変換して書き出されるまで待ちます。
	/// </summary>
	/// <param name="record">動画のメディアアイテム</param>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>セグメントのパス。範囲外の場合や、変換できなかった場合は <c>null</c></returns>
	/// <exception cref="TimeoutException">変換が時間内に終わらなかった場合</exception>
	public async Task<string?> GetSegmentPathAsync(WebViewerMediaRecord record, int segmentIndex, CancellationToken cancellationToken) {
		var mediaInfo = await this.GetMediaInfoAsync(record, cancellationToken).ConfigureAwait(false);
		if (mediaInfo == null || segmentIndex < 0 || segmentIndex >= HlsPlaylist.GetSegmentCount(mediaInfo.DurationSeconds)) {
			return null;
		}
		var encoder = await this.GetEncoderAsync(cancellationToken).ConfigureAwait(false);
		if (encoder == null) {
			return null;
		}

		var key = CreateCacheKey(record);
		var startTimestamp = Stopwatch.GetTimestamp();
		var restarts = 0;
		while (true) {
			lock (this._lock) {
				this.ThrowIfDisposed();
				var item = this.GetOrAddItem(key);
				item.MarkRequested(segmentIndex);
				if (item.FindSegment(segmentIndex) is { } path) {
					return path;
				}
				switch (this.DecideNextAction(item, segmentIndex, restarts)) {
					case SegmentWaitAction.Wait:
						break;
					case SegmentWaitAction.Start:
						restarts++;
						this.StartJob(item, record, mediaInfo, encoder, segmentIndex);
						break;
					default:
						return null;
				}
			}
			if (Stopwatch.GetElapsedTime(startTimestamp) > this._options.SegmentTimeout) {
				throw new TimeoutException($"The HLS segment was not transcoded in time. MediaItemId={record.Id}, Segment={segmentIndex}");
			}
			await Task.Delay(this._options.PollInterval, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// すべての変換を止め、セグメントと解析結果を削除します。サーバーの開始・停止時に呼び出します。
	/// </summary>
	public void ClearCache() {
		lock (this._lock) {
			this.StopAllJobs();
			this._mediaInfo.Clear();
			// GPU のドライバーの更新などで使えるエンコーダーが変わることがあるため、次の開始時に確認し直す
			this._encoder = this.CreateEncoderDetection();
		}
		HlsItemCache.TryDeleteDirectory(this.CacheDirectory);
	}

	/// <summary>
	/// 長く要求のない変換や、再生位置から離れすぎた変換を止め、古いセグメントを削除します。
	/// </summary>
	internal void RunMaintenance() {
		try {
			lock (this._lock) {
				if (this.DisposeState != DisposeState.NotDisposed) {
					return;
				}
				foreach (var item in this._items.Values.ToList()) {
					this.MaintainItem(item);
				}
			}
		} catch (Exception ex) {
			// 定期処理を止めないよう、ログに残して続ける
			this._logger.LogWarning(ex, "Web ビューアの動画の変換の整理中にエラーが発生しました。");
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			lock (this._lock) {
				this.StopAllJobs();
			}
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// キャッシュのキーを生成します。元のファイルの更新日時とサイズを含め、更新された場合に別のキーになるようにします。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <returns>キー</returns>
	internal static string CreateCacheKey(WebViewerMediaRecord record) {
		return string.Create(CultureInfo.InvariantCulture, $"{record.Id}-{record.ModifiedTime.Ticks:x}-{record.FileSize:x}");
	}

	/// <summary>
	/// セグメントがまだない場合に、変換を待つか、変換を始めるか、あきらめるかを判断します。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="item">動画の変換の状態</param>
	/// <param name="segmentIndex">要求されたセグメントの番号</param>
	/// <param name="restarts">この要求の中で変換を始めた回数</param>
	/// <returns>次に行うこと</returns>
	private SegmentWaitAction DecideNextAction(HlsItemCache item, int segmentIndex, int restarts) {
		if (item.CurrentJob is { } job) {
			var lastCompleted = job.GetLastCompletedSegment();
			if (job.IsRunning) {
				// 変換中の位置の少し先までは、変換をやり直すより待つほうが早い
				if (job.StartSegment <= segmentIndex && segmentIndex <= lastCompleted + this._options.RestartDistance) {
					return SegmentWaitAction.Wait;
				}
			} else if (!job.WasStopped && job.StartSegment <= segmentIndex && segmentIndex == lastCompleted + 1) {
				// 次に書き出すはずだったセグメントを書き出さずに終わった（動画の終わりに達した、または変換に失敗した）
				return SegmentWaitAction.GiveUp;
			}
		}
		return restarts < this._options.MaxRestartsPerRequest ? SegmentWaitAction.Start : SegmentWaitAction.GiveUp;
	}

	/// <summary>
	/// 指定したセグメントから変換を始めます。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="item">動画の変換の状態</param>
	/// <param name="record">動画のメディアアイテム</param>
	/// <param name="mediaInfo">動画の情報</param>
	/// <param name="encoder">使うエンコーダー</param>
	/// <param name="segmentIndex">変換を始めるセグメントの番号</param>
	private void StartJob(HlsItemCache item, WebViewerMediaRecord record, HlsMediaInfo mediaInfo, HlsVideoEncoder encoder, int segmentIndex) {
		item.CurrentJob?.Stop();
		this.StopJobsOverLimit(item);
		var outputDirectory = Path.Combine(item.Directory, (++this._jobSequence).ToString(CultureInfo.InvariantCulture));
		var arguments = HlsTranscodeArguments.CreateTranscodeArguments(record.FilePath, outputDirectory, segmentIndex, mediaInfo, encoder);
		var job = HlsTranscodeJob.Start(this.GetFFmpegPath(), arguments, outputDirectory, segmentIndex, this._logger);
		item.AddJob(job);
		this._logger.LogDebug("Web ビューア向けの動画の変換を開始しました。MediaItemId={MediaItemId}, Segment={Segment}, Encoder={Encoder}", record.Id, segmentIndex, encoder.Name);
	}

	/// <summary>
	/// 同時に変換する動画の数が上限に達している場合は、最も長く要求のない動画の変換を止めます。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="startingItem">これから変換を始める動画（止める対象から除く）</param>
	private void StopJobsOverLimit(HlsItemCache startingItem) {
		var running = this._items.Values
			.Where(x => x != startingItem && x.IsRunning)
			.OrderBy(x => x.LastAccessTimestamp)
			.ToList();
		var stopCount = running.Count - (this._options.MaxRunningJobs - 1);
		foreach (var item in running.Take(Math.Max(stopCount, 0))) {
			item.CurrentJob?.Stop();
		}
	}

	/// <summary>
	/// 1 本の動画について、不要な変換を止め、古いセグメントを削除します。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="item">動画の変換の状態</param>
	private void MaintainItem(HlsItemCache item) {
		var idleTime = item.GetIdleTime();
		if (item.CurrentJob is { IsRunning: true } job) {
			if (idleTime > this._options.IdleTimeout
				|| job.GetLastCompletedSegment() - item.LastRequestedSegment >= this._options.MaxSegmentsAhead) {
				job.Stop();
			}
		}
		if (!item.IsRunning && idleTime > this._options.ItemRetention) {
			item.Dispose();
			HlsItemCache.TryDeleteDirectory(item.Directory);
			this._items.Remove(item.Key);
			return;
		}
		item.PruneSegments(this._options.KeepSegmentsBehind);
	}

	/// <summary>
	/// 動画の変換の状態を取得します。ない場合は作成します。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="key">キャッシュのキー</param>
	/// <returns>動画の変換の状態</returns>
	private HlsItemCache GetOrAddItem(string key) {
		if (this._items.TryGetValue(key, out var existing)) {
			return existing;
		}
		var item = new HlsItemCache(key, Path.Combine(this.CacheDirectory, key));
		this._items.Add(key, item);
		return item;
	}

	/// <summary>
	/// すべての変換を止めます。<see cref="_lock"/> を取得した状態で呼び出します。
	/// </summary>
	private void StopAllJobs() {
		foreach (var item in this._items.Values) {
			item.Dispose();
		}
		this._items.Clear();
	}

	/// <summary>
	/// 破棄済みの場合は例外をスローします。
	/// </summary>
	/// <exception cref="ObjectDisposedException">破棄済みの場合</exception>
	private void ThrowIfDisposed() {
		ObjectDisposedException.ThrowIf(this.DisposeState != DisposeState.NotDisposed, this);
	}

	/// <summary>
	/// ffmpeg のパスを取得します。
	/// </summary>
	/// <returns>パス</returns>
	private string GetFFmpegPath() {
		return this._ffmpegPath ?? GlobalFFOptions.GetFFMpegBinaryPath();
	}

	/// <summary>
	/// 使えるエンコーダーを一度だけ確認する処理を作成します。
	/// </summary>
	/// <returns>確認の処理</returns>
	private Lazy<Task<HlsVideoEncoder?>> CreateEncoderDetection() {
		return new Lazy<Task<HlsVideoEncoder?>>(() => Task.Run(this.DetectEncoderAsync));
	}

	/// <summary>
	/// エンコーダーの候補を順に試し、最初に使えたものを返します。
	/// </summary>
	/// <returns>エンコーダー。使えるものがない場合は <c>null</c></returns>
	private async Task<HlsVideoEncoder?> DetectEncoderAsync() {
		foreach (var encoder in HlsVideoEncoder.Candidates) {
			try {
				if (await this.CanUseEncoderAsync(encoder).ConfigureAwait(false)) {
					this._logger.LogInformation("Web ビューアの動画の変換に {Encoder} を使います。", encoder.Name);
					return encoder;
				}
			} catch (Win32Exception ex) {
				this._logger.LogWarning(ex, "ffmpeg を起動できないため、Web ビューアで動画を変換しながら再生できません。");
				return null;
			}
		}
		this._logger.LogWarning("H.264 のエンコーダーが見つからないため、Web ビューアで動画を変換しながら再生できません。");
		return null;
	}

	/// <summary>
	/// 短い映像を実際に変換して、エンコーダーがこの PC で使えるかどうかを確かめます。
	/// </summary>
	/// <param name="encoder">確かめるエンコーダー</param>
	/// <returns>使える場合は true</returns>
	/// <exception cref="Win32Exception">ffmpeg を起動できなかった場合</exception>
	private async Task<bool> CanUseEncoderAsync(HlsVideoEncoder encoder) {
		using var process = HlsTranscodeJob.CreateProcess(this.GetFFmpegPath(), HlsTranscodeArguments.CreateEncoderProbeArguments(encoder));
		process.Start();
		// エラー出力のバッファーが詰まって終了できなくならないよう、読み捨てる
		var errorOutput = process.StandardError.ReadToEndAsync();
		using var timeout = new CancellationTokenSource(this._options.ProbeTimeout);
		try {
			await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
		} catch (OperationCanceledException) {
			try {
				process.Kill(true);
			} catch (InvalidOperationException) {
				// すでに終了している
			}
			this._logger.LogDebug("エンコーダー {Encoder} の確認が時間内に終わりませんでした。", encoder.Name);
			return false;
		}
		if (process.ExitCode != 0) {
			this._logger.LogDebug("エンコーダー {Encoder} は使えません。{Errors}", encoder.Name, await errorOutput.ConfigureAwait(false));
			return false;
		}
		return true;
	}

	/// <summary>
	/// ffprobe で動画を解析します。
	/// </summary>
	/// <param name="record">動画のメディアアイテム</param>
	/// <returns>動画の情報。解析できない場合や映像がない場合は <c>null</c></returns>
	private async Task<HlsMediaInfo?> ProbeMediaInfoAsync(WebViewerMediaRecord record) {
		try {
			var analysis = await TimeoutUtility.RunAsync(
				token => FFProbe.AnalyseAsync(record.FilePath, cancellationToken: token),
				this._options.ProbeTimeout,
				$"ffprobe ({record.FilePath})").ConfigureAwait(false);
			if (analysis.PrimaryVideoStream is not { } video) {
				return null;
			}
			var duration = analysis.Duration.TotalSeconds;
			if (!(duration > 0)) {
				duration = record.Duration ?? 0;
			}
			if (HlsPlaylist.GetSegmentCount(duration) == 0) {
				return null;
			}
			return new HlsMediaInfo(duration, video.AverageFrameRate);
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Web ビューア向けに動画を解析できませんでした。MediaItemId={MediaItemId}", record.Id);
			return null;
		}
	}

	/// <summary>
	/// セグメントがまだない場合に次に行うこと
	/// </summary>
	private enum SegmentWaitAction {
		/// <summary>
		/// 変換中のセグメントが書き出されるのを待つ
		/// </summary>
		Wait,

		/// <summary>
		/// 要求された位置から変換を始める
		/// </summary>
		Start,

		/// <summary>
		/// 変換できないため、あきらめる
		/// </summary>
		GiveUp
	}
}