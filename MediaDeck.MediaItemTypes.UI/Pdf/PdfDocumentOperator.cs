using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Pdf;

/// <summary>
/// PDF のサムネイルの作成と、ページ数・大きさの読み取りを行うクラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient, typeof(IPdfDocumentOperator))]
public class PdfDocumentOperator : IPdfDocumentOperator {
	/// <inheritdoc />
	public async Task<ThumbnailGenerationResult> CreateThumbnailsAsync(string filePath, int smallSize, int? largeSize, int pageNumber = 1) {
		return await ReadDocumentAsync<ThumbnailGenerationResult>(filePath, async document => {
			using var page = GetPage(document, pageNumber);
			var smallBytes = await RenderThumbnailAsync(page, CreateFitOptions(page, smallSize, smallSize), (uint)smallSize);

			if (largeSize is not { } ls) {
				return new(smallBytes, null);
			}

			var largeOptions = page.Size.Width >= page.Size.Height
				? new PdfPageRenderOptions { DestinationWidth = (uint)ls }
				: new PdfPageRenderOptions { DestinationHeight = (uint)ls };
			return new(smallBytes, await RenderThumbnailAsync(page, largeOptions, (uint)ls));
		});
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

	/// <summary>
	/// PDF を開いて処理を行い、終わったらすぐにファイルを閉じます。
	/// </summary>
	/// <remarks>
	/// <see cref="PdfDocument"/> には閉じる手段がなく、ファイルから直接読み込むと、メモリーが回収されるまで開いたままになって、
	/// 解析したばかりの PDF の移動や削除ができないことがある。自分で開いたストリームを渡し、処理のあとに閉じる。
	/// </remarks>
	/// <typeparam name="T">処理の結果の型</typeparam>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="action">開いた文書を使う処理。文書やページを処理の外へ持ち出さないこと</param>
	/// <returns>処理の結果</returns>
	private static async Task<T> ReadDocumentAsync<T>(string filePath, Func<PdfDocument, Task<T>> action) {
		await using var fileStream = new FileStream(
			filePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.ReadWrite | FileShare.Delete,
			bufferSize: 4096,
			FileOptions.Asynchronous | FileOptions.RandomAccess);
		using var randomAccessStream = fileStream.AsRandomAccessStream();
		return await action(await PdfDocument.LoadFromStreamAsync(randomAccessStream));
	}

	/// <summary>
	/// 文書からページを取り出します。
	/// </summary>
	/// <param name="document">文書</param>
	/// <param name="pageNumber">ページ番号（1 始まり）</param>
	/// <returns>ページ。使い終わったら破棄してください</returns>
	private static PdfPage GetPage(PdfDocument document, int pageNumber) {
		if (document.PageCount < pageNumber || pageNumber < 1) {
			throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number is out of range.");
		}

		return document.GetPage((uint)pageNumber - 1);
	}

	/// <summary>
	/// ページを描画して、サムネイルの形式に変換します。
	/// </summary>
	/// <param name="page">描画するページ</param>
	/// <param name="options">描画オプション</param>
	/// <param name="maxSize">サムネイルの長辺の上限</param>
	/// <returns>サムネイル</returns>
	private static async Task<byte[]> RenderThumbnailAsync(PdfPage page, PdfPageRenderOptions options, uint maxSize) {
		var rendered = await RenderPageToBytesAsync(page, options);
		// サムネイルを選ぶ画面では UI スレッドから呼ばれるため、時間のかかる変換は別のスレッドで行う
		return await Task.Run(() => ThumbnailImageUtility.CreateThumbnailFromBytes(rendered, maxSize));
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
		return await ReadDocumentAsync(filePath, document => {
			var properties = new PdfProperties {
				PageCount = (int)document.PageCount
			};

			if (document.PageCount > 0) {
				using var page = document.GetPage(0);
				properties.Width = page.Size.Width;
				properties.Height = page.Size.Height;
			}

			return Task.FromResult(properties);
		});
	}
}