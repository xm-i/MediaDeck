namespace MediaDeck.Composition.Database;

/// <summary>
/// SQLite の <c>LIKE</c> に渡すパターンを作ります。
/// </summary>
/// <remarks>
/// <c>LIKE</c> は英字（ASCII）の大文字と小文字を区別しません。
/// 一方、<see cref="string.Contains(string)"/> は <c>instr</c> に変換され、列の照合順序（<c>NOCASE</c>）にかかわらず区別するため、検索には使いません。
/// </remarks>
public static class SqliteLikePattern {
	/// <summary>
	/// ワイルドカードをそのままの文字として扱うためのエスケープ文字
	/// </summary>
	public const string EscapeCharacter = "\\";

	/// <summary>
	/// ワイルドカード（<c>%</c>、<c>_</c>）とエスケープ文字を、そのままの文字として扱うようにエスケープします。
	/// </summary>
	/// <param name="text">元の文字列</param>
	/// <returns>エスケープした文字列</returns>
	public static string Escape(string text) {
		return text
			.Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter, StringComparison.Ordinal)
			.Replace("%", EscapeCharacter + "%", StringComparison.Ordinal)
			.Replace("_", EscapeCharacter + "_", StringComparison.Ordinal);
	}

	/// <summary>
	/// 指定した文字列を含むものに一致するパターンを作ります。
	/// </summary>
	/// <param name="text">探す文字列</param>
	/// <returns>パターン</returns>
	public static string Contains(string text) {
		return $"%{Escape(text)}%";
	}
}