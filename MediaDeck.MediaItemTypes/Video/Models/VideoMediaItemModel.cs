using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Video.Models;

/// <summary>
/// 動画のメディアアイテムモデル
/// </summary>
public class VideoMediaItemModel(VideoMediaItemOperator fileOperator, VideoMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : BaseMediaItemModel(fileOperator, MediaType.Video, mediaItemTypeProvider, scopedServiceProvider);