using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.WebViewer.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// 実際の ffmpeg で動画を HLS のセグメントに変換する <see cref="HlsTranscoder"/> の結合テスト。
/// ffmpeg / ffprobe が PATH にない環境では、何もせずに終えます。
/// </summary>
public sealed class HlsTranscoderTests : IAsyncLifetime {
	/// <summary>
	/// テスト用の動画の長さ（秒）
	/// </summary>
	private const int DurationSeconds = 20;

	/// <summary>
	/// mpegts の出力に ffmpeg が足すタイムスタンプのずれ（秒）の許容範囲
	/// </summary>
	private const double StartTimeTolerance = 2;

	private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeckHlsTest_{Guid.NewGuid():N}");
	private readonly PathConfigModel _pathConfig = new();
	private WebViewerMediaRecord _record = null!;

	/// <inheritdoc />
	public async Task InitializeAsync() {
		Directory.CreateDirectory(this._tempDirectory);
		this._pathConfig.TemporaryFolderPath.Value = this._tempDirectory;
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		var videoPath = Path.Combine(this._tempDirectory, "clip.mkv");
		await FFmpegTestMedia.CreateMkvAsync(videoPath, DurationSeconds);
		this._record = CreateRecord(1, videoPath);
	}

	/// <inheritdoc />
	public Task DisposeAsync() {
		try {
			Directory.Delete(this._tempDirectory, true);
		} catch (IOException) {
			// 後片付けの失敗はテスト結果に影響させない
		}
		return Task.CompletedTask;
	}

	/// <summary>
	/// 先頭のセグメントと、シークした位置のセグメントを変換でき、どちらも元の動画と同じ時刻のタイムスタンプになることを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_TranscodesFromStartAndAfterSeek() {
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(HlsTranscoderOptions.Default);

		(await transcoder.GetEncoderAsync(CancellationToken.None)).ShouldNotBeNull();
		var mediaInfo = await transcoder.GetMediaInfoAsync(this._record, CancellationToken.None);
		mediaInfo.ShouldNotBeNull();
		mediaInfo.DurationSeconds.ShouldBe(DurationSeconds, 0.5);
		mediaInfo.FrameRate.ShouldBe(25, 0.1);

		// 後ろのセグメントから要求し、先頭へ戻るシークで変換をやり直させる
		var last = await transcoder.GetSegmentPathAsync(this._record, 3, CancellationToken.None);
		var first = await transcoder.GetSegmentPathAsync(this._record, 0, CancellationToken.None);

		last.ShouldNotBeNull();
		first.ShouldNotBeNull();
		Path.GetDirectoryName(first).ShouldNotBe(Path.GetDirectoryName(last));
		var firstStart = await FFmpegTestMedia.GetStartTimeAsync(first);
		var lastStart = await FFmpegTestMedia.GetStartTimeAsync(last);
		firstStart.ShouldBeInRange(HlsTranscodeArguments.TimestampBaseSeconds, HlsTranscodeArguments.TimestampBaseSeconds + StartTimeTolerance);
		// 途中から変換し直しても、セグメントの境界は先頭から一定間隔の時刻にそろう（音声の端数のずれは 1 フレーム程度まで許す）
		(lastStart - firstStart).ShouldBe(3 * HlsPlaylist.SegmentSeconds, 0.05);
	}

	/// <summary>
	/// 範囲外のセグメントは変換せずに <c>null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_OutOfRange_ReturnsNull() {
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(HlsTranscoderOptions.Default);

		(await transcoder.GetSegmentPathAsync(this._record, -1, CancellationToken.None)).ShouldBeNull();
		(await transcoder.GetSegmentPathAsync(this._record, 4, CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// 動画として解析できないファイルは、変換しない（<c>null</c> を返す）ことを検証します。
	/// </summary>
	[Fact]
	public async Task GetMediaInfoAsync_InvalidFile_ReturnsNull() {
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		var invalidPath = Path.Combine(this._tempDirectory, "broken.mkv");
		await File.WriteAllTextAsync(invalidPath, "not a video");
		using var transcoder = this.CreateTranscoder(HlsTranscoderOptions.Default);
		var record = CreateRecord(2, invalidPath);

		(await transcoder.GetMediaInfoAsync(record, CancellationToken.None)).ShouldBeNull();
		(await transcoder.GetSegmentPathAsync(record, 0, CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// 要求がなくなった変換は止め、保持期間を過ぎたセグメントは削除し、サーバーの停止時にはすべて削除することを検証します。
	/// </summary>
	[Fact]
	public async Task Maintenance_StopsIdleJobsAndDeletesSegments() {
		if (!FFmpegTestMedia.IsAvailable) {
			return;
		}
		var options = HlsTranscoderOptions.Default with {
			IdleTimeout = TimeSpan.Zero,
			ItemRetention = TimeSpan.FromMilliseconds(1),
			// テストでは定期処理を待たず、直接呼び出す
			MaintenanceInterval = TimeSpan.FromHours(1),
		};
		using var transcoder = this.CreateTranscoder(options);
		var segment = await transcoder.GetSegmentPathAsync(this._record, 0, CancellationToken.None);
		segment.ShouldNotBeNull();

		// 要求のない変換を止め、保持期間を過ぎたフォルダーを削除する
		await Task.Delay(50);
		transcoder.RunMaintenance();

		File.Exists(segment).ShouldBeFalse();
		Directory.Exists(Path.Combine(transcoder.CacheDirectory, HlsTranscoder.CreateCacheKey(this._record))).ShouldBeFalse();

		(await transcoder.GetSegmentPathAsync(this._record, 1, CancellationToken.None)).ShouldNotBeNull();
		transcoder.ClearCache();
		Directory.Exists(transcoder.CacheDirectory).ShouldBeFalse();
	}

	/// <summary>
	/// ffmpeg を起動できない場合は、使えるエンコーダーがないものとして扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task GetEncoderAsync_WithoutFFmpeg_ReturnsNull() {
		using var transcoder = new HlsTranscoder(
			this._pathConfig,
			NullLogger<HlsTranscoder>.Instance,
			HlsTranscoderOptions.Default,
			Path.Combine(this._tempDirectory, "missing-ffmpeg"));

		(await transcoder.GetEncoderAsync(CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// テスト用の変換クラスを生成します。
	/// </summary>
	/// <param name="options">上限と待ち時間の設定</param>
	/// <returns>変換クラス</returns>
	private HlsTranscoder CreateTranscoder(HlsTranscoderOptions options) {
		return new HlsTranscoder(this._pathConfig, NullLogger<HlsTranscoder>.Instance, options, "ffmpeg");
	}

	/// <summary>
	/// テスト用のメディアアイテムの情報を生成します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="path">ファイルのパス</param>
	/// <returns>メディアアイテムの情報</returns>
	private static WebViewerMediaRecord CreateRecord(long id, string path) {
		var file = new FileInfo(path);
		return new WebViewerMediaRecord(id, MediaType.Video, path, 320, 240, file.Length, null, file.LastWriteTimeUtc, null, 0, null);
	}
}