using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// カレンダーの日に出すサムネイルのファイル。
/// </summary>
/// <param name="FileName">サムネイルのファイル名（サムネイルのフォルダからの相対パス）。</param>
/// <param name="Size">サムネイルのサイズ。</param>
/// <param name="MediaType">元のファイルのメディアの種類。</param>
/// <param name="SourceWidth">元のファイルの幅。不明な場合は 0。</param>
/// <param name="SourceHeight">元のファイルの高さ。不明な場合は 0。</param>
public sealed record CalendarThumbnail(string FileName, int Size, MediaType MediaType, int SourceWidth, int SourceHeight);