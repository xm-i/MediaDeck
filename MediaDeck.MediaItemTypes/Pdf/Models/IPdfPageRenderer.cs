using System.Threading;
using System.Threading.Tasks;

namespace MediaDeck.MediaItemTypes.Pdf.Models;

/// <summary>
/// 開いた PDF のページを、続けて画像にするためのインターフェース。破棄すると PDF を閉じます。
/// </summary>
public interface IPdfPageRenderer : IDisposable {
	/// <summary>
	/// ページ数を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ数。</returns>
	public Task<int> GetPageCountAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// ページを JPEG の画像にします。
	/// </summary>
	/// <param name="index">ページ位置（0 始まり）。</param>
	/// <param name="maxSide">画像の長辺の大きさ（ピクセル）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>JPEG の内容。</returns>
	public Task<byte[]> RenderJpegAsync(int index, int maxSide, CancellationToken cancellationToken = default);
}