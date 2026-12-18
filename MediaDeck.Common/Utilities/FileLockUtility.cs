namespace MediaDeck.Common.Utilities;

/// <summary>
/// ファイルの共有違反・ロック状態の判定およびエラーメッセージ整形を行うユーティリティクラスです。
/// </summary>
public static class FileLockUtility {
	private const int SharingViolationHResult = unchecked((int)0x80070020);
	private const int LockViolationHResult = unchecked((int)0x80070021);
	private const int MaxErrorMessageLength = 500;

	/// <summary>
	/// 例外（またはその内部例外チェーン）が共有違反・ロック違反に起因するかどうかを判定します。
	/// </summary>
	/// <param name="ex">判定対象の例外。</param>
	/// <returns>共有違反またはロック違反である場合は <c>true</c>。</returns>
	public static bool IsSharingViolation(Exception? ex) {
		for (var current = ex; current != null; current = current.InnerException) {
			if (current is IOException ioEx && ioEx.HResult is SharingViolationHResult or LockViolationHResult) {
				return true;
			}
			if (current is AggregateException agg) {
				foreach (var inner in agg.InnerExceptions) {
					if (IsSharingViolation(inner)) {
						return true;
					}
				}
			}
		}
		return false;
	}

	/// <summary>
	/// 指定されたファイルが他プロセスにより書き込みロックされているか（共有違反が発生するか）を確認します。
	/// </summary>
	/// <param name="filePath">確認対象のファイルパス。</param>
	/// <returns>ロック中（共有違反）の場合は <c>true</c>、開ける場合や存在しない場合等は <c>false</c>。</returns>
	public static bool IsLockedForWrite(string filePath) {
		if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) {
			return false;
		}
		try {
			using var fs = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
			return false;
		} catch (IOException ex) {
			return IsSharingViolation(ex);
		} catch {
			return false;
		}
	}

	/// <summary>
	/// 例外からデータベース保存および詳細表示向けの簡潔なエラーメッセージを生成します。
	/// </summary>
	/// <param name="ex">発生した例外。</param>
	/// <returns>整形されたエラーメッセージ。</returns>
	public static string FormatErrorMessage(Exception ex) {
		ArgumentNullException.ThrowIfNull(ex);
		var message = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();
		if (message.Length > MaxErrorMessageLength) {
			return string.Concat(message.AsSpan(0, MaxErrorMessageLength - 3), "...");
		}
		return message;
	}
}