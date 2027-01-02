namespace MediaDeck.Composition.Enum;

/// <summary>
/// 日時のフィルターで比べる日時。フィルターの設定に数値で保存するため、一度公開した値は変えない。
/// </summary>
/// <remarks>
/// 名前は <see cref="Tables.MediaItem"/> の日時のプロパティ名と揃えており、表示名のリソース（<c>SearchProperty_*</c>）を引くのにも使います。
/// </remarks>
public enum DateTimeFilterTarget {
	/// <summary>
	/// 撮影日時（ないファイルもある）。
	/// </summary>
	TakenTime = 0,

	/// <summary>
	/// 作成日時。
	/// </summary>
	CreationTime = 1,

	/// <summary>
	/// 更新日時。
	/// </summary>
	ModifiedTime = 2,

	/// <summary>
	/// 登録日時。
	/// </summary>
	RegisteredTime = 3,

	/// <summary>
	/// 最終アクセス日時。
	/// </summary>
	LastAccessTime = 4,

	/// <summary>
	/// 最終閲覧日時（開いた記録がないファイルもある）。
	/// </summary>
	LastViewedTime = 5
}