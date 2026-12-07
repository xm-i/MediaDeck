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

			switch (key.ToLowerInvariant()) {
				case "base":
					baseDirectory = NormalizePath(value);
					break;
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