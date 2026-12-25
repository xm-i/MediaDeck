using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Pdf;

[Inject(InjectServiceLifetime.Transient, typeof(IPdfDocumentOperator))]
public class PdfDocumentOperator : IPdfDocumentOperator {
	/// <summary>
	/// サムネイル作成
	/// </summary>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="width">サムネイル幅</param>
	/// <param name="height">サムネイル高さ</param>
	/// <param name="pageNumber">サムネイルにするページ番号</param>
	/// <returns>作成されたサムネイルのバイト配列</returns>
	public async Task<byte[]> CreateThumbnailAsync(string filePath, int width, int height, int pageNumber = 1) {
		using var page = await LoadPageAsync(filePath, pageNumber);
		return await RenderPageToBytesAsync(page, CreateFitOptions(page, width, height));
	}

	/// <inheritdoc />
	public async Task<ThumbnailGenerationResult> CreateThumbnailsAsync(string filePath, int smallSize, int? largeSize, int pageNumber = 1) {
		using var page = await LoadPageAsync(filePath, pageNumber);
		var smallBytes = await RenderPageToBytesAsync(page, CreateFitOptions(page, smallSize, smallSize));

		if (largeSize is not { } ls) {
			return new(smallBytes, null);
		}

		var largeOptions = page.Size.Width >= page.Size.Height
			? new PdfPageRenderOptions { DestinationWidth = (uint)ls }
			: new PdfPageRenderOptions { DestinationHeight = (uint)ls };
		var largeRawBytes = await RenderPageToBytesAsync(page, largeOptions);
		var largeBytes = ThumbnailImageUtility.CreateLargeThumbnailFromBytes(largeRawBytes, (uint)ls);
		return new(smallBytes, largeBytes);
	}

	/// <summary>
	/// ページの縦横比を保ったまま、指定した枠に収まるように描画するオプションを作成します。
	/// 幅と高さの両方に枠の大きさを指定すると、ページが枠の形に引き伸ばされるため使用します。
	/// </summary>
	/// <param name="page">描画するページ</param>
	/// <param name="maxWidth">枠の幅</param>
	/// <param name="maxHeight">枠の高さ</param>
	/// <returns>描画オプション</returns>
	private static PdfPageRenderOptions CreateFitOptions(PdfPage page, int maxWidth, int maxHeight) {
		var (width, height) = PdfRenderSize.FitWithin(page.Size.Width, page.Size.Height, maxWidth, maxHeight);
		return new PdfPageRenderOptions {
			DestinationWidth = width,
			DestinationHeight = height
		};
	}

	private static async Task<PdfPage> LoadPageAsync(string filePath, int pageNumber) {
		var file = await StorageFile.GetFileFromPathAsync(filePath);
		var pdfDoc = await PdfDocument.LoadFromFileAsync(file);

		if (pdfDoc.PageCount < pageNumber || pageNumber < 1) {
			throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number is out of range.");
		}

		return pdfDoc.GetPage((uint)pageNumber - 1);
	}

	private static async Task<byte[]> RenderPageToBytesAsync(PdfPage page, PdfPageRenderOptions options) {
		using var stream = new InMemoryRandomAccessStream();
		await page.RenderToStreamAsync(stream, options);

		var buffer = new byte[stream.Size];
		await stream.ReadAsync(buffer.AsBuffer(), (uint)stream.Size, InputStreamOptions.None);
		return buffer;
	}

	/// <inheritdoc />
	public IPdfPageRenderer CreatePageRenderer(string filePath) {
		return new PdfPageRenderer(filePath);
	}

	/// <summary>
	/// PDFのプロパティ取得
	/// </summary>
	/// <param name="filePath">ファイルパス</param>
	/// <returns>PDFプロパティ</returns>
	public async Task<PdfProperties> GetPdfPropertiesAsync(string filePath) {
		var file = await StorageFile.GetFileFromPathAsync(filePath);
		var pdfDoc = await PdfDocument.LoadFromFileAsync(file);

		var properties = new PdfProperties {
			PageCount = (int)pdfDoc.PageCount
		};

		if (pdfDoc.PageCount > 0) {
			using var page = pdfDoc.GetPage(0);
			properties.Width = page.Size.Width;
			properties.Height = page.Size.Height;
		}

		return properties;
	}
}