using System.Globalization;
using System.Text;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 変換しながら再生する動画の HLS プレイリスト（VOD）を作成するヘルパー
/// </summary>
/// <remarks>
/// 動画の長さから一定の長さのセグメントに区切ったプレイリストを先に返し、各セグメントは要求されてから変換します。
/// セグメントの境界を動画の先頭からの固定の時刻にそろえるため、シークで変換をやり直しても前後のセグメントとつながります。
/// </remarks>
internal static class HlsPlaylist {
	/// <summary>
	/// 1 セグメントの長さ（秒）
	/// </summary>
	public const int SegmentSeconds = 6;

	/// <summary>
	/// プレイリストの Content-Type
	/// </summary>
	public const string PlaylistContentType = "application/vnd.apple.mpegurl";

	/// <summary>
	/// セグメント（MPEG-TS）の Content-Type
	/// </summary>
	public const string SegmentContentType = "video/mp2t";

	/// <summary>
	/// 最後のセグメントとして扱わない端数の長さ（秒）。
	/// 動画の長さの誤差で、ほぼ空のセグメントがプレイリストに載って取得に失敗しないようにする
	/// </summary>
	private const double IgnoredTailSeconds = 0.1;

	/// <summary>
	/// 動画の長さからセグメントの数を求めます。
	/// </summary>
	/// <param name="durationSeconds">動画の長さ（秒）</param>
	/// <returns>セグメントの数。長さが正しくない場合は 0</returns>
	public static int GetSegmentCount(double durationSeconds) {
		if (!double.IsFinite(durationSeconds) || durationSeconds <= 0) {
			return 0;
		}
		var count = Math.Ceiling((durationSeconds - IgnoredTailSeconds) / SegmentSeconds);
		return (int)Math.Clamp(count, 1, int.MaxValue);
	}

	/// <summary>
	/// セグメントの開始時刻（秒）を求めます。
	/// </summary>
	/// <param name="segmentIndex">セグメントの番号（0 から）</param>
	/// <returns>開始時刻（秒）</returns>
	public static long GetSegmentStartSeconds(int segmentIndex) {
		return (long)segmentIndex * SegmentSeconds;
	}

	/// <summary>
	/// プレイリストを作成します。
	/// </summary>
	/// <param name="durationSeconds">動画の長さ（秒）</param>
	/// <param name="createSegmentUri">セグメントの番号から URI を作る関数</param>
	/// <returns>プレイリストの内容</returns>
	public static string Create(double durationSeconds, Func<int, string> createSegmentUri) {
		var segmentCount = GetSegmentCount(durationSeconds);
		var builder = new StringBuilder();
		builder.Append("#EXTM3U\n");
		builder.Append("#EXT-X-VERSION:3\n");
		builder.Append(CultureInfo.InvariantCulture, $"#EXT-X-TARGETDURATION:{SegmentSeconds}\n");
		builder.Append("#EXT-X-MEDIA-SEQUENCE:0\n");
		builder.Append("#EXT-X-PLAYLIST-TYPE:VOD\n");
		for (var i = 0; i < segmentCount; i++) {
			// 最後のセグメントだけ端数の長さにする（誤差で上限を少し超える場合も、上限の秒数に丸められる範囲に収まる）
			var duration = i < segmentCount - 1 ? SegmentSeconds : Math.Max(durationSeconds - GetSegmentStartSeconds(i), IgnoredTailSeconds);
			builder.Append(CultureInfo.InvariantCulture, $"#EXTINF:{duration:0.000},\n");
			builder.Append(createSegmentUri(i)).Append('\n');
		}
		builder.Append("#EXT-X-ENDLIST\n");
		return builder.ToString();
	}
}