namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ページをめくって読めるファイル 1 つ分の、ページの読み出し元
/// </summary>
internal interface IWebViewerPageSource : IDisposable {
	/// <summary>
	/// ページ数を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ページ数。読めるページがない場合は 0</returns>
	public Task<int> GetPageCountAsync(CancellationToken cancellationToken);

	/// <summary>
	/// ページの画像を読み出します。
	/// </summary>
	/// <param name="index">ページの位置（0 始まり）。ページ数より小さい値を渡す</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ブラウザが表示できる形式の画像</returns>
	public Task<WebViewerPageImage> ReadPageAsync(int index, CancellationToken cancellationToken);
}