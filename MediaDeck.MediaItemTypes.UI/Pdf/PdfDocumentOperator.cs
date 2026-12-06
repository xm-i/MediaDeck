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
		var options = new PdfPageRenderOptions {
			DestinationWidth = (uint)width,
			DestinationHeight = (uint)height
		};
		return await RenderPageToBytesAsync(page, options);
	}

	/// <inheritdoc />
	public async Task<ThumbnailGenerationResult> CreateThumbnailsAsync(string filePath, int smallSize, int? largeSize, int pageNumber = 1) {
		using var page = await LoadPageAsync(filePath, pageNumber);
		var smallOptions = new PdfPageRenderOptions {
			DestinationWidth = (uint)smallSize,
			DestinationHeight = (uint)smallSize
		};
		var smallBytes = await RenderPageToBytesAsync(page, smallOptions);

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