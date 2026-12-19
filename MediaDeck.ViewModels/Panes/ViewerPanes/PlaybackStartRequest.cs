using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアのプレビューで、指定した位置から再生を始める要求を表します。
/// </summary>
/// <param name="File">再生する動画。</param>
/// <param name="Position">再生を始める位置。</param>
public sealed record PlaybackStartRequest(IMediaItemViewModel File, TimeSpan Position);