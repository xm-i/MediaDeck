namespace MediaDeck.MediaItemTypes.Video.Services;

/// <summary>
/// 動画プレイヤーが知らせる、動画を開けなかったことを表します。
/// </summary>
/// <param name="FilePath">開けなかった動画のパス。</param>
/// <param name="Reason">開けなかった理由。分からない場合は null。</param>
public sealed record VideoOpenFailure(string FilePath, string? Reason);