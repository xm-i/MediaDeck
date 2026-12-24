namespace MediaDeck.Common.Utilities;

/// <summary>
/// タブをドラッグ＆ドロップしたときの、挿入位置とタブ行の範囲を計算するユーティリティ。
/// 座標はすべて同じ基準（ウィンドウ内の座標など）で渡します。
/// </summary>
public static class TabDropCalculator {
	/// <summary>
	/// ドロップされた横位置から、タブを挿入する位置を求めます。
	/// タブの左半分に落とした場合はそのタブの前、右半分に落とした場合はそのタブの後ろになります。
	/// </summary>
	/// <param name="pointerX">ドロップされた横位置</param>
	/// <param name="tabs">左から順に並べた、各タブの左端の位置と幅</param>
	/// <returns>挿入する位置（0 からタブの数まで）</returns>
	public static int GetInsertIndex(double pointerX, IReadOnlyList<(double Left, double Width)> tabs) {
		for (var i = 0; i < tabs.Count; i++) {
			if (pointerX < tabs[i].Left + (tabs[i].Width / 2)) {
				return i;
			}
		}
		return tabs.Count;
	}

	/// <summary>
	/// 位置がタブ行の中にあるかどうかを判定します。タブ行はウィンドウの左上を起点とする帯状の範囲です。
	/// </summary>
	/// <param name="x">横位置</param>
	/// <param name="y">縦位置</param>
	/// <param name="rowWidth">タブ行の幅</param>
	/// <param name="rowHeight">タブ行の高さ</param>
	/// <param name="tolerance">タブ行の外側でも、中にあるとみなす距離</param>
	/// <returns>タブ行の中にある場合は <see langword="true"/></returns>
	public static bool IsInTabRow(double x, double y, double rowWidth, double rowHeight, double tolerance = 0) {
		return x >= -tolerance && x < rowWidth + tolerance && y >= -tolerance && y < rowHeight + tolerance;
	}
}