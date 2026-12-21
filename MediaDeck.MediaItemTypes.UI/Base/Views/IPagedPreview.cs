namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// ページをめくれるプレビュー（アーカイブ・PDF）が実装するインターフェース。
/// 詳細ビューアは PageUp / PageDown と「サムネイルのページから表示」をこのインターフェースに渡します。
/// </summary>
public interface IPagedPreview {
	/// <summary>
	/// ページを進めます（負の値なら戻します）。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <returns>めくれるページがあり、操作を受け付けた場合は true。</returns>
	public bool MovePage(int delta);

	/// <summary>
	/// 指定したエントリのページを表示します（アーカイブの「サムネイルのページから表示」など）。
	/// ページの一覧をまだ読み込んでいない場合は、読み込み終えてから表示します。
	/// </summary>
	/// <param name="entryName">表示するエントリ名。見つからない場合は先頭のページのままにする。</param>
	/// <returns>操作を受け付けた場合は true。</returns>
	public bool ShowEntry(string entryName);

	/// <summary>
	/// 指定したページ番号のページを表示します（PDF の「サムネイルのページから表示」など）。
	/// ページ数をまだ読み込んでいない場合は、読み込み終えてから表示します。
	/// ページ番号で表示できないプレビューは何もせず false を返します。
	/// </summary>
	/// <param name="pageNumber">表示するページ番号（1 始まり）。範囲外の番号は先頭・末尾のページにする。</param>
	/// <returns>操作を受け付けた場合は true。</returns>
	public bool ShowPage(int pageNumber) {
		return false;
	}
}