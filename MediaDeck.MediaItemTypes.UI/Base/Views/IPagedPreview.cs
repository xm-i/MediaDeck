using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// ページをめくれるプレビュー（アーカイブ・PDF）が実装するインターフェース。
/// 詳細ビューアは PageUp / PageDown と「サムネイルのページから表示」をこのインターフェースに渡します。
/// </summary>
public interface IPagedPreview {
	/// <summary>
	/// 最後のページからさらに次へ進もうとしたかどうかを取得します。
	/// 進もうとしたときに表示を出すビューアが <see cref="PastEndTracker.IsEnabled"/> を <c>true</c> にします。そのままなら、最後のページで止まります。
	/// </summary>
	public PastEndTracker PastEnd {
		get;
	}

	/// <summary>
	/// ページを進めます（負の値なら戻します）。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <param name="isContinued">キーの押しっぱなしなど、前の操作の続きかどうか。続きのときは、最後のページに着いたところで止まり、その先へは進みません。</param>
	/// <returns>めくれるページがあるか、最後のページの先との行き来で、操作を受け付けた場合は true。</returns>
	public bool MovePage(int delta, bool isContinued = false);

	/// <summary>
	/// ホイールの回転でページをめくります。1 ノッチで 1 ページで、下へ回すと次のページです。
	/// </summary>
	/// <param name="wheelDelta">回転量。下（手前）へ回した場合は負の値です。</param>
	public void TurnByWheel(int wheelDelta);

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