using Microsoft.Data.Sqlite;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// 例外の内容から、データベースが壊れているかどうかを判定するユーティリティ。
/// </summary>
internal static class DatabaseCorruption {
	/// <summary>
	/// SQLITE_ERROR: SQL を実行できない（表が無い場合など）。
	/// </summary>
	private const int GenericErrorCode = 1;

	/// <summary>
	/// SQLITE_CORRUPT: データベースの中身が壊れている。
	/// </summary>
	private const int CorruptErrorCode = 11;

	/// <summary>
	/// SQLITE_NOTADB: 先頭が壊れているなどで、データベースのファイルではない。
	/// </summary>
	private const int NotADatabaseErrorCode = 26;

	/// <summary>
	/// データベースが壊れていることによる失敗かどうかを判定します。
	/// </summary>
	/// <param name="exception">データベースの処理で発生した例外。別の例外に包まれている場合は、内側も調べます。</param>
	/// <returns>データベースが壊れている場合は <c>true</c>。使用中やアクセス拒否など、壊れていない場合は <c>false</c>。</returns>
	public static bool IsCorrupted(Exception exception) {
		return FindErrorCode(exception) is CorruptErrorCode or NotADatabaseErrorCode;
	}

	/// <summary>
	/// 記録されているバージョンを読み取れないほど壊れていることによる失敗かどうかを判定します。
	/// </summary>
	/// <param name="exception">バージョンの読み取りで発生した例外。</param>
	/// <returns>壊れていて読み取れない場合は <c>true</c>。使用中などで、あとで読み取れる可能性がある場合は <c>false</c>。</returns>
	public static bool IsVersionUnreadable(Exception exception) {
		// 決まった SQL しか実行しないため、SQL のエラーになるのは、バージョンの表が無くなっているとき
		return IsCorrupted(exception)
			|| FindErrorCode(exception) == GenericErrorCode
			|| exception is FormatException or InvalidCastException or OverflowException;
	}

	/// <summary>
	/// 例外の内側もたどって、SQLite のエラーコードを探します。
	/// </summary>
	/// <param name="exception">調べる例外。</param>
	/// <returns>SQLite のエラーコード。SQLite の例外が含まれない場合は <c>null</c>。</returns>
	private static int? FindErrorCode(Exception exception) {
		for (var current = exception; current is not null; current = current.InnerException) {
			if (current is SqliteException sqliteException) {
				return sqliteException.SqliteErrorCode;
			}
		}
		return null;
	}
}