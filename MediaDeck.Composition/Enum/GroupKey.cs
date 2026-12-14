namespace MediaDeck.Composition.Enum;

/// <summary>
/// メディア一覧のグルーピングキーを表す列挙型。
/// </summary>
public enum GroupKey {
	/// <summary>
	/// グルーピングなし
	/// </summary>
	None = 0,

	/// <summary>
	/// 作成日時
	/// </summary>
	CreationTime = 1,

	/// <summary>
	/// 更新日時
	/// </summary>
	ModifiedTime = 2,

	/// <summary>
	/// 登録日時
	/// </summary>
	RegisteredTime = 3,

	/// <summary>
	/// フォルダ
	/// </summary>
	Folder = 4,

	/// <summary>
	/// メディア種別
	/// </summary>
	MediaType = 5,

	/// <summary>
	/// 評価
	/// </summary>
	Rate = 6,

	/// <summary>
	/// ファイルサイズ
	/// </summary>
	FileSize = 7,

	/// <summary>
	/// 解像度
	/// </summary>
	Resolution = 8,

	/// <summary>
	/// 拡張子
	/// </summary>
	Extension = 9,

	/// <summary>
	/// 再生時間
	/// </summary>
	Duration = 10,

	/// <summary>
	/// 撮影日時
	/// </summary>
	TakenTime = 11,
}