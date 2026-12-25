using MediaDeck.MediaItemTypes.Pdf.Models;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// PDF のページを画像にして読み出すクラス
/// </summary>
internal sealed class PdfPageSource : IWebViewerPageSource {
	/// <summary>
	/// 画像の長辺の大きさ（px）。スマートフォンで拡大しても文字を読める大きさにする
	/// </summary>
	public const int MaxLongEdge = 2400;

	private readonly IPdfPageRenderer _renderer;

	/// <summary>
	/// <see cref="PdfPageSource"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="renderer">PDF のページを画像にする処理。このインスタンスと一緒に破棄する</param>
	public PdfPageSource(IPdfPageRenderer renderer) {
		this._renderer = renderer;
	}

	/// <inheritdoc />
	public Task<int> GetPageCountAsync(CancellationToken cancellationToken) {
		return this._renderer.GetPageCountAsync(cancellationToken);
	}

	/// <inheritdoc />
	public async Task<WebViewerPageImage> ReadPageAsync(int index, CancellationToken cancellationToken) {
		return new WebViewerPageImage(await this._renderer.RenderJpegAsync(index, MaxLongEdge, cancellationToken).ConfigureAwait(false), "image/jpeg");
	}

	/// <inheritdoc />
	public void Dispose() {
		this._renderer.Dispose();
	}
}