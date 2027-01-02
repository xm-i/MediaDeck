namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// フィルター条件作成ビューの種類を表す列挙型。
/// </summary>
public enum FilterCreatorKind {
	/// <summary>
	/// タグフィルター
	/// </summary>
	Tag,

	/// <summary>
	/// ファイルパスフィルター
	/// </summary>
	FilePath,

	/// <summary>
	/// メディアタイプフィルター
	/// </summary>
	MediaType,

	/// <summary>
	/// 評価フィルター
	/// </summary>
	Rate,

	/// <summary>
	/// 解像度フィルター
	/// </summary>
	Resolution,

	/// <summary>
	/// 再生時間フィルター
	/// </summary>
	Duration,

	/// <summary>
	/// 座標フィルター
	/// </summary>
	Location,

	/// <summary>
	/// フォルダグループフィルター
	/// </summary>
	FolderGroup,

	/// <summary>
	/// ファイル存在フィルター
	/// </summary>
	Exists,

	/// <summary>
	/// お気に入りフィルター
	/// </summary>
	Favorite,

	/// <summary>
	/// 日時フィルター
	/// </summary>
	DateTime,

	/// <summary>
	/// ファイルサイズフィルター
	/// </summary>
	FileSize,

	/// <summary>
	/// 拡張子フィルター
	/// </summary>
	Extension,

	/// <summary>
	/// 使用回数フィルター
	/// </summary>
	UsageCount,

	/// <summary>
	/// 撮影機材フィルター
	/// </summary>
	Camera,

	/// <summary>
	/// 説明フィルター
	/// </summary>
	Description,

	/// <summary>
	/// カスタムプロパティフィルター
	/// </summary>
	CustomProperty,

	/// <summary>
	/// クラウドのみのファイルのフィルター
	/// </summary>
	CloudOnly
}