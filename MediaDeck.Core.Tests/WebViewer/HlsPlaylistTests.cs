using System.Globalization;
using MediaDeck.WebViewer.Media;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// 変換しながら再生する動画の HLS プレイリストと、ffmpeg の引数の組み立ての単体テスト。
/// </summary>
public sealed class HlsPlaylistTests {
	/// <summary>
	/// 動画の長さから、一定の長さで区切ったセグメントの数を求めることを検証します。端数がごく短い場合はセグメントにしません。
	/// </summary>
	/// <param name="duration">動画の長さ（秒）</param>
	/// <param name="expected">セグメントの数</param>
	[Theory]
	[InlineData(0d, 0)]
	[InlineData(-1d, 0)]
	[InlineData(double.NaN, 0)]
	[InlineData(double.PositiveInfinity, 0)]
	[InlineData(0.05d, 1)]
	[InlineData(5d, 1)]
	[InlineData(6d, 1)]
	[InlineData(6.05d, 1)]
	[InlineData(6.5d, 2)]
	[InlineData(12d, 2)]
	[InlineData(7200d, 1200)]
	public void GetSegmentCount_ReturnsExpected(double duration, int expected) {
		HlsPlaylist.GetSegmentCount(duration).ShouldBe(expected);
	}

	/// <summary>
	/// プレイリストは VOD として全セグメントを並べ、最後のセグメントだけ端数の長さにすることを検証します。
	/// </summary>
	[Fact]
	public void Create_ListsAllSegmentsWithLastRemainder() {
		var playlist = HlsPlaylist.Create(14.5, i => $"{i}.ts?sig=x");

		playlist.ShouldBe(
			"#EXTM3U\n" +
			"#EXT-X-VERSION:3\n" +
			"#EXT-X-TARGETDURATION:6\n" +
			"#EXT-X-MEDIA-SEQUENCE:0\n" +
			"#EXT-X-PLAYLIST-TYPE:VOD\n" +
			"#EXTINF:6.000,\n0.ts?sig=x\n" +
			"#EXTINF:6.000,\n1.ts?sig=x\n" +
			"#EXTINF:2.500,\n2.ts?sig=x\n" +
			"#EXT-X-ENDLIST\n");
	}

	/// <summary>
	/// 動画の長さの小数点は、表示言語の設定によらずピリオドで書くことを検証します。
	/// </summary>
	[Fact]
	public void Create_UsesInvariantCulture() {
		var original = CultureInfo.CurrentCulture;
		try {
			CultureInfo.CurrentCulture = new CultureInfo("de-DE");

			HlsPlaylist.Create(3.25, i => $"{i}.ts").ShouldContain("#EXTINF:3.250,");
		} finally {
			CultureInfo.CurrentCulture = original;
		}
	}

	/// <summary>
	/// 途中から変換する場合は、入力側でシークし、元の動画と同じ時刻のタイムスタンプと番号でセグメントを書き出すことを検証します。
	/// </summary>
	[Fact]
	public void CreateTranscodeArguments_SeeksAndKeepsTimestamps() {
		var encoder = HlsVideoEncoder.Candidates.Single(x => x.Name == "libx264");
		var outputDirectory = Path.Combine("out", "1");

		var arguments = HlsTranscodeArguments.CreateTranscodeArguments("in put.mkv", outputDirectory, 3, new HlsMediaInfo(60, 29.97), encoder);

		ValueAfter(arguments, "-ss").ShouldBe("18");
		arguments.ToList().IndexOf("-ss").ShouldBeLessThan(arguments.ToList().IndexOf("-i"));
		ValueAfter(arguments, "-i").ShouldBe("in put.mkv");
		ValueAfter(arguments, "-output_ts_offset").ShouldBe((18 + HlsTranscodeArguments.TimestampBaseSeconds).ToString(CultureInfo.InvariantCulture));
		ValueAfter(arguments, "-start_number").ShouldBe("3");
		ValueAfter(arguments, "-c:v").ShouldBe("libx264");
		ValueAfter(arguments, "-g").ShouldBe("180");
		ValueAfter(arguments, "-force_key_frames").ShouldBe("expr:gte(t,n_forced*6)");
		ValueAfter(arguments, "-hls_time").ShouldBe("6");
		ValueAfter(arguments, "-hls_segment_options").ShouldBe("mpegts_flags=+initial_discontinuity");
		ValueAfter(arguments, "-hls_segment_filename").ShouldBe(Path.Combine(outputDirectory, "%d.ts"));
		ValueAfter(arguments, "-vf").ShouldEndWith(",tpad=stop=-1:stop_mode=clone,format=yuv420p");
		ValueAfter(arguments, "-vf").ShouldNotContain("fps=");
		ValueAfter(arguments, "-t").ShouldBe("42.000");
		arguments[^1].ShouldBe(Path.Combine(outputDirectory, HlsTranscodeArguments.FFmpegPlaylistFileName));
	}

	/// <summary>
	/// 数秒に 1 枚しかフレームがない動画では、セグメントの境界に置くフレームができるよう、フレームを増やすことを検証します。
	/// </summary>
	[Fact]
	public void CreateTranscodeArguments_LowFrameRate_AddsFrames() {
		var arguments = HlsTranscodeArguments.CreateTranscodeArguments("a.mkv", "out", 0, new HlsMediaInfo(60, 0.2), HlsVideoEncoder.Software);

		ValueAfter(arguments, "-vf").ShouldContain(",fps=5:start_time=0,");
		ValueAfter(arguments, "-g").ShouldBe("30");
	}

	/// <summary>
	/// 先頭から変換する場合はシークしないことを検証します。
	/// </summary>
	[Fact]
	public void CreateTranscodeArguments_FromStart_DoesNotSeek() {
		var arguments = HlsTranscodeArguments.CreateTranscodeArguments("a.mkv", "out", 0, new HlsMediaInfo(60, 0), HlsVideoEncoder.Candidates[0]);

		arguments.ShouldNotContain("-ss");
		ValueAfter(arguments, "-output_ts_offset").ShouldBe(HlsTranscodeArguments.TimestampBaseSeconds.ToString(CultureInfo.InvariantCulture));
	}

	/// <summary>
	/// キーフレームの間隔はセグメントの長さに合わせ、フレームレートが分からない場合や極端な場合は既定値か上限にすることを検証します。
	/// </summary>
	/// <param name="frameRate">フレームレート</param>
	/// <param name="expected">キーフレームの間隔</param>
	[Theory]
	[InlineData(30d, 180)]
	[InlineData(23.976d, 144)]
	[InlineData(0d, 180)]
	[InlineData(double.NaN, 180)]
	[InlineData(1000d, 600)]
	[InlineData(0.01d, 30)]
	public void GetGopSize_ReturnsExpected(double frameRate, int expected) {
		HlsTranscodeArguments.GetGopSize(frameRate).ShouldBe(expected);
	}

	/// <summary>
	/// エンコーダーの確認では、エンコーダーの設定ごと短い映像を変換して捨てることを検証します。
	/// </summary>
	[Fact]
	public void CreateEncoderProbeArguments_UsesEncoderOptionsAndNullOutput() {
		var encoder = HlsVideoEncoder.Candidates.Single(x => x.Name == "h264_nvenc");

		var arguments = HlsTranscodeArguments.CreateEncoderProbeArguments(encoder);

		ValueAfter(arguments, "-c:v").ShouldBe("h264_nvenc");
		ValueAfter(arguments, "-forced-idr").ShouldBe("1");
		ValueAfter(arguments, "-f").ShouldBe("lavfi");
		arguments.TakeLast(3).ShouldBe(["-f", "null", "-"]);
	}

	/// <summary>
	/// セグメントのファイル名から番号を取り出せることを検証します。
	/// </summary>
	[Fact]
	public void TryGetSegmentIndex_ParsesOnlyNumbers() {
		HlsItemCache.TryGetSegmentIndex(Path.Combine("dir", "12.ts"), out var index).ShouldBeTrue();
		index.ShouldBe(12);
		HlsItemCache.TryGetSegmentIndex(Path.Combine("dir", "-1.ts"), out _).ShouldBeFalse();
		HlsItemCache.TryGetSegmentIndex(Path.Combine("dir", "ffmpeg.ts"), out _).ShouldBeFalse();
	}

	/// <summary>
	/// 引数の一覧から、指定した名前の次の値を取得します。
	/// </summary>
	/// <param name="arguments">引数の一覧</param>
	/// <param name="name">名前</param>
	/// <returns>値</returns>
	private static string ValueAfter(IReadOnlyList<string> arguments, string name) {
		var list = arguments.ToList();
		var index = list.IndexOf(name);
		index.ShouldBeGreaterThanOrEqualTo(0, $"{name} がありません");
		return list[index + 1];
	}
}