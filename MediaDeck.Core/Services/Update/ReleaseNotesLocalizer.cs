using System.Globalization;
using MediaDeck.Composition.Constants;

namespace MediaDeck.Core.Services.Update;

/// <summary>
/// リリースノートと言語ごとの CHANGELOG から、アプリの表示言語の更新内容を取り出すヘルパー
/// </summary>
/// <remarks>
/// 更新パッケージ（Velopack）のリリースノートには英語と日本語、GitHub Releases の本文には英語だけを載せ、載っていない言語はリポジトリの CHANGELOG から読む。
/// 言語を選ばずに全文を表示する v1.2.0 以前のアプリに、11 言語分の本文を表示させないため。
/// </remarks>
internal static class ReleaseNotesLocalizer {
	/// <summary>
	/// 表示言語の更新内容がない場合に使う言語
	/// </summary>
	private const string FallbackLanguage = "en";

	/// <summary>
	/// リリースノートに載ることがある言語と、その見出し（<c>tools/build-release-notes.py</c> が付ける）
	/// </summary>
	private static readonly Dictionary<string, string> _releaseNotesHeadings = new(StringComparer.Ordinal) {
		["en"] = "English",
		["ja"] = "日本語",
	};

	/// <summary>
	/// CHANGELOG を用意している言語（<c>Strings</c> のリソースフォルダ名と同じ。RepositoryConsistencyTests で一致を確認する）
	/// </summary>
	public static IReadOnlyList<string> SupportedLanguages {
		get;
	} = ["ja", "en", "zh-Hans", "zh-Hant", "ko", "de", "es", "fr", "pt-BR", "ru", "it"];

	/// <summary>
	/// UI カルチャに対応する CHANGELOG の言語を返します。
	/// </summary>
	/// <param name="uiCulture">アプリの表示言語のカルチャ（<c>zh-CN</c> のような地域付きでもよい）</param>
	/// <returns><see cref="SupportedLanguages"/> のいずれか。対応する言語がない場合は英語</returns>
	public static string ResolveLanguage(CultureInfo uiCulture) {
		for (var culture = uiCulture; !string.IsNullOrEmpty(culture.Name); culture = culture.Parent) {
			var language = SupportedLanguages.FirstOrDefault(x => string.Equals(x, culture.Name, StringComparison.OrdinalIgnoreCase));
			if (language != null) {
				return language;
			}
		}

		return FallbackLanguage;
	}

	/// <summary>
	/// 指定した言語の更新内容を、CHANGELOG から取得する必要があるかどうかを返します。
	/// </summary>
	/// <param name="releaseNotes">リリースノートの全文</param>
	/// <param name="language">CHANGELOG の言語</param>
	/// <returns>英語以外で、リリースノートに載っていない言語の場合は <see langword="true"/></returns>
	public static bool RequiresChangelog(string releaseNotes, string language) {
		return (language != FallbackLanguage) && (ExtractLanguage(releaseNotes, language) == null);
	}

	/// <summary>
	/// 指定したタグの時点の CHANGELOG を取得する URL を返します。
	/// </summary>
	/// <param name="tagName">リリースのタグ名（例: <c>v1.2.0</c>）</param>
	/// <param name="language">CHANGELOG の言語</param>
	/// <returns>CHANGELOG の URL</returns>
	public static string BuildChangelogUrl(string tagName, string language) {
		return $"{AppLinkConstants.RawContentBaseUrl}/{Uri.EscapeDataString(tagName)}/{GetChangelogPath(language)}";
	}

	/// <summary>
	/// 言語ごとの CHANGELOG の、リポジトリのルートからのパスを返します。英語だけはルートの CHANGELOG.md を使います。
	/// </summary>
	/// <param name="language">CHANGELOG の言語</param>
	/// <returns>CHANGELOG のパス</returns>
	public static string GetChangelogPath(string language) {
		return language == "en" ? "CHANGELOG.md" : $"docs/changelog/CHANGELOG.{language}.md";
	}

	/// <summary>
	/// 1 言語分の CHANGELOG から、指定した版の更新内容（<c>## vX.Y.Z</c> の節）を取り出します。
	/// </summary>
	/// <param name="changelog">CHANGELOG の全文</param>
	/// <param name="tagName">リリースのタグ名（例: <c>v1.2.0</c>）</param>
	/// <returns>その版の更新内容。載っていない場合は <see langword="null"/></returns>
	public static string? ExtractVersion(string changelog, string tagName) {
		return ExtractSection(changelog, 2, tagName);
	}

	/// <summary>
	/// 言語の見出しで分けたリリースノートから、指定した言語の部分を取り出します。
	/// </summary>
	/// <param name="releaseNotes">リリースノートの全文</param>
	/// <param name="language">表示する言語</param>
	/// <returns>指定した言語の部分。なければ英語の部分、言語の見出しがなければ全文</returns>
	public static string SelectLanguage(string releaseNotes, string language) {
		return ExtractLanguage(releaseNotes, language)
			?? ExtractLanguage(releaseNotes, FallbackLanguage)
			?? releaseNotes;
	}

	/// <summary>
	/// リリースノートから、指定した言語の見出しの部分を取り出します。
	/// </summary>
	/// <param name="releaseNotes">リリースノートの全文</param>
	/// <param name="language">取り出す言語</param>
	/// <returns>指定した言語の部分。載っていない場合は <see langword="null"/></returns>
	private static string? ExtractLanguage(string releaseNotes, string language) {
		return _releaseNotesHeadings.TryGetValue(language, out var heading)
			? ExtractSection(releaseNotes, 3, heading)
			: null;
	}

	/// <summary>
	/// Markdown から、指定した見出しの直後から次の同じ階層以上の見出しの手前までを取り出します。
	/// </summary>
	/// <param name="markdown">Markdown の全文</param>
	/// <param name="level">見出しの階層（<c>#</c> の数）</param>
	/// <param name="title">見出しの文字列</param>
	/// <returns>取り出した内容。見出しがない、または内容が空の場合は <see langword="null"/></returns>
	private static string? ExtractSection(string markdown, int level, string title) {
		var lines = markdown.ReplaceLineEndings("\n").Split('\n');
		var headingIndex = Array.FindIndex(lines, x => (GetHeadingLevel(x) == level) && string.Equals(x[level..].Trim(), title, StringComparison.OrdinalIgnoreCase));
		if (headingIndex < 0) {
			return null;
		}

		var section = string.Join('\n', lines
			.Skip(headingIndex + 1)
			.TakeWhile(x => GetHeadingLevel(x) is not { } otherLevel || (otherLevel > level))).Trim();
		return section.Length > 0 ? section : null;
	}

	/// <summary>
	/// Markdown の見出しの階層を返します。
	/// </summary>
	/// <param name="line">Markdown の 1 行</param>
	/// <returns>見出しの階層。見出しでない場合は <see langword="null"/></returns>
	private static int? GetHeadingLevel(string line) {
		var level = line.TakeWhile(x => x == '#').Count();
		return (level > 0) && (level < line.Length) && char.IsWhiteSpace(line[level]) ? level : null;
	}
}