using System.Text;
using System.Text.RegularExpressions;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 外部プログラムの起動引数テンプレートに含まれるプレースホルダーを、ファイルの情報に置き換えるユーティリティクラス。
/// </summary>
/// <remarks>
/// 対応するプレースホルダー:
/// <list type="bullet">
/// <item><c>{path}</c> – ファイルのフルパス（常に引用符で囲む）</item>
/// <item><c>{dir}</c> – ファイルの親ディレクトリ（常に引用符で囲む）</item>
/// <item><c>{name}</c> – 拡張子付きのファイル名（空白などを含む場合は引用符で囲む）</item>
/// <item><c>{namenoext}</c> – 拡張子なしのファイル名（同上）</item>
/// <item><c>{ext}</c> – ドット付きの拡張子（同上）</item>
/// </list>
/// テンプレート側ですでに <c>"{path}"</c> のように引用符で囲まれている場合は、引用符を二重に付けない。
/// 置き換えは 1 回の走査で行うため、ファイル名に <c>{dir}</c> などの文字列が含まれていても再度置き換えられない。
/// </remarks>
public static partial class ArgumentPlaceholderResolver {
	/// <summary>
	/// テンプレートのプレースホルダーをファイルの情報に置き換えた起動引数を返します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。空の場合はファイルのフルパスだけを渡す。</param>
	/// <param name="filePath">対象ファイルのフルパス</param>
	/// <returns>起動引数</returns>
	public static string Resolve(string template, string filePath) {
		if (string.IsNullOrWhiteSpace(template)) {
			return Quote(filePath);
		}

		var dir = Path.GetDirectoryName(filePath) ?? string.Empty;
		var name = Path.GetFileName(filePath);
		var nameNoExt = Path.GetFileNameWithoutExtension(filePath);
		var ext = Path.GetExtension(filePath);

		return PlaceholderRegex().Replace(template, match => {
			var key = match.Groups["key"].Value;
			var value = key switch {
				"path" => filePath,
				"dir" => dir,
				"name" => name,
				"namenoext" => nameNoExt,
				_ => ext,
			};
			var isQuotedByTemplate = match.Groups["open"].Success && match.Groups["close"].Success;
			if (isQuotedByTemplate) {
				return Quote(value);
			}
			var quoted = key is "path" or "dir" ? Quote(value) : QuoteIfNeeded(value);
			return match.Groups["open"].Value + quoted + match.Groups["close"].Value;
		});
	}

	/// <summary>
	/// 値を引用符で囲みます。Windows のコマンドライン解析（CommandLineToArgvW）の規則に従い、
	/// 引用符の直前と末尾のバックスラッシュ（<c>C:\</c> など）をエスケープします。
	/// </summary>
	/// <param name="value">値</param>
	/// <returns>引用符で囲んだ値</returns>
	internal static string Quote(string value) {
		var builder = new StringBuilder(value.Length + 2);
		builder.Append('"');
		var backslashes = 0;
		foreach (var c in value) {
			if (c == '\\') {
				backslashes++;
				continue;
			}
			if (c == '"') {
				builder.Append('\\', (backslashes * 2) + 1).Append('"');
			} else {
				builder.Append('\\', backslashes).Append(c);
			}
			backslashes = 0;
		}
		builder.Append('\\', backslashes * 2);
		builder.Append('"');
		return builder.ToString();
	}

	/// <summary>
	/// 空白や引用符を含む場合だけ値を引用符で囲みます。
	/// </summary>
	/// <param name="value">値</param>
	/// <returns>必要に応じて引用符で囲んだ値</returns>
	private static string QuoteIfNeeded(string value) {
		return value.Length == 0 || value.Any(c => char.IsWhiteSpace(c) || c == '"') ? Quote(value) : value;
	}

	[GeneratedRegex(@"(?<open>"")?\{(?<key>path|dir|namenoext|name|ext)\}(?<close>"")?")]
	private static partial Regex PlaceholderRegex();
}