using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 検索で文字列を比べるために、表記の揺れをそろえるユーティリティ。
/// </summary>
/// <remarks>
/// 次の違いを同一視する（検索ワードと検索対象の両方に同じ変換をかけてから、部分一致を調べる）。
/// <list type="bullet">
/// <item><description>大文字と小文字（ASCII だけでなく、アクセント付きのラテン文字・キリル文字・ギリシャ文字も含む）。</description></item>
/// <item><description>全角と半角（英数字・記号・カタカナ）。Unicode の互換分解（NFKC）でそろえる。</description></item>
/// <item><description>ひらがなとカタカナ。カタカナをひらがなにそろえる。</description></item>
/// </list>
/// アクセントの有無（<c>e</c> と <c>é</c>）は区別する。アクセントを取り除くと、日本語の濁点・半濁点（<c>が</c> と <c>か</c>）まで同一視してしまうため。
/// SQLite のカスタム関数とメモリ上の判定の両方で使い、どちらでも同じ結果にする。
/// </remarks>
public static class SearchTextNormalizer {
	/// <summary>カタカナ「ァ」の文字コード。</summary>
	private const char KatakanaFirst = '\u30A1';

	/// <summary>ひらがなに対応するカタカナの最後の文字「ヶ」の文字コード。</summary>
	private const char KatakanaLast = '\u30F6';

	/// <summary>カタカナの繰り返し記号「ヽ」の文字コード。</summary>
	private const char KatakanaIterationMark = '\u30FD';

	/// <summary>カタカナの濁点付き繰り返し記号「ヾ」の文字コード。</summary>
	private const char KatakanaVoicedIterationMark = '\u30FE';

	/// <summary>カタカナとひらがなの文字コードの差。</summary>
	private const int KatakanaToHiraganaOffset = 0x60;

	/// <summary>
	/// 検索で比べるために、表記の揺れをそろえた文字列を返します。
	/// </summary>
	/// <param name="text">対象の文字列。</param>
	/// <returns>そろえた文字列。<paramref name="text"/> が <see langword="null"/> の場合は <see langword="null"/>。</returns>
	public static string? Normalize(string? text) {
		if (string.IsNullOrEmpty(text)) {
			return text;
		}
		if (IsAscii(text)) {
			// ASCII だけなら互換分解・かなの変換は不要（ファイルパスの大半はこちら）
			return text.ToLowerInvariant();
		}

		var normalized = text.IsNormalized(NormalizationForm.FormKC) ? text : text.Normalize(NormalizationForm.FormKC);
		return string.Create(normalized.Length, normalized, static (span, source) => {
			for (var i = 0; i < source.Length; i++) {
				span[i] = char.ToLowerInvariant(ToHiragana(source[i]));
			}
		});
	}

	/// <summary>
	/// 表記の揺れを無視して、<paramref name="source"/> が <paramref name="value"/> を含むかどうかを判定します。
	/// </summary>
	/// <param name="source">検索対象の文字列。</param>
	/// <param name="value">探す文字列。</param>
	/// <returns>含む場合は <see langword="true"/>。どちらかが <see langword="null"/> の場合は <see langword="false"/>。</returns>
	public static bool Contains(string? source, string? value) {
		if (source is null || value is null) {
			return false;
		}
		return Normalize(source)!.Contains(Normalize(value)!, StringComparison.Ordinal);
	}

	/// <summary>
	/// 表記の揺れを無視して、<paramref name="source"/> が <paramref name="value"/> で始まるかどうかを判定します。
	/// </summary>
	/// <param name="source">検索対象の文字列。</param>
	/// <param name="value">先頭に探す文字列。</param>
	/// <returns>始まる場合は <see langword="true"/>。どちらかが <see langword="null"/> の場合は <see langword="false"/>。</returns>
	public static bool StartsWith(string? source, string? value) {
		if (source is null || value is null) {
			return false;
		}
		return Normalize(source)!.StartsWith(Normalize(value)!, StringComparison.Ordinal);
	}

	/// <summary>
	/// カタカナをひらがなにします。カタカナ以外はそのまま返します。
	/// </summary>
	/// <param name="c">対象の文字。</param>
	/// <returns>ひらがなにした文字。</returns>
	private static char ToHiragana(char c) {
		return c is (>= KatakanaFirst and <= KatakanaLast) or KatakanaIterationMark or KatakanaVoicedIterationMark
			? (char)(c - KatakanaToHiraganaOffset)
			: c;
	}

	/// <summary>
	/// 文字列が ASCII の文字だけでできているかどうかを判定します。
	/// </summary>
	/// <param name="text">対象の文字列。</param>
	/// <returns>ASCII だけの場合は <see langword="true"/>。</returns>
	private static bool IsAscii(string text) {
		return Ascii.IsValid(text);
	}
}