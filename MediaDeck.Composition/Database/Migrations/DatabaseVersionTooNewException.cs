namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// データベースのバージョンが、このアプリケーションが対応するバージョンより新しい場合にスローされる例外です。
/// 新しいバージョンのアプリで更新された DB を古いアプリで開き、未知のスキーマを壊すことを防ぐために使用します。
/// </summary>
public sealed class DatabaseVersionTooNewException : Exception {
	/// <summary>
	/// データベースに記録されているバージョンを取得します。
	/// </summary>
	public int DatabaseVersion {
		get;
	}

	/// <summary>
	/// このアプリケーションが対応する最新のデータベースバージョンを取得します。
	/// </summary>
	public int SupportedVersion {
		get;
	}

	/// <summary>
	/// <see cref="DatabaseVersionTooNewException"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="databaseVersion">データベースに記録されているバージョン。</param>
	/// <param name="supportedVersion">このアプリケーションが対応する最新のデータベースバージョン。</param>
	public DatabaseVersionTooNewException(int databaseVersion, int supportedVersion)
		: base($"Database version {databaseVersion} is newer than the supported version {supportedVersion}.") {
		this.DatabaseVersion = databaseVersion;
		this.SupportedVersion = supportedVersion;
	}
}