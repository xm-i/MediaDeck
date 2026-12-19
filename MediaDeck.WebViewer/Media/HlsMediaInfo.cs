namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 変換しながら再生するために必要な、動画の情報
/// </summary>
/// <param name="DurationSeconds">動画の長さ（秒）</param>
/// <param name="FrameRate">フレームレート。取得できない場合は 0</param>
internal sealed record HlsMediaInfo(double DurationSeconds, double FrameRate);