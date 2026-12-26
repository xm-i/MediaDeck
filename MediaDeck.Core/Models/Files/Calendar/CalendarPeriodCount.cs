namespace MediaDeck.Core.Models.Files.Calendar;

/// <summary>
/// 年または月のファイルの件数。
/// </summary>
/// <param name="Period">年または月。</param>
/// <param name="Count">件数。</param>
public readonly record struct CalendarPeriodCount(CalendarPeriod Period, int Count);