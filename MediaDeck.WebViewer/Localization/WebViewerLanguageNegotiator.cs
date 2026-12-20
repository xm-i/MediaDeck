namespace MediaDeck.WebViewer.Localization;

/// <summary>
/// ブラウザーの <c>Accept-Language</c> から、Web ビューアの画面に使う対応言語を選ぶ処理
/// </summary>
internal static class WebViewerLanguageNegotiator {
	/// <summary>
	/// 対応言語の言語タグ（アプリの言語設定の選択肢と同じ。RepositoryConsistencyTests で一致を確認する）
	/// </summary>
	public static IReadOnlyList<string> SupportedLanguageTags {
		get;
	} = ["ja-JP", "en-US", "zh-CN", "zh-TW", "ko-KR", "de-DE", "es-ES", "fr-FR", "pt-BR", "ru-RU", "it-IT"];

	/// <summary>
	/// <c>Accept-Language</c> の値から、優先度の高い順に最初に対応している言語を選びます。
	/// </summary>
	/// <param name="acceptLanguage"><c>Accept-Language</c> ヘッダーの値（例: <c>ja,en-US;q=0.9</c>）</param>
	/// <returns>対応言語の言語タグ。対応している言語がない場合は <see langword="null"/>（アプリの表示言語を使う）</returns>
	public static string? Negotiate(string? acceptLanguage) {
		if (string.IsNullOrWhiteSpace(acceptLanguage)) {
			return null;
		}
		var candidates = acceptLanguage
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select((part, index) => (Parsed: ParseRange(part), Index: index))
			.Where(x => x.Parsed.Tag.Length > 0 && x.Parsed.Quality > 0)
			.OrderByDescending(x => x.Parsed.Quality)
			.ThenBy(x => x.Index);
		foreach (var (parsed, _) in candidates) {
			if (Match(parsed.Tag) is { } matched) {
				return matched;
			}
		}
		return null;
	}

	/// <summary>
	/// 言語タグに対応する対応言語を選びます。同じタグがなければ同じ言語（中国語は簡体字・繁体字の別）を選びます。
	/// </summary>
	/// <param name="tag">言語タグ</param>
	/// <returns>対応言語の言語タグ。対応していない場合は <see langword="null"/></returns>
	private static string? Match(string tag) {
		if (tag == "*") {
			return null;
		}
		var exact = SupportedLanguageTags.FirstOrDefault(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase));
		if (exact != null) {
			return exact;
		}
		var separator = tag.IndexOf('-');
		var language = separator < 0 ? tag : tag[..separator];
		if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase)) {
			// zh-Hant・zh-TW・zh-HK・zh-MO は繁体字、それ以外の中国語は簡体字とみなす
			var isTraditional = tag.Contains("-Hant", StringComparison.OrdinalIgnoreCase)
				|| tag.EndsWith("-TW", StringComparison.OrdinalIgnoreCase)
				|| tag.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
				|| tag.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);
			return isTraditional ? "zh-TW" : "zh-CN";
		}
		return SupportedLanguageTags.FirstOrDefault(x => x.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// <c>Accept-Language</c> の 1 項目（<c>en-US;q=0.8</c>）を言語タグと優先度に分けます。
	/// </summary>
	/// <param name="part">項目</param>
	/// <returns>言語タグと優先度（0〜1。書式が正しくない場合は 0）</returns>
	private static (string Tag, double Quality) ParseRange(string part) {
		var pieces = part.Split(';', StringSplitOptions.TrimEntries);
		var quality = 1.0;
		foreach (var parameter in pieces.Skip(1)) {
			if (parameter.StartsWith("q=", StringComparison.OrdinalIgnoreCase)) {
				quality = double.TryParse(parameter[2..], System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var q)
					? Math.Clamp(q, 0, 1)
					: 0;
			}
		}
		return (pieces[0], quality);
	}
}