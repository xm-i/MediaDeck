namespace MediaDeck.Composition.Enum;

public enum SortItemKey {
	FilePath,
	CreationTime,
	ModifiedTime,
	LastAccessTime,
	RegisteredTime,
	FileSize,
	Location,
	Rate,
	Resolution,
	UsageCount,
	Duration,
	/// <summary>
	/// ランダム
	/// </summary>
	Random,
	/// <summary>
	/// 撮影日時（保存済みの設定の値を変えないよう末尾に追加。表示順ではランダムより前に並べる）
	/// </summary>
	TakenTime,
	/// <summary>
	/// 最終閲覧日時（MediaDeck で最後に開いた日時）
	/// </summary>
	LastViewedTime,
	/// <summary>
	/// カスタムプロパティ。どのプロパティかは、並べ替え項目の <c>CustomPropertyId</c> で決める
	/// </summary>
	CustomProperty,
	/// <summary>
	/// ファイル名（フォルダを含まない。保存済みの設定の値を変えないよう、これより下も末尾に追加している）
	/// </summary>
	FileName,
	/// <summary>
	/// お気に入り
	/// </summary>
	Favorite,
	/// <summary>
	/// メディアタイプ
	/// </summary>
	MediaType,
	/// <summary>
	/// 拡張子
	/// </summary>
	Extension,
	/// <summary>
	/// ファイルのあるフォルダ
	/// </summary>
	Folder
}