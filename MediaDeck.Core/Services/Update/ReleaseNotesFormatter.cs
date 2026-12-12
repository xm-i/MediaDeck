using System.Text;
using System.Text.RegularExpressions;

namespace MediaDeck.Core.Services.Update;

/// <summary>
/// Markdown で書かれたリリースノートを、プレーンテキストの表示で読みやすい形に整えるヘルパー
/// </summary>
public static partial class ReleaseNotesFormatter {
	/// <summary>
	/// 正規表現 1 回あたりの照合のタイムアウト（ミリ秒）
	/// </summary>
	private const int MatchTimeoutMilliseconds = 1000;

	/// <summary>
	/// Markdown の記号（見出し・箇条書き・強調・リンク・コード）を取り除き、箇条書きは「•」に置き換えます。
	/// </summary>
	/// <param name="markdown">Markdown のリリースノート</param>
	/// <returns>表示用に整えたテキスト</returns>
	public static string ToDisplayText(string markdown) {
		if (string.IsNullOrWhiteSpace(markdown)) {
			return string.Empty;
		}

		var builder = new StringBuilder();
		foreach (var rawLine in markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')) {
			builder.Append(FormatLine(rawLine)).Append('\n');
		}

		return builder.ToString().Trim();
	}

	/// <summary>
	/// 1 行分の Markdown を表示用に整えます。
	/// </summary>
	/// <param name="line">Markdown の 1 行</param>
	/// <returns>表示用に整えた 1 行</returns>
	private static string FormatLine(string line) {
		var heading = HeadingRegex().Match(line);
		if (heading.Success) {
			return FormatInline(heading.Groups["text"].Value);
		}

		var bullet = BulletRegex().Match(line);
		if (bullet.Success) {
			return $"{bullet.Groups["indent"].Value}• {FormatInline(bullet.Groups["text"].Value)}";
		}

		return FormatInline(line);
	}

	/// <summary>
	/// 行内の強調・リンク・コードの記号を取り除きます。
	/// </summary>
	/// <param name="text">行内のテキスト</param>
	/// <returns>記号を取り除いたテキスト</returns>
	private static string FormatInline(string text) {
		text = LinkRegex().Replace(text, "${text}");
		text = StrongRegex().Replace(text, "${text}");
		return CodeRegex().Replace(text, "${text}");
	}

	[GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?<text>.*?)\s*#*\s*$", RegexOptions.None, MatchTimeoutMilliseconds)]
	private static partial Regex HeadingRegex();

	[GeneratedRegex(@"^(?<indent>\s*)[-*+]\s+(?<text>.*)$", RegexOptions.None, MatchTimeoutMilliseconds)]
	private static partial Regex BulletRegex();

	[GeneratedRegex(@"!?\[(?<text>[^\]]*)\]\([^)]*\)", RegexOptions.None, MatchTimeoutMilliseconds)]
	private static partial Regex LinkRegex();

	[GeneratedRegex(@"(\*\*|__)(?<text>.+?)\1", RegexOptions.None, MatchTimeoutMilliseconds)]
	private static partial Regex StrongRegex();

	[GeneratedRegex(@"`(?<text>[^`]+)`", RegexOptions.None, MatchTimeoutMilliseconds)]
	private static partial Regex CodeRegex();
}