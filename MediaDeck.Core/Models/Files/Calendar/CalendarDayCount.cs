namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// 1 日のファイルの件数。
/// </summary>
/// <param name="Date">日付。</param>
/// <param name="Count">件数。</param>
/// <param name="RepresentativeId">その日を代表するファイルの ID（評価が高いもの、同じ評価なら早い時刻のものを優先する）。</param>
public sealed record CalendarDayCount(DateOnly Date, int Count, long RepresentativeId);