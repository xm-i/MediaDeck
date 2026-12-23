namespace MediaDeck.MediaItemTypes.Video.Services;

/// <summary>
/// 動画プレイヤーが知らせる、再生中の動画の再生位置を表します。
/// </summary>
/// <param name="Position">今の再生位置。最後まで再生した場合は動画の長さ。</param>
/// <param name="Duration">動画の長さ。</param>
/// <param name="IsSuspended">一時停止・再生終了・別のファイルへの切り替えなど、再生の区切りかどうか。</param>
public readonly record struct VideoPlaybackPositionReport(TimeSpan Position, TimeSpan Duration, bool IsSuspended);