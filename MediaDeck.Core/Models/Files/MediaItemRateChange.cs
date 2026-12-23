using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 1 つのファイルの評価を変更した記録。変更を元に戻すときに使います。
/// </summary>
/// <param name="File">評価を変更したファイル</param>
/// <param name="PreviousRate">変更前の評価（未評価は <see cref="MediaItemRateSummary.Unrated"/>）</param>
public readonly record struct MediaItemRateChange(IMediaItemModel File, int PreviousRate);