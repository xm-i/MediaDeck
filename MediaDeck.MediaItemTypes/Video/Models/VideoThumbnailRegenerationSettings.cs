using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Video.Models;

/// <summary>
/// 動画のサムネイルを作り直すときの設定値です。
/// </summary>
/// <param name="Mode">抽出位置の指定方法。</param>
/// <param name="Seconds">開始からの秒数。</param>
/// <param name="Percentage">全体長における % (0-100)。</param>
public sealed record VideoThumbnailRegenerationSettings(VideoBulkThumbnailMode Mode, double Seconds, double Percentage) : ThumbnailRegenerationSettings;