using System.Globalization;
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
/// <item><c>{seconds}</c> – 開始位置の秒数（例: <c>83.5</c>）。開始位置を指定した場合だけ置き換える</item>
/// <item><c>{ms}</c> – 開始位置のミリ秒数（例: <c>83500</c>）。同上</item>
/// <item><c>{time}</c> – 開始位置の時刻（例: <c>00:01:23.500</c>）。同上</item>
/// <item><c>{page}</c> – 開始ページの番号（1 始まり。例: <c>12</c>）。開始ページを指定した場合だけ置き換える</item>
/// </list>
/// テンプレート側ですでに <c>"{path}"</c> のように引用符で囲まれている場合は、引用符を二重に付けない。
/// 置き換えは 1 回の走査で行うため、ファイル名に <c>{dir}</c> などの文字列が含まれていても再度置き換えられない。
/// </remarks>
public static partial class ArgumentPlaceholderResolver {
	/// <summary>
	/// ファイルのフルパスを表すプレースホルダー。
	/// </summary>
	public const string PathPlaceholder = "{path}";

	/// <summary>
	/// テンプレートのプレースホルダーをファイルの情報に置き換えた起動引数を返します。
	/// 開始位置のプレースホルダー（<c>{seconds}</c>・<c>{page}</c> など）は置き換えずにそのまま残します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。空の場合はファイルのフルパスだけを渡す。</param>
	/// <param name="filePath">対象ファイルのフルパス</param>
	/// <returns>起動引数</returns>
	public static string Resolve(string template, string filePath) {
		return ResolveCore(template, filePath, default);
	}

	/// <summary>
	/// テンプレートのプレースホルダーをファイルの情報と開始位置に置き換えた起動引数を返します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。空の場合はファイルのフルパスだけを渡す。</param>
	/// <param name="filePath">対象ファイルのフルパス</param>
	/// <param name="startTime">再生の開始位置。負の値は 0 にする。</param>
	/// <returns>起動引数</returns>
	public static string Resolve(string template, string filePath, TimeSpan startTime) {
		return ResolveCore(template, filePath, StartPosition.FromTime(startTime));
	}

	/// <summary>
	/// テンプレートのプレースホルダーをファイルの情報と開始位置に置き換えた起動引数を返します。
	/// 開始位置に含まれない種類のプレースホルダー（ページだけを指定したときの <c>{seconds}</c> など）は、そのまま残します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。空の場合はファイルのフルパスだけを渡す。</param>
	/// <param name="filePath">対象ファイルのフルパス</param>
	/// <param name="startPosition">開始位置。負の再生位置は 0 に、1 より小さいページ番号は 1 にする。</param>
	/// <returns>起動引数</returns>
	public static string Resolve(string template, string filePath, StartPosition startPosition) {
		return ResolveCore(template, filePath, startPosition);
	}

	/// <summary>
	/// 起動引数のテンプレートに、ファイルのパスを表す <c>{path}</c> が足りないかどうかを判定します。
	/// テンプレートが空の場合はファイルのフルパスだけを渡すため、足りないとはみなしません。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。</param>
	/// <returns>テンプレートが空でなく、<c>{path}</c> を含まない場合は <c>true</c>。</returns>
	public static bool IsMissingPathPlaceholder(string? template) {
		return !string.IsNullOrWhiteSpace(template) && !template.Contains(PathPlaceholder, StringComparison.Ordinal);
	}

	/// <summary>
	/// テンプレートのプレースホルダーを置き換えます。開始位置に含まれない種類の開始位置のプレースホルダーはそのまま残します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。空の場合はファイルのフルパスだけを渡す。</param>
	/// <param name="filePath">対象ファイルのフルパス</param>
	/// <param name="startPosition">開始位置。通常どおり開く場合は既定値（どれも null）。</param>
	/// <returns>起動引数</returns>
	private static string ResolveCore(string template, string filePath, StartPosition startPosition) {
		if (string.IsNullOrWhiteSpace(template)) {
			return Quote(filePath);
		}

		var dir = Path.GetDirectoryName(filePath) ?? string.Empty;
		var name = Path.GetFileName(filePath);
		var nameNoExt = Path.GetFileNameWithoutExtension(filePath);
		var ext = Path.GetExtension(filePath);
		var time = startPosition.Time is { } startTime ? NormalizeStartTime(startTime) : (TimeSpan?)null;
		var page = startPosition.Page is { } startPage ? Math.Max(1, startPage) : (int?)null;

		return PlaceholderRegex().Replace(template, match => {
			var key = match.Groups["key"].Value;
			// 開始位置を指定していない場合、開始位置のプレースホルダーは置き換えない
			if (time is null && key is "seconds" or "ms" or "time") {
				return match.Value;
			}
			if (page is null && key is "page") {
				return match.Value;
			}
			var t = time.GetValueOrDefault();
			var value = key switch {
				"path" => filePath,
				"dir" => dir,
				"name" => name,
				"namenoext" => nameNoExt,
				"seconds" => FormatSeconds(t),
				"ms" => FormatMilliseconds(t),
				"time" => FormatClock(t),
				"page" => page.GetValueOrDefault().ToString(CultureInfo.InvariantCulture),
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
	/// 開始位置を、負の値の場合は 0 に直したうえでミリ秒単位に丸めます。
	/// </summary>
	/// <param name="startTime">開始位置。</param>
	/// <returns>丸めた開始位置。</returns>
	private static TimeSpan NormalizeStartTime(TimeSpan startTime) {
		if (startTime <= TimeSpan.Zero) {
			return TimeSpan.Zero;
		}
		return TimeSpan.FromMilliseconds(Math.Round(startTime.TotalMilliseconds, MidpointRounding.AwayFromZero));
	}

	/// <summary>
	/// 開始位置を、言語設定によらない小数点（.）の秒数にします。小数は最大 3 桁で、末尾の 0 は付けません。
	/// </summary>
	/// <param name="time">開始位置。</param>
	/// <returns>秒数の文字列。</returns>
	private static string FormatSeconds(TimeSpan time) {
		return time.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// 開始位置を整数のミリ秒数にします。
	/// </summary>
	/// <param name="time">開始位置。</param>
	/// <returns>ミリ秒数の文字列。</returns>
	private static string FormatMilliseconds(TimeSpan time) {
		return ((long)time.TotalMilliseconds).ToString(CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// 開始位置を <c>hh:mm:ss.fff</c> 形式の時刻にします。24 時間を超える場合も時の桁で表します。
	/// </summary>
	/// <param name="time">開始位置。</param>
	/// <returns>時刻の文字列。</returns>
	private static string FormatClock(TimeSpan time) {
		var hours = (long)time.TotalHours;
		return string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds:000}");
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

	[GeneratedRegex(@"(?<open>"")?\{(?<key>path|dir|namenoext|name|ext|seconds|ms|time|page)\}(?<close>"")?")]
	private static partial Regex PlaceholderRegex();
}