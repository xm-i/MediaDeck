namespace MediaDeck.Composition.Constants;

/// <summary>
/// 詳細ペインとグリッドのカードに表示する項目の ID 定数。
/// 設定ファイルに保存するため、一度公開した値は変えない。
/// </summary>
public static class DisplayItemIds {
	/// <summary>ファイル名の ID。</summary>
	public const string FileName = "FileName";

	/// <summary>お気に入りの ID。</summary>
	public const string Favorite = "Favorite";

	/// <summary>評価の ID。</summary>
	public const string Rate = "Rate";

	/// <summary>パスの ID。</summary>
	public const string FilePath = "FilePath";

	/// <summary>種類と拡張子の ID。</summary>
	public const string MediaType = "MediaType";

	/// <summary>日時（撮影日時。無い場合は作成日時）の ID。</summary>
	public const string DisplayTime = "DisplayTime";

	/// <summary>撮影日時の ID。</summary>
	public const string TakenTime = "TakenTime";

	/// <summary>カメラの ID。</summary>
	public const string Camera = "Camera";

	/// <summary>レンズの ID。</summary>
	public const string Lens = "Lens";

	/// <summary>作成日時の ID。</summary>
	public const string CreationTime = "CreationTime";

	/// <summary>更新日時の ID。</summary>
	public const string ModifiedTime = "ModifiedTime";

	/// <summary>最終アクセス日時（Windows）の ID。</summary>
	public const string LastAccessTime = "LastAccessTime";

	/// <summary>最終閲覧日時の ID。</summary>
	public const string LastViewedTime = "LastViewedTime";

	/// <summary>登録日時の ID。</summary>
	public const string RegisteredTime = "RegisteredTime";

	/// <summary>ファイルサイズの ID。</summary>
	public const string FileSize = "FileSize";

	/// <summary>解像度の ID。</summary>
	public const string Resolution = "Resolution";

	/// <summary>動画の長さの ID。</summary>
	public const string Duration = "Duration";

	/// <summary>PDF のページ数・アーカイブ内のファイル数の ID。</summary>
	public const string FileCount = "FileCount";

	/// <summary>使用回数の ID。</summary>
	public const string UsageCount = "UsageCount";

	/// <summary>メタデータの ID。</summary>
	public const string Metadata = "Metadata";

	/// <summary>説明の ID。</summary>
	public const string Description = "Description";

	/// <summary>タグの ID。</summary>
	public const string Tags = "Tags";
}