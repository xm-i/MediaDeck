using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Unknown.ViewModels;

/// <summary>
/// 不明な種別のメディアアイテムViewModel
/// </summary>
public class UnknownMediaItemViewModel() : BaseMediaItemViewModel(MediaType.Unknown);