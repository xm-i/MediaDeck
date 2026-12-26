namespace MediaDeck.Composition.Enum;

/// <summary>
/// カレンダー表示で、ファイルをどの日付に並べるかの基準。
/// </summary>
/// <remarks>
/// 名前は <see cref="Tables.MediaItem"/> の日時のプロパティ名（閲覧日時は <see cref="Tables.MediaItemViewHistory"/> のもの）と揃えており、表示名のリソース（<c>SearchProperty_*</c>）を引くのにも使います。
/// </remarks>
public enum CalendarDateBasis {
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
	/// 閲覧日時。何度も開いたファイルは、開いたすべての日に並べる（開いた記録がないファイルもある）。
	/// </summary>
	ViewedTime = 5,
}