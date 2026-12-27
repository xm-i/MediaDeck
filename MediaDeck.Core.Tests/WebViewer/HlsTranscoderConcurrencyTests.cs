using System.Diagnostics;
using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.WebViewer.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// 複数の位置・動画の変換を同時に動かす場合の <see cref="HlsTranscoder"/> のテスト。
/// 変換が途中で終わらないよう、空のセグメントを一定の間隔で書き出し続ける偽の ffmpeg（シェルスクリプト）を使います。
/// Windows と、動画の解析に使う ffprobe が PATH にない環境では、何もせずに終えます。
/// </summary>
public sealed class HlsTranscoderConcurrencyTests : IAsyncLifetime {
	/// <summary>
	/// 離れた位置として要求するセグメントの番号
	/// </summary>
	private const int DistantSegment = 50;

	/// <summary>
	/// 偽の ffmpeg。変換の引数があれば、自分のプロセス ID を残し、開始番号から順に空のセグメントを書き出す。エンコーダーの確認では何もせずに成功する
	/// </summary>
	private const string FakeFFmpegScript = """
		#!/bin/sh
		while [ $# -gt 0 ]; do
			case "$1" in
				-hls_segment_filename) directory=$(dirname "$2") ;;
				-start_number) number=$2 ;;
				-c:v) encoder=$2 ;;
			esac
			shift
		done
		[ -z "$directory" ] && exit 0
		echo "$encoder" >> "$(dirname "$0")/encoders"
		[ -f "$(dirname "$0")/fail-$encoder" ] && exit 1
		echo $$ > "$directory/pid"
		end=$((number + 40))
		while [ "$number" -lt "$end" ]; do
			: > "$directory/$number.ts"
			number=$((number + 1))
			sleep 0.05
		done
		exec sleep 60
		""";

	/// <summary>
	/// 定期処理を待たず、テストから直接呼び出すための設定
	/// </summary>
	private static readonly HlsTranscoderOptions ManualMaintenance = HlsTranscoderOptions.Default with {
		MaintenanceInterval = TimeSpan.FromHours(1),
		PollInterval = TimeSpan.FromMilliseconds(10),
		SegmentTimeout = TestTimeouts.Wait,
		// 先に進みすぎた変換を止める処理は、ここでは確かめない
		MaxSegmentsAhead = int.MaxValue,
	};

	private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeckHlsTest_{Guid.NewGuid():N}");
	private readonly PathConfigModel _pathConfig = new();
	private readonly ManualTimeProvider _timeProvider = new();
	private string _ffmpegPath = null!;
	private WebViewerMediaRecord _record = null!;
	private WebViewerMediaRecord _otherRecord = null!;

	/// <summary>
	/// 偽の ffmpeg と、動画の解析を使えるかどうか
	/// </summary>
	private static bool IsAvailable {
		get {
			return !OperatingSystem.IsWindows() && FFmpegTestMedia.IsAvailable;
		}
	}

	/// <inheritdoc />
	public async Task InitializeAsync() {
		Directory.CreateDirectory(this._tempDirectory);
		this._pathConfig.TemporaryFolderPath.Value = this._tempDirectory;
		if (OperatingSystem.IsWindows() || !IsAvailable) {
			return;
		}
		this._ffmpegPath = Path.Combine(this._tempDirectory, "fake-ffmpeg");
		await File.WriteAllTextAsync(this._ffmpegPath, FakeFFmpegScript.ReplaceLineEndings("\n"));
		File.SetUnixFileMode(this._ffmpegPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		// 離れた位置を要求できるよう、100 セグメント分の長さにする
		var shortVideoPath = Path.Combine(this._tempDirectory, "short.mkv");
		var videoPath = Path.Combine(this._tempDirectory, "clip.mkv");
		await FFmpegTestMedia.CreateMkvAsync(shortVideoPath, HlsPlaylist.SegmentSeconds);
		await FFmpegTestMedia.CreateRepeatedAsync(shortVideoPath, videoPath, 100);
		this._record = CreateRecord(1, videoPath);
		this._otherRecord = CreateRecord(2, videoPath);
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
	/// 同じ動画を 2 台が離れた位置で再生しても、互いの変換を止めず、それぞれ 1 つの変換で再生を続けられることを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_TwoDistantPlaybacks_DoNotRestartEachOther() {
		if (!IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(ManualMaintenance);
		var first = await this.GetSegmentAsync(transcoder, this._record, 0);
		var second = await this.GetSegmentAsync(transcoder, this._record, DistantSegment);

		for (var i = 1; i < 10; i++) {
			var firstNext = await this.GetSegmentAsync(transcoder, this._record, i);
			var secondNext = await this.GetSegmentAsync(transcoder, this._record, DistantSegment + i);
			transcoder.RunMaintenance();

			Path.GetDirectoryName(firstNext).ShouldBe(Path.GetDirectoryName(first));
			Path.GetDirectoryName(secondNext).ShouldBe(Path.GetDirectoryName(second));
		}
		IsTranscoding(first).ShouldBeTrue();
		IsTranscoding(second).ShouldBeTrue();
	}

	/// <summary>
	/// 上限に達しているときのシークでは、同じ動画の古い変換を止め、ほかの動画の変換は止めないことを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_SeekAtLimit_StopsOldJobOfSameVideo() {
		if (!IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(ManualMaintenance);
		var other = await this.GetSegmentAsync(transcoder, this._otherRecord, 0);
		var beforeSeek = await this.GetSegmentAsync(transcoder, this._record, 0);

		var afterSeek = await this.GetSegmentAsync(transcoder, this._record, DistantSegment);

		await WaitUntilStoppedAsync(beforeSeek);
		IsTranscoding(other).ShouldBeTrue();
		IsTranscoding(afterSeek).ShouldBeTrue();
	}

	/// <summary>
	/// 上限に達しているときは、再生中の変換より先に、別の動画でもしばらく要求のない変換を止めることを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_AtLimit_StopsUnusedJobFirst() {
		if (!IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(ManualMaintenance);
		var unused = await this.GetSegmentAsync(transcoder, this._otherRecord, 0);
		var first = await this.GetSegmentAsync(transcoder, this._record, 0);
		this._timeProvider.Now += ManualMaintenance.SupersededIdleTimeout;
		// 1 台目の再生は続ける
		await this.GetSegmentAsync(transcoder, this._record, 0);

		var second = await this.GetSegmentAsync(transcoder, this._record, DistantSegment);

		await WaitUntilStoppedAsync(unused);
		IsTranscoding(first).ShouldBeTrue();
		IsTranscoding(second).ShouldBeTrue();
	}

	/// <summary>
	/// シークしたあとに使われなくなった前の位置の変換は早めに止め、使っている変換は続けることを検証します。
	/// </summary>
	[Fact]
	public async Task RunMaintenance_StopsJobLeftBehindBySeek() {
		if (!IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(ManualMaintenance);
		var beforeSeek = await this.GetSegmentAsync(transcoder, this._record, 0);
		var afterSeek = await this.GetSegmentAsync(transcoder, this._record, DistantSegment);
		IsTranscoding(beforeSeek).ShouldBeTrue();
		this._timeProvider.Now += ManualMaintenance.SupersededIdleTimeout;

		transcoder.RunMaintenance();

		await WaitUntilStoppedAsync(beforeSeek);
		IsTranscoding(afterSeek).ShouldBeTrue();
	}

	/// <summary>
	/// 古いセグメントの削除は再生位置ごとに行い、先の位置の再生のために、前の位置で再生中のセグメントを削除しないことを検証します。
	/// 削除した位置へ戻った場合は、続いている変換を待たずに、その位置から変換することも検証します。
	/// </summary>
	[Fact]
	public async Task RunMaintenance_PrunesSegmentsPerPlayback() {
		if (!IsAvailable) {
			return;
		}
		using var transcoder = this.CreateTranscoder(ManualMaintenance with {
			KeepSegmentsBehind = 1
		});
		var first = await this.GetSegmentAsync(transcoder, this._record, 0);
		var second = await this.GetSegmentAsync(transcoder, this._record, DistantSegment);
		transcoder.RunMaintenance();
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var latest = first;
		for (var i = 1; i <= 5; i++) {
			latest = await this.GetSegmentAsync(transcoder, this._record, i);
		}
		transcoder.RunMaintenance();
		File.Exists(first).ShouldBeFalse();
		File.Exists(latest).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();

		var returned = await this.GetSegmentAsync(transcoder, this._record, 0);
		Path.GetDirectoryName(returned).ShouldNotBe(Path.GetDirectoryName(first));
	}

	/// <summary>
	/// GPU のエンコーダーで変換できない動画は、ソフトウェアのエンコーダーに切り替えて変換し、以降も使い続けることを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_HardwareEncoderFails_UsesSoftwareEncoder() {
		if (!IsAvailable) {
			return;
		}
		await this.SetEncoderFailureAsync("h264_nvenc", true);
		using var transcoder = this.CreateTranscoder(ManualMaintenance);

		(await transcoder.GetEncoderAsync(CancellationToken.None)).ShouldNotBeNull().Name.ShouldBe("h264_nvenc");
		// 同じ変換の失敗に当たった要求は、どちらもソフトウェアの変換を待てる
		await Task.WhenAll(this.GetSegmentAsync(transcoder, this._record, 1), this.GetSegmentAsync(transcoder, this._record, 0));
		await this.GetSegmentAsync(transcoder, this._record, DistantSegment);

		var encoders = await File.ReadAllLinesAsync(Path.Combine(this._tempDirectory, "encoders"));
		encoders[^1].ShouldBe("libx264");
		encoders.Count(x => x == "h264_nvenc").ShouldBeLessThanOrEqualTo(2);
	}

	/// <summary>
	/// 変換に失敗した直後は変換を始め直さず、しばらく経ってからの要求では変換し直すことを検証します。
	/// </summary>
	[Fact]
	public async Task GetSegmentPathAsync_AfterFailure_RetriesLater() {
		if (!IsAvailable) {
			return;
		}
		await this.SetEncoderFailureAsync("h264_nvenc", true);
		await this.SetEncoderFailureAsync("libx264", true);
		using var transcoder = this.CreateTranscoder(ManualMaintenance);
		(await transcoder.GetSegmentPathAsync(this._record, 0, CancellationToken.None)).ShouldBeNull();
		await this.SetEncoderFailureAsync("libx264", false);
		(await transcoder.GetSegmentPathAsync(this._record, 0, CancellationToken.None)).ShouldBeNull();

		this._timeProvider.Now += ManualMaintenance.FailureRetryInterval;

		(await transcoder.GetSegmentPathAsync(this._record, 0, CancellationToken.None)).ShouldNotBeNull();
	}

	/// <summary>
	/// 偽の ffmpeg で、指定したエンコーダーでの変換を失敗させるかどうかを設定します。
	/// </summary>
	/// <param name="encoderName">エンコーダー名</param>
	/// <param name="fails">失敗させる場合は true</param>
	/// <returns>処理を表すタスク</returns>
	private async Task SetEncoderFailureAsync(string encoderName, bool fails) {
		var path = Path.Combine(this._tempDirectory, $"fail-{encoderName}");
		if (fails) {
			await File.WriteAllTextAsync(path, string.Empty);
		} else {
			TestFiles.Delete(path);
		}
	}

	/// <summary>
	/// セグメントを要求し、変換されたファイルのパスを取得します。どの要求が新しいかを区別できるよう、時刻を少しだけ進めてから要求します。
	/// </summary>
	/// <param name="transcoder">変換クラス</param>
	/// <param name="record">動画</param>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>パス</returns>
	private async Task<string> GetSegmentAsync(HlsTranscoder transcoder, WebViewerMediaRecord record, int segmentIndex) {
		this._timeProvider.Now += TimeSpan.FromMilliseconds(1);
		return (await transcoder.GetSegmentPathAsync(record, segmentIndex, CancellationToken.None)).ShouldNotBeNull();
	}

	/// <summary>
	/// セグメントを書き出した偽の ffmpeg が、まだ動いているかどうかを確かめます。
	/// </summary>
	/// <param name="segmentPath">セグメントのパス</param>
	/// <returns>動いている場合は true</returns>
	private static bool IsTranscoding(string segmentPath) {
		var processId = int.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(segmentPath)!, "pid")), CultureInfo.InvariantCulture);
		try {
			using var process = Process.GetProcessById(processId);
			return !process.HasExited;
		} catch (ArgumentException) {
			return false;
		}
	}

	/// <summary>
	/// セグメントを書き出した偽の ffmpeg が止まるまで待ちます。
	/// </summary>
	/// <param name="segmentPath">セグメントのパス</param>
	/// <returns>処理を表すタスク</returns>
	private static async Task WaitUntilStoppedAsync(string segmentPath) {
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (IsTranscoding(segmentPath)) {
			await Task.Delay(10, timeout.Token);
		}
	}

	/// <summary>
	/// 偽の ffmpeg を使う変換クラスを生成します。要求がない時間などは、テストから進める時計で測ります。
	/// </summary>
	/// <param name="options">上限と待ち時間の設定</param>
	/// <returns>変換クラス</returns>
	private HlsTranscoder CreateTranscoder(HlsTranscoderOptions options) {
		return new HlsTranscoder(this._pathConfig, NullLogger<HlsTranscoder>.Instance, options with {
			TimeProvider = this._timeProvider
		}, this._ffmpegPath);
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