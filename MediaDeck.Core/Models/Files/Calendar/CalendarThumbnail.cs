namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// カレンダーの日に出すサムネイルのファイル。
/// </summary>
/// <param name="FileName">サムネイルのファイル名（サムネイルのフォルダからの相対パス）。</param>
/// <param name="Size">サムネイルのサイズ。</param>
public sealed record CalendarThumbnail(string FileName, int Size);