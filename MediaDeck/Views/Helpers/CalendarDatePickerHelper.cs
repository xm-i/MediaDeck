using System.Globalization;
using MediaDeck.Common.Utilities;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 日付を選ぶコントロールの表示を、アプリのほかの日付とそろえるための、XAML の <c>x:Bind</c> 用のヘルパーです。
/// </summary>
/// <remarks>
/// WinUI の日付のコントロールは .NET のカルチャを参照しないため、設定で選んだ日付の形式と週の始まりを明示的に渡す。
/// </remarks>
public static class CalendarDatePickerHelper {
	/// <summary>
	/// 選んだ日付の表示に使う書式を取得します。
	/// </summary>
	public static string DateFormat {
		get {
			// 日付の区切りの記号は「/」と書かれていてもカルチャで変わるため、実際に表示される記号にしてから変換する
			var format = CultureInfo.CurrentCulture.DateTimeFormat;
			return WindowsDateFormat.FromShortDatePattern(format.ShortDatePattern.Replace("/", format.DateSeparator, StringComparison.Ordinal));
		}
	}

	/// <summary>
	/// カレンダーの週の始まりの曜日を取得します。
	/// </summary>
	public static Windows.Globalization.DayOfWeek FirstDayOfWeek {
		get {
			// 日曜日を 0 とする並びは .NET と同じ
			return (Windows.Globalization.DayOfWeek)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
		}
	}
}