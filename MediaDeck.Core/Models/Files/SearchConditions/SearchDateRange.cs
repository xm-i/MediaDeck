namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索条件に入力された日付を、比べる日時の範囲として扱うヘルパー。
/// </summary>
internal static class SearchDateRange {
	/// <summary>
	/// 時刻のない日付なら、その日の始まりと終わりを求めます。
	/// </summary>
	/// <param name="text">入力された文字列。時刻が書かれているかどうかを調べるために使う</param>
	/// <param name="value">入力された文字列を変換した日時</param>
	/// <param name="start">その日の始まり（この値を含む）</param>
	/// <param name="end">その日の終わり（この値を含まない）</param>
	/// <returns>時刻のない日付の場合は <see langword="true"/>。時刻がある場合は、その日時ちょうどと比べるため <see langword="false"/></returns>
	public static bool TryGetDay(string text, DateTime value, out DateTime start, out DateTime end) {
		start = value.Date;
		// 日時で表せる最後の日には翌日がない
		end = start < DateTime.MaxValue.Date ? start.AddDays(1) : DateTime.MaxValue;
		return value.TimeOfDay == TimeSpan.Zero && !text.Contains(':', StringComparison.Ordinal);
	}
}