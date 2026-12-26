using MediaDeck.Composition.Enum;

namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 月表示のマスに出すサムネイル。
/// </summary>
/// <param name="Uri">サムネイルの URI。</param>
/// <param name="MediaType">元のファイルのメディアの種類。</param>
/// <param name="SourceWidth">元のファイルの幅。不明な場合は 0。</param>
/// <param name="SourceHeight">元のファイルの高さ。不明な場合は 0。</param>
public sealed record CalendarDayThumbnail(string Uri, MediaType MediaType, int SourceWidth, int SourceHeight);