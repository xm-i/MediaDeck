using System.Threading;
using System.Threading.Tasks;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Windows.Graphics.Imaging;

namespace MediaDeck.MediaItemTypes.UI.Pdf;

/// <summary>
/// <see cref="PdfPageSession"/> で開いた PDF のページを、続けて JPEG の画像にするクラス。
/// </summary>
internal sealed class PdfPageRenderer : IPdfPageRenderer {
	private readonly PdfPageSession _session;

	/// <summary>
	/// <see cref="PdfPageRenderer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filePath">PDF ファイルのパス。</param>
	public PdfPageRenderer(string filePath) {
		this._session = new PdfPageSession(filePath, BitmapEncoder.JpegEncoderId);
	}

	/// <inheritdoc />
	public Task<int> GetPageCountAsync(CancellationToken cancellationToken = default) {
		return this._session.OpenAsync(cancellationToken);
	}

	/// <inheritdoc />
	public async Task<byte[]> RenderJpegAsync(int index, int maxSide, CancellationToken cancellationToken = default) {
		var page = await this._session.RenderPageAsync(index, maxSide, maxSide, cancellationToken).ConfigureAwait(false);
		return page.Bytes;
	}

	/// <inheritdoc />
	public void Dispose() {
		this._session.Dispose();
	}
}