namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 年表示の 1 か月分のカード。
/// </summary>
/// <param name="Month">月の 1 日。</param>
/// <param name="Name">月の名前。</param>
/// <param name="CountText">表示用の件数。1 件もない月は空文字。</param>
/// <param name="DayLevels">日ごとの件数の段階（<see cref="CalendarLayoutBuilder.GetLevel"/>）。週の始まりから並び、月の外のマスは <c>null</c>。</param>
/// <param name="AccessibleName">スクリーンリーダー用の名前（年月と件数）。</param>
public sealed record CalendarMonthCard(
	DateOnly Month,
	string Name,
	string CountText,
	IReadOnlyList<int?> DayLevels,
	string AccessibleName);