namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// データベースマイグレーションのバージョン定義とステップ一覧を管理します。
/// </summary>
public static class DatabaseMigrationRegistry {
	/// <summary>
	/// 初期データベースバージョン。
	/// </summary>
	public const int InitialVersion = 1;

	/// <summary>
	/// <c>DbVersions</c> テーブルで管理するレコードの固定 ID。
	/// </summary>
	public const long DbVersionRecordId = 1;

	/// <summary>
	/// 現在の最新データベースバージョン。
	/// </summary>
	public const int LatestVersion = 20;

	/// <summary>
	/// 登録されているマイグレーションステップ一覧を取得します。
	/// </summary>
	public static IReadOnlyList<IDatabaseMigration> Migrations {
		get;
	} = [
		new Migration002AddMediaItemSystemIndexes(),
		new Migration003AddLargeThumbnailSize(),
		new Migration004UniqueTagName(),
		new Migration005AddCaptureInfoColumns(),
		new Migration006AddParentTag(),
		new Migration007AddSmartAlbum(),
		new Migration008AddFileHealthStatus(),
		new Migration009AddVideoThumbnailTime(),
		new Migration010AddPdfAndArchiveFiles(),
		new Migration011AddFolderGroupFiles(),
		new Migration012AddVideoResumeTime(),
		new Migration013AddViewHistory(),
		new Migration014AddFavorite(),
		new Migration015AddCustomProperties(),
		new Migration016UpdatePositionSchema(),
		new Migration017AddCustomPropertyInputMediaTypes(),
		new Migration018AddThumbnailSourceFileName(),
		new Migration019AddCustomPropertyUnavailableMediaTypes(),
		new Migration020AddCloudOnly()
	];
}