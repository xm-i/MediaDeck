using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブのメディアアイテムモデル
/// </summary>
public class ArchiveMediaItemModel(ArchiveMediaItemOperator fileOperator, ArchiveMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : BaseMediaItemModel(fileOperator, MediaType.Archive, mediaItemTypeProvider, scopedServiceProvider);