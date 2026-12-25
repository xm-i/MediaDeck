using MediaDeck.MediaItemTypes.Archive.Models;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// アーカイブ（ZIP / 7z / RAR 等）の中の画像を、ページとして読み出すクラス
/// </summary>
internal sealed class ArchivePageSource : IWebViewerPageSource {
	private readonly ArchivePageSession _session;
	private readonly BrowserImageConverter _imageConverter;

	/// <summary>
	/// <see cref="ArchivePageSource"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="session">アーカイブを読むセッション。このインスタンスと一緒に破棄する</param>
	/// <param name="imageConverter">ブラウザが表示できない形式の画像の変換</param>
	public ArchivePageSource(ArchivePageSession session, BrowserImageConverter imageConverter) {
		this._session = session;
		this._imageConverter = imageConverter;
	}

	/// <inheritdoc />
	public async Task<int> GetPageCountAsync(CancellationToken cancellationToken) {
		var opened = await this._session.OpenAndReadFirstPageAsync(cancellationToken).ConfigureAwait(false);
		return opened.Pages.Count;
	}

	/// <inheritdoc />
	public async Task<WebViewerPageImage> ReadPageAsync(int index, CancellationToken cancellationToken) {
		var opened = await this._session.OpenAndReadFirstPageAsync(cancellationToken).ConfigureAwait(false);
		var entryName = opened.Pages[index];
		var content = await this._session.ReadPageAsync(index, cancellationToken).ConfigureAwait(false);
		if (MediaContentTypes.IsBrowserDisplayableImage(entryName)) {
			return new WebViewerPageImage(content, MediaContentTypes.GetContentType(entryName));
		}
		return new WebViewerPageImage(await this._imageConverter.ConvertAsync(content, cancellationToken).ConfigureAwait(false), "image/jpeg");
	}

	/// <inheritdoc />
	public void Dispose() {
		this._session.Dispose();
	}
}