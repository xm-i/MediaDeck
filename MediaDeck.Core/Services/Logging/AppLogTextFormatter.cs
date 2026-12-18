using System.Globalization;
using System.Text;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.Logging;

/// <summary>
/// ログをコピー・共有用のテキストに整形するヘルパー
/// </summary>
public static class AppLogTextFormatter {
	/// <summary>
	/// ログ 1 件の見出し行（日時・レベル・メッセージ・発生源）を整形します。
	/// </summary>
	/// <param name="entry">整形するログ</param>
	/// <returns>見出し行</returns>
	public static string FormatHeader(AppLogEntry entry) {
		ArgumentNullException.ThrowIfNull(entry);
		var sb = new StringBuilder();
		sb.Append(entry.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
		sb.Append(" [").Append(entry.LevelText).Append(']');
		if (entry.ThreadId is { } threadId) {
			sb.Append(" (").Append(threadId.ToString("00", CultureInfo.InvariantCulture)).Append(')');
		}
		sb.Append(' ').Append(entry.Message);
		if (!string.IsNullOrEmpty(entry.Category)) {
			sb.Append(" <").Append(entry.Category).Append('>');
		}
		return sb.ToString();
	}

	/// <summary>
	/// ログ 1 件を、例外の詳細を含めて整形します。
	/// </summary>
	/// <param name="entry">整形するログ</param>
	/// <returns>整形したテキスト</returns>
	public static string FormatEntry(AppLogEntry entry) {
		var header = FormatHeader(entry);
		return entry.HasException ? header + Environment.NewLine + entry.ExceptionDetail!.TrimEnd() : header;
	}

	/// <summary>
	/// 複数のログを、コピー・共有用のテキストに整形します。
	/// </summary>
	/// <param name="entries">整形するログ（古い順）</param>
	/// <param name="options">整形のオプション</param>
	/// <returns>整形したテキスト</returns>
	public static string FormatForSharing(IEnumerable<AppLogEntry> entries, AppLogShareOptions options) {
		ArgumentNullException.ThrowIfNull(entries);
		ArgumentNullException.ThrowIfNull(options);

		var sb = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(options.EnvironmentInfo)) {
			sb.AppendLine("--- Environment ---");
			sb.AppendLine(options.EnvironmentInfo.TrimEnd());
			sb.AppendLine("--- Logs ---");
		}

		var first = true;
		foreach (var entry in entries) {
			if (!first) {
				sb.AppendLine();
			}
			sb.Append(FormatEntry(entry));
			first = false;
		}

		var text = sb.ToString().TrimEnd();
		return options.MaskUserInformation ? UserInformationMasker.Mask(text, options.UserProfilePath) : text;
	}
}