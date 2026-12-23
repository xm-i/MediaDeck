namespace MediaDeck.Views.Helpers;

/// <summary>
/// スクリーンリーダーが読み上げる名前を組み立てる、XAML の関数バインディング（<c>x:Bind</c>）用のヘルパーです。
/// </summary>
public static class AutomationNameHelper {
	/// <summary>
	/// ボタンの見出しと今の値をつなげた名前（例: <c>グループ: 評価</c>）を作ります。
	/// </summary>
	/// <param name="label">見出し。</param>
	/// <param name="value">今の値。</param>
	/// <returns>読み上げる名前。</returns>
	public static string Join(string? label, string? value) {
		return $"{label} {value}".Trim();
	}
}