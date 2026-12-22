namespace MediaDeck.Core.Primitives;

/// <summary>
/// 複数選択時に表示する、値ごとの件数の内訳 1 行。
/// </summary>
/// <param name="label">値、または「記録なし」などの見出し</param>
/// <param name="countText">表示用の件数</param>
public class FilePropertyBreakdownItem(string label, string countText) {
	/// <summary>
	/// 値、または「記録なし」などの見出し
	/// </summary>
	public string Label {
		get;
	} = label;

	/// <summary>
	/// 表示用の件数
	/// </summary>
	public string CountText {
		get;
	} = countText;
}