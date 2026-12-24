using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Image.Models;

/// <summary>
/// 画像のメディアアイテムモデル
/// </summary>
public class ImageMediaItemModel(ImageMediaItemOperator fileOperator, ImageMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : BaseMediaItemModel(fileOperator, MediaType.Image, mediaItemTypeProvider, scopedServiceProvider);