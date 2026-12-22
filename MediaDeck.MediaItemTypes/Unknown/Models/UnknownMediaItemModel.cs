using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Unknown.Models;

/// <summary>
/// 不明な種別のメディアアイテムモデル
/// </summary>
public class UnknownMediaItemModel(UnknownMediaItemOperator fileOperator, UnknownMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : BaseMediaItemModel(fileOperator, MediaType.Unknown, mediaItemTypeProvider, scopedServiceProvider);