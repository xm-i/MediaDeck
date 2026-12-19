namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 変換に使う H.264 エンコーダーと、そのエンコーダー向けの ffmpeg の設定
/// </summary>
/// <param name="Name">ffmpeg のエンコーダー名</param>
/// <param name="PixelFormat">エンコーダーへ渡す画素形式</param>
/// <param name="Options">エンコーダー向けの追加の引数</param>
internal sealed record HlsVideoEncoder(string Name, string PixelFormat, IReadOnlyList<string> Options) {
	/// <summary>
	/// 試す順番に並べたエンコーダーの候補。
	/// PC の負荷を抑えるため GPU のエンコーダーを優先し、使えない場合はソフトウェアのエンコーダーを使う
	/// </summary>
	/// <remarks>
	/// アプリに同梱する ffmpeg（GPL 版）には libx264 が含まれるため、GPU のエンコーダーがない PC では libx264 を使う。
	/// OpenH264 と Media Foundation は、libx264 を含まない ffmpeg（LGPL 版など）に差し替えた場合のために残している。
	/// </remarks>
	public static IReadOnlyList<HlsVideoEncoder> Candidates {
		get;
	} = [
		new("h264_nvenc", "yuv420p", ["-preset", "p4", "-profile:v", "high", "-b:v", "6M", "-maxrate", "8M", "-bufsize", "12M", "-forced-idr", "1"]),
		new("h264_qsv", "nv12", ["-preset", "veryfast", "-profile:v", "high", "-b:v", "6M", "-maxrate", "8M", "-forced_idr", "1"]),
		new("h264_amf", "nv12", ["-quality", "speed", "-profile:v", "high", "-b:v", "6M", "-maxrate", "8M"]),
		new("libx264", "yuv420p", ["-preset", "veryfast", "-profile:v", "high", "-crf", "23", "-maxrate", "8M", "-bufsize", "12M"]),
		new("libopenh264", "yuv420p", ["-b:v", "5M", "-maxrate", "8M"]),
		new("h264_mf", "nv12", ["-b:v", "6M"]),
	];
}