namespace MediaDeck.Core.Services.Database;

/// <summary>
/// バックアップを復元できるかどうかを調べた結果。
/// </summary>
public enum DatabaseBackupCheckResult {
	/// <summary>
	/// 復元できる。
	/// </summary>
	Restorable,

	/// <summary>
	/// ファイルが無い、または壊れていて読み込めない。
	/// </summary>
	Unreadable,

	/// <summary>
	/// このアプリより新しいバージョンのアプリで作られている。
	/// </summary>
	TooNew
}