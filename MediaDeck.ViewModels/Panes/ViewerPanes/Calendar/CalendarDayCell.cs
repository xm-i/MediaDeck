namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 月表示の 1 マス。
/// </summary>
/// <remarks>
/// 一覧のコントロールは、内容の等しい項目を区別できない。同じ項目が並ぶと、読み上げソフトなどが画面の部品を
/// たどるときに同じ場所を回り続けて画面が固まるため、空きマスも位置で区別する。
/// </remarks>
/// <param name="Index">マスの位置（0 始まり）。</param>
/// <param name="Date">日付。月の外の空きマスの場合は <c>null</c>。</param>
/// <param name="DayText">日の数字。空きマスの場合は空文字。</param>
/// <param name="Count">件数。</param>
/// <param name="CountText">表示用の件数（「1,234 件」のような文字列）。</param>
/// <param name="CountNumberText">数字だけの件数。幅が足りないときに使う。</param>
/// <param name="ShortCountText">さらに短い件数（「1.2K」のような文字列）。数字だけでも幅が足りないときに使う。</param>
/// <param name="Thumbnail">その日を代表するファイルのサムネイル。ない場合は <c>null</c>。</param>
/// <param name="IsToday">今日かどうか。</param>
/// <param name="AccessibleName">スクリーンリーダー用の名前（日付と件数）。</param>
public sealed record CalendarDayCell(
	int Index,
	DateOnly? Date,
	string DayText,
	int Count,
	string CountText,
	string CountNumberText,
	string ShortCountText,
	CalendarDayThumbnail? Thumbnail,
	bool IsToday,
	string AccessibleName) {
	/// <summary>
	/// 月の外の空きマスを作ります。
	/// </summary>
	/// <param name="index">マスの位置（0 始まり）。</param>
	/// <returns>空きマス。</returns>
	public static CalendarDayCell CreateBlank(int index) {
		return new CalendarDayCell(index, null, string.Empty, 0, string.Empty, string.Empty, string.Empty, null, false, string.Empty);
	}

	/// <summary>
	/// 月の中の日かどうかを取得します。
	/// </summary>
	public bool IsInMonth {
		get {
			return this.Date is not null;
		}
	}

	/// <summary>
	/// ファイルのある日かどうかを取得します。
	/// </summary>
	public bool HasItems {
		get {
			return this.Count > 0;
		}
	}

	/// <summary>
	/// 今日ではない、ファイルのある日かどうかを取得します（写真の上に日の数字を重ねるための背景を付ける）。
	/// </summary>
	public bool HasItemsAndIsNotToday {
		get {
			return this.HasItems && !this.IsToday;
		}
	}
}