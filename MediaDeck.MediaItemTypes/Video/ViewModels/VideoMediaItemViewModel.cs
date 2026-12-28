using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Video.ViewModels;

/// <summary>
/// 動画のメディアアイテムViewModel
/// </summary>
public class VideoMediaItemViewModel() : BaseMediaItemViewModel(MediaType.Video);