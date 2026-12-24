using System.Text;

namespace MediaDeck.Composition.Startup;

/// <summary>
/// 起動時のコマンドライン引数から解決されたパスオプションを表します。
/// </summary>
/// <param name="BaseDirectory">上書き指定されたアプリケーションデータ保存先のベースディレクトリパス。</param>
public sealed record RuntimePathOptions(string? BaseDirectory);

/// <summary>
/// アプリケーションのコマンドライン引数を解析および整形するヘルパークラスです。
/// </summary>
public static class RuntimeArgumentsParser {
	/// <summary>
	/// アプリケーションデータ保存先のベースディレクトリを指定する引数のキー
	/// </summary>
	private const string BaseDirectoryKey = "base";

	/// <summary>
	/// 起動引数から実行時パスオプションを解析します。
	/// </summary>
	/// <param name="args">コマンドライン引数の配列。</param>
	/// <returns>解析された <see cref="RuntimePathOptions"/>。</returns>
	public static RuntimePathOptions Parse(string[] args) {
		string? baseDirectory = null;

		for (var i = 0; i < args.Length; i++) {
			var current = args[i];
			if (!TryReadKeyValue(current, args, i, out var key, out var value, out var consumedNext)) {
				continue;
			}

			if (IsBaseDirectoryKey(key)) {
				baseDirectory = NormalizePath(value);
			}

			if (consumedNext) {
				i++;
			}
		}

		return new RuntimePathOptions(baseDirectory);
	}

	/// <summary>
	/// 更新適用後の再起動時に引き継ぐため、Velopack や Squirrel のフック引数を除外した引数配列を返します。
	/// </summary>
	/// <param name="args">元のコマンドライン引数の配列。</param>
	/// <returns>再起動時に引き継ぐコマンドライン引数の配列。</returns>
	public static string[] FilterRestartArguments(string[] args) {
		if (args.Length == 0) {
			return [];
		}

		var filtered = new List<string>(args.Length);
		for (var i = 0; i < args.Length; i++) {
			var current = args[i];
			if (IsUpdaterHookArgument(current)) {
				if ((i + 1 < args.Length) && IsHookValueToken(args[i + 1])) {
					i++;
				}
				continue;
			}

			filtered.Add(current);
		}

		return [.. filtered];
	}

	/// <summary>
	/// 起動引数のベースディレクトリの指定を、解決済みの絶対パスに置き換えます。
	/// 再起動では作業フォルダーが変わり、相対パスのままだと別の場所を指してしまうため、再起動に引き継ぐ引数に使います。
	/// </summary>
	/// <param name="args">起動引数の配列。</param>
	/// <param name="baseDirectory">解決済みのベースディレクトリの絶対パス。</param>
	/// <returns>ベースディレクトリの指定を先頭の 1 つにまとめた引数の配列。</returns>
	public static string[] ReplaceBaseDirectory(string[] args, string baseDirectory) {
		// 値のない「--キー」は次の引数を値として読み込むため、その後ろに置かず先頭に置く
		var replaced = new List<string>(args.Length + 2) { $"--{BaseDirectoryKey}", baseDirectory };
		for (var i = 0; i < args.Length; i++) {
			var hasKeyValue = TryReadKeyValue(args[i], args, i, out var key, out _, out var consumedNext);
			var tokenCount = hasKeyValue && consumedNext ? 2 : 1;
			if (!hasKeyValue || !IsBaseDirectoryKey(key)) {
				replaced.AddRange(args.AsSpan(i, tokenCount));
			}

			i += tokenCount - 1;
		}

		return [.. replaced];
	}

	/// <summary>
	/// Win32 の <c>RegisterApplicationRestart</c> 等へ渡すため、起動引数配列を Windows 標準のコマンドライン文字列へ整形します。
	/// </summary>
	/// <param name="args">起動引数の配列。</param>
	/// <returns>整形されたコマンドライン文字列。引数が空の場合は <c>null</c>。</returns>
	public static string? FormatRestartCommandLine(string[] args) {
		if (args.Length == 0) {
			return null;
		}

		var builder = new StringBuilder();
		for (var i = 0; i < args.Length; i++) {
			if (i > 0) {
				builder.Append(' ');
			}

			AppendEscapedCommandLineArgument(builder, args[i]);
		}

		return builder.ToString();
	}

	private static void AppendEscapedCommandLineArgument(StringBuilder builder, string arg) {
		if (arg.Length == 0) {
			builder.Append("\"\"");
			return;
		}

		if (!arg.Any(c => char.IsWhiteSpace(c) || (c == '"'))) {
			builder.Append(arg);
			return;
		}

		builder.Append('"');
		var backslashCount = 0;
		foreach (var ch in arg) {
			if (ch == '\\') {
				backslashCount++;
			} else if (ch == '"') {
				builder.Append('\\', (backslashCount * 2) + 1);
				builder.Append('"');
				backslashCount = 0;
			} else {
				if (backslashCount > 0) {
					builder.Append('\\', backslashCount);
					backslashCount = 0;
				}
				builder.Append(ch);
			}
		}

		if (backslashCount > 0) {
			builder.Append('\\', backslashCount * 2);
		}
		builder.Append('"');
	}

	private static bool IsBaseDirectoryKey(string key) {
		return string.Equals(key, BaseDirectoryKey, StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsUpdaterHookArgument(string? arg) {
		if (string.IsNullOrEmpty(arg)) {
			return false;
		}

		return arg.StartsWith("--veloapp-", StringComparison.OrdinalIgnoreCase)
			|| arg.StartsWith("--squirrel-", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsHookValueToken(string? arg) {
		if (string.IsNullOrEmpty(arg)) {
			return false;
		}

		return !arg.StartsWith('-') && !arg.StartsWith('/');
	}

	private static string NormalizePath(string value) {
		return Path.GetFullPath(value.Trim());
	}

	private static bool TryReadKeyValue(string currentArg, string[] args, int index, out string key, out string value, out bool consumedNext) {
		key = string.Empty;
		value = string.Empty;
		consumedNext = false;

		if (currentArg.StartsWith("--", StringComparison.Ordinal)) {
			var body = currentArg[2..];
			var separatorIndex = body.IndexOf('=');
			if (separatorIndex >= 0) {
				key = body[..separatorIndex];
				value = body[(separatorIndex + 1)..];
				return !string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value);
			}

			if (index + 1 < args.Length && !string.IsNullOrWhiteSpace(args[index + 1])) {
				key = body;
				value = args[index + 1];
				consumedNext = true;
				return !string.IsNullOrWhiteSpace(key);
			}
		}

		if (currentArg.StartsWith('/')) {
			var body = currentArg[1..];
			var separatorIndex = body.IndexOf(':');
			if (separatorIndex >= 0) {
				key = body[..separatorIndex];
				value = body[(separatorIndex + 1)..];
				return !string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value);
			}
		}

		return false;
	}
}