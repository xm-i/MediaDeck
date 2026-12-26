using MediaDeck.Core.Models.Files.Calendar;

namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 年月の一覧の 1 行。
/// </summary>
/// <param name="Period">年または月。</param>
/// <param name="Text">年または月の名前。</param>
/// <param name="CountText">表示用の件数。</param>
/// <param name="AccessibleName">スクリーンリーダー用の名前（年月と件数）。</param>
public sealed record CalendarIndexItem(CalendarPeriod Period, string Text, string CountText, string AccessibleName) {
	/// <summary>
	/// 月の行かどうかを取得します（年の行の下に字下げして並べる）。
	/// </summary>
	public bool IsMonth {
		get {
			return this.Period.Month is not null;
		}
	}
}