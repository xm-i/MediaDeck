using System.Text;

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
	/// SQLite の既定の <c>LIKE</c> パターン長上限（<c>SQLITE_MAX_LIKE_PATTERN_LENGTH</c>、UTF-8 バイト数）。
	/// </summary>
	public const int MaxPatternUtf8ByteLength = 50_000;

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

	/// <summary>
	/// エスケープ済みパターンが SQLite の <c>LIKE</c> パターン長上限（UTF-8 バイト数）に収まるかどうかを判定します。
	/// </summary>
	/// <param name="pattern">エスケープ済みのパターン文字列。</param>
	/// <returns>上限以内の場合は <see langword="true"/>。</returns>
	public static bool IsWithinPatternLimit(string pattern) {
		return Encoding.UTF8.GetByteCount(pattern) <= MaxPatternUtf8ByteLength;
	}
}