using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアと内部ビューアのプレビューで、指定した位置から表示を始める要求を表します。
/// 動画は指定した再生位置から再生し、アーカイブは指定したエントリのページを表示します。
/// </summary>
/// <param name="File">表示するメディアアイテム。</param>
/// <param name="Position">表示を始める位置。</param>
public sealed record PreviewStartRequest(IMediaItemViewModel File, StartPosition Position);