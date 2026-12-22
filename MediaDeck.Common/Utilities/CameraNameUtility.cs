namespace MediaDeck.Common.Utilities;

/// <summary>
/// カメラの名前を画面表示用の文字列に変換するユーティリティ。
/// </summary>
public static class CameraNameUtility {
	/// <summary>
	/// メーカー名と機種名をつなげます。
	/// </summary>
	/// <param name="make">メーカー名</param>
	/// <param name="model">機種名</param>
	/// <returns>表示用の文字列。どちらも無い場合は空文字列</returns>
	public static string ToDisplayText(string? make, string? model) {
		return string.Join(' ', new[] { make, model }.Where(x => !string.IsNullOrEmpty(x)));
	}
}