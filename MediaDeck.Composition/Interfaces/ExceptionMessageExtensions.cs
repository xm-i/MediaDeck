using MediaDeck.Common.Utilities;

namespace MediaDeck.Composition.Interfaces;

/// <summary>
/// 例外を、利用者に見せる表示言語の文言にする <see cref="IStringProvider"/> の拡張メソッド。
/// </summary>
/// <remarks>
/// <see cref="Exception.Message"/> は OS や外部ライブラリ（FFmpeg など）の言語、または開発者向けの文で書かれているため、
/// 画面にそのまま出すと表示言語と食い違う。よくある例外はリソースの文言にし、それ以外だけ元のメッセージを使う。
/// </remarks>
public static class ExceptionMessageExtensions {
	/// <summary>ディスクの空き容量が足りないことを表す HRESULT（ERROR_DISK_FULL）。</summary>
	private const int DiskFullHResult = unchecked((int)0x80070070);

	/// <summary>ディスクの空き容量が足りないことを表す HRESULT（ERROR_HANDLE_DISK_FULL）。</summary>
	private const int HandleDiskFullHResult = unchecked((int)0x80070027);

	/// <summary>
	/// 例外を、利用者に見せる表示言語の文言にします。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="exception">例外。</param>
	/// <returns>表示用の文言。よくある例外でなければ元のメッセージ。</returns>
	public static string GetErrorMessage(this IStringProvider stringProvider, Exception exception) {
		ArgumentNullException.ThrowIfNull(stringProvider);
		ArgumentNullException.ThrowIfNull(exception);
		var key = GetErrorMessageKey(exception);
		if (key != null) {
			var message = stringProvider.GetString(key);
			if (!string.IsNullOrEmpty(message) && message != key) {
				return message;
			}
		}
		var original = exception is AggregateException { InnerExceptions.Count: 1 } aggregate ? aggregate.InnerExceptions[0] : exception;
		return string.IsNullOrWhiteSpace(original.Message) ? original.GetType().Name : original.Message.Trim();
	}

	/// <summary>
	/// 例外に対応する文言のリソースキーを取得します。
	/// </summary>
	/// <remarks>
	/// 内部例外はたどらない（表示用に翻訳したメッセージで包み直した例外の文言を、内部例外の種類で上書きしないため）。
	/// 例外が 1 つだけの <see cref="AggregateException"/> は中身で判定する。
	/// </remarks>
	/// <param name="exception">例外。</param>
	/// <returns>リソースキー。よくある例外でなければ <see langword="null"/>。</returns>
	private static string? GetErrorMessageKey(Exception exception) {
		if (exception is AggregateException { InnerExceptions.Count: 1 } aggregate) {
			return GetErrorMessageKey(aggregate.InnerExceptions[0]);
		}
		return exception switch {
			IOException when FileLockUtility.IsSharingViolation(exception) => "Common_Error_FileInUse",
			UnauthorizedAccessException => "Common_Error_AccessDenied",
			FileNotFoundException or DirectoryNotFoundException => "Common_Error_FileNotFound",
			PathTooLongException => "Common_Error_PathTooLong",
			IOException { HResult: DiskFullHResult or HandleDiskFullHResult } => "Common_Error_DiskFull",
			TimeoutException => "Common_Error_Timeout",
			OutOfMemoryException or InsufficientMemoryException => "Common_Error_OutOfMemory",
			_ => null,
		};
	}
}