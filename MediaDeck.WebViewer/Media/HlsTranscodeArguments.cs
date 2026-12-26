using System.Globalization;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// HLS への変換とエンコーダーの確認に使う ffmpeg の引数を組み立てるヘルパー
/// </summary>
internal static class HlsTranscodeArguments {
	/// <summary>
	/// 出力するセグメントのファイル名の書式（ffmpeg の連番の書式）
	/// </summary>
	public const string SegmentFileNamePattern = "%d.ts";

	/// <summary>
	/// ffmpeg が書き出すプレイリストのファイル名。配信には使わず、サーバーが作るプレイリストを返す
	/// </summary>
	public const string FFmpegPlaylistFileName = "ffmpeg.m3u8";

	/// <summary>
	/// 変換後の映像の長辺・短辺の上限（px）。スマートフォンでの表示に十分な大きさに抑え、変換の負荷と転送量を減らす
	/// </summary>
	public const int MaxVideoSize = 1920;

	/// <summary>
	/// すべての変換のタイムスタンプに足す一定のずれ（秒）。
	/// 先頭から変換した場合だけエンコーダーの遅延分のタイムスタンプが負になって前へずらされ、途中から変換し直したセグメントと時刻がずれるのを防ぐ
	/// </summary>
	public const int TimestampBaseSeconds = 10;

	/// <summary>
	/// フレームレートが取得できない場合に使うキーフレームの間隔（フレーム数）
	/// </summary>
	private const int FallbackGopSize = 180;

	/// <summary>
	/// キーフレームの間隔の上限（フレーム数）
	/// </summary>
	private const int MaxGopSize = 600;

	/// <summary>
	/// フレームレートの下限。これより低い動画（数秒に 1 枚のスライドショーなど）は、セグメントの境界に置くフレームがなくならず、
	/// 映像が音声より大きく遅れて書き出されることもないよう、同じ絵を繰り返して増やす
	/// </summary>
	private const int MinFrameRate = 5;

	/// <summary>
	/// 映像が終わったあとも、最後のフレームを繰り返して延ばすフィルター。
	/// 映像が音声より先に終わる動画では、延ばさないと終わりのセグメントが書き出されず、プレイリストの最後まで再生できない
	/// </summary>
	private const string ExtendVideoFilter = "tpad=stop=-1:stop_mode=clone";

	/// <summary>
	/// セグメントのファイル名を取得します。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号</param>
	/// <returns>ファイル名</returns>
	public static string GetSegmentFileName(int segmentIndex) {
		return string.Create(CultureInfo.InvariantCulture, $"{segmentIndex}.ts");
	}

	/// <summary>
	/// 指定したセグメントから最後までを HLS のセグメントに変換する引数を組み立てます。
	/// </summary>
	/// <param name="sourcePath">元の動画のパス</param>
	/// <param name="outputDirectory">セグメントの出力先のフォルダー</param>
	/// <param name="startSegment">変換を始めるセグメントの番号</param>
	/// <param name="mediaInfo">動画の情報</param>
	/// <param name="encoder">使うエンコーダー</param>
	/// <returns>引数</returns>
	public static IReadOnlyList<string> CreateTranscodeArguments(string sourcePath, string outputDirectory, int startSegment, HlsMediaInfo mediaInfo, HlsVideoEncoder encoder) {
		var startSeconds = HlsPlaylist.GetSegmentStartSeconds(startSegment);
		var segmentSeconds = HlsPlaylist.SegmentSeconds.ToString(CultureInfo.InvariantCulture);
		var arguments = new List<string> { "-hide_banner", "-nostdin", "-loglevel", "error" };
		if (startSeconds > 0) {
			// 入力側で指定して、セグメントの開始時刻まで高速にシークする（ffmpeg は既定で正確な位置から出力する）
			arguments.AddRange(["-ss", startSeconds.ToString(CultureInfo.InvariantCulture)]);
		}
		arguments.AddRange([
			"-i", sourcePath,
			"-map", "0:v:0", "-map", "0:a:0?", "-sn", "-dn",
			"-vf", CreateVideoFilter(mediaInfo, encoder),
			"-c:v", encoder.Name,
		]);
		arguments.AddRange(encoder.Options);
		arguments.AddRange([
			// セグメントの境界（動画の先頭から一定間隔の時刻）に必ずキーフレームを置き、変換をやり直しても境界がずれないようにする
			"-g", GetGopSize(mediaInfo.FrameRate).ToString(CultureInfo.InvariantCulture),
			"-force_key_frames", $"expr:gte(t,n_forced*{segmentSeconds})",
			"-c:a", "aac", "-ac", "2", "-ar", "48000", "-b:a", "160k",
			"-max_muxing_queue_size", "1024",
			// 映像を延ばした分も含めて、プレイリストに書いた長さで終える
			"-t", Math.Max(mediaInfo.DurationSeconds - startSeconds, 0).ToString("0.000", CultureInfo.InvariantCulture),
			// シークして変換した場合も、元の動画の時刻に一定のずれを足したタイムスタンプにそろえる
			"-output_ts_offset", (startSeconds + TimestampBaseSeconds).ToString(CultureInfo.InvariantCulture),
			"-f", "hls",
			"-hls_time", segmentSeconds,
			"-hls_list_size", "0",
			"-hls_segment_type", "mpegts",
			// 変換をやり直した位置で MPEG-TS の連番が途切れることを、意図した途切れとして示す
			"-hls_segment_options", "mpegts_flags=+initial_discontinuity",
			"-start_number", startSegment.ToString(CultureInfo.InvariantCulture),
			// 書き込みが終わったセグメントだけが正式な名前で見えるようにする
			"-hls_flags", "temp_file+independent_segments",
			// フォルダーのパスに % が含まれていても連番の書式と誤解されないよう、エスケープする
			"-hls_segment_filename", Path.Combine(outputDirectory.Replace("%", "%%", StringComparison.Ordinal), SegmentFileNamePattern),
			Path.Combine(outputDirectory, FFmpegPlaylistFileName),
		]);
		return arguments;
	}

	/// <summary>
	/// 映像の大きさ・フレームレート・長さを整えて、エンコーダーへ渡す画素形式に変換するフィルターを組み立てます。
	/// </summary>
	/// <param name="mediaInfo">動画の情報</param>
	/// <param name="encoder">使うエンコーダー</param>
	/// <returns>フィルターの指定</returns>
	private static string CreateVideoFilter(HlsMediaInfo mediaInfo, HlsVideoEncoder encoder) {
		var scale = string.Create(CultureInfo.InvariantCulture, $"scale=w='min({MaxVideoSize},iw)':h='min({MaxVideoSize},ih)':force_original_aspect_ratio=decrease:force_divisible_by=2");
		var frameRate = mediaInfo.FrameRate is > 0 and < MinFrameRate
			? string.Create(CultureInfo.InvariantCulture, $",fps={MinFrameRate}:start_time=0")
			: string.Empty;
		return $"{scale}{frameRate},{ExtendVideoFilter},format={encoder.PixelFormat}";
	}

	/// <summary>
	/// エンコーダーがこの PC で使えるかどうかを確かめるため、短い映像を変換して捨てる引数を組み立てます。
	/// </summary>
	/// <param name="encoder">確かめるエンコーダー</param>
	/// <returns>引数</returns>
	public static IReadOnlyList<string> CreateEncoderProbeArguments(HlsVideoEncoder encoder) {
		var arguments = new List<string> {
			"-hide_banner", "-nostdin", "-loglevel", "error",
			"-f", "lavfi", "-i", "color=c=black:s=320x240:r=30",
			"-frames:v", "3",
			"-vf", $"format={encoder.PixelFormat}",
			"-c:v", encoder.Name,
		};
		arguments.AddRange(encoder.Options);
		arguments.AddRange(["-f", "null", "-"]);
		return arguments;
	}

	/// <summary>
	/// セグメントの長さに合わせたキーフレームの間隔（フレーム数）を求めます。
	/// </summary>
	/// <param name="frameRate">フレームレート</param>
	/// <returns>キーフレームの間隔</returns>
	internal static int GetGopSize(double frameRate) {
		if (!double.IsFinite(frameRate) || frameRate <= 0) {
			return FallbackGopSize;
		}
		return (int)Math.Clamp(Math.Round(Math.Max(frameRate, MinFrameRate) * HlsPlaylist.SegmentSeconds), 1, MaxGopSize);
	}
}