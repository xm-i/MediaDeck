namespace MediaDeck.Common.Utilities;

/// <summary>
/// カメラの名前を画面表示用の文字列に変換するユーティリティ。
/// </summary>
public static class CameraNameUtility {
	/// <summary>
	/// メーカー名と機種名をつなげます。
	/// 機種名がメーカー名で始まる場合は、メーカー名を重ねずに機種名だけにします（「NIKON CORPORATION」と「NIKON D50」のような表記の違いも含む）。
	/// </summary>
	/// <param name="make">メーカー名</param>
	/// <param name="model">機種名</param>
	/// <returns>表示用の文字列。どちらも無い場合は空文字列</returns>
	public static string ToDisplayText(string? make, string? model) {
		make = make?.Trim();
		model = model?.Trim();
		if (string.IsNullOrEmpty(make)) {
			return model ?? string.Empty;
		}
		if (string.IsNullOrEmpty(model)) {
			return make;
		}
		return StartsWithMakeName(make, model) ? model : $"{make} {model}";
	}

	/// <summary>
	/// 機種名の最初の語が、メーカー名に含まれる語のどれかと同じかどうかを判定します。
	/// </summary>
	/// <param name="make">メーカー名</param>
	/// <param name="model">機種名</param>
	/// <returns>機種名がメーカー名で始まるとみなせる場合は true</returns>
	private static bool StartsWithMakeName(string make, string model) {
		var firstWord = SplitWords(model).FirstOrDefault();
		return firstWord != null && SplitWords(make).Contains(firstWord, StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 文字と数字以外を区切りとして、語に分けます。
	/// </summary>
	/// <param name="text">対象の文字列</param>
	/// <returns>語の一覧</returns>
	private static string[] SplitWords(string text) {
		return string.Concat(text.Select(x => char.IsLetterOrDigit(x) ? x : ' ')).Split(' ', StringSplitOptions.RemoveEmptyEntries);
	}
}