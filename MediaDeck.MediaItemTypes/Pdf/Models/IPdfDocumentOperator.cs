using System.Threading.Tasks;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Pdf.Models;

public interface IPdfDocumentOperator {
	/// <summary>
	/// 小さいサムネイルおよび（指定時）大きいサムネイルを作成します。
	/// </summary>
	/// <param name="filePath">PDFファイルパス</param>
	/// <param name="smallSize">小さいサムネイルのサイズ</param>
	/// <param name="largeSize">大きいサムネイルの生成サイズ（生成しない場合は null）</param>
	/// <param name="pageNumber">サムネイルにするページ番号</param>
	/// <returns>生成結果</returns>
	public Task<ThumbnailGenerationResult> CreateThumbnailsAsync(string filePath, int smallSize, int? largeSize, int pageNumber = 1);

	public Task<PdfProperties> GetPdfPropertiesAsync(string filePath);

	/// <summary>
	/// ページを続けて画像にするために、PDF を開きます。
	/// </summary>
	/// <param name="filePath">PDFファイルパス</param>
	/// <returns>ページを画像にする処理。使い終えたら破棄する</returns>
	public IPdfPageRenderer CreatePageRenderer(string filePath);
}

public class PdfProperties {
	public int PageCount {
		get; set;
	}
	public double Width {
		get; set;
	}
	public double Height {
		get; set;
	}
}