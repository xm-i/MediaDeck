using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Pdf;

/// <summary>
/// 描画した PDF ページを表します。
/// </summary>
/// <param name="Index">ページ位置（0 始まり）。</param>
/// <param name="Bytes">描画した画像のバイト列。</param>
/// <param name="PixelWidth">描画した画像の幅（ピクセル）。</param>
/// <param name="PixelHeight">描画した画像の高さ（ピクセル）。</param>
/// <param name="PageWidth">ページの幅（DIP）。表示領域が変わったときの描き直しの判定に使います。</param>
/// <param name="PageHeight">ページの高さ（DIP）。</param>
public sealed record PdfRenderedPage(int Index, byte[] Bytes, uint PixelWidth, uint PixelHeight, double PageWidth, double PageHeight);

/// <summary>
/// 詳細ビューアで PDF を閲覧する間、文書を開いたまま保持してページを描画するセッション。
/// 描画したページは少数だけキャッシュし、ページめくりと先読みを速くします。
/// 文書の読み込みと描画は 1 つずつ順番に行います。
/// </summary>
/// <remarks>
/// ファイルは削除・名前の変更を妨げない共有モードで開きます。操作がしばらくないときは <see cref="TryReleaseDocument"/> で閉じ、
/// 次に描画するときに開き直します。
/// </remarks>
public sealed class PdfPageSession : IDisposable {
	/// <summary>
	/// キャッシュする描画済みページの最大数（表示中のページと前後のページ）。
	/// </summary>
	public const int MaxCachedPages = 3;

	private readonly string _filePath;
	private readonly Guid _encoderId;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly LinkedList<PdfRenderedPage> _cache = new();
	private FileStream? _fileStream;
	private IRandomAccessStream? _randomAccessStream;
	private PdfDocument? _document;
	private int _disposed;

	/// <summary>
	/// <see cref="PdfPageSession"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filePath">PDF ファイルのパス。</param>
	/// <param name="encoderId">描画した画像の形式（<see cref="BitmapEncoder"/> のエンコーダー ID）。省略した場合は PNG。</param>
	public PdfPageSession(string filePath, Guid? encoderId = null) {
		ArgumentException.ThrowIfNullOrEmpty(filePath);
		this._filePath = filePath;
		this._encoderId = encoderId ?? BitmapEncoder.PngEncoderId;
	}

	/// <summary>
	/// 対象の PDF ファイルのパスを取得します。
	/// </summary>
	public string FilePath {
		get {
			return this._filePath;
		}
	}

	/// <summary>
	/// 文書を開いてページ数を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ数。</returns>
	public async Task<int> OpenAsync(CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);
		await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			var document = await this.EnsureDocumentAsync(cancellationToken).ConfigureAwait(false);
			return (int)document.PageCount;
		} finally {
			this.ReleaseGate();
		}
	}

	/// <summary>
	/// 指定したページを、表示領域に合わせた大きさで描画します。
	/// 同じページを同じ大きさ以上で描画済みであれば、キャッシュを返します。
	/// </summary>
	/// <param name="index">ページ位置（0 始まり）。</param>
	/// <param name="viewportPixelWidth">表示領域の幅（物理ピクセル）。分からない場合は 0。</param>
	/// <param name="viewportPixelHeight">表示領域の高さ（物理ピクセル）。分からない場合は 0。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>描画したページ。</returns>
	public async Task<PdfRenderedPage> RenderPageAsync(int index, double viewportPixelWidth, double viewportPixelHeight, CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);
		await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			var document = await this.EnsureDocumentAsync(cancellationToken).ConfigureAwait(false);
			ArgumentOutOfRangeException.ThrowIfNegative(index);
			ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, (int)document.PageCount);

			using var page = document.GetPage((uint)index);
			var pageWidth = page.Size.Width;
			var pageHeight = page.Size.Height;
			var (width, height) = PdfRenderSize.FitViewport(pageWidth, pageHeight, viewportPixelWidth, viewportPixelHeight);
			if (this.TryGetCachedPage(index, width, height) is { } cached) {
				return cached;
			}

			using var stream = new InMemoryRandomAccessStream();
			var options = new PdfPageRenderOptions {
				DestinationWidth = width,
				DestinationHeight = height,
				BitmapEncoderId = this._encoderId
			};
			await page.RenderToStreamAsync(stream, options).AsTask(cancellationToken).ConfigureAwait(false);

			var bytes = new byte[stream.Size];
			stream.Seek(0);
			await stream.ReadAsync(bytes.AsBuffer(), (uint)stream.Size, InputStreamOptions.None).AsTask(cancellationToken).ConfigureAwait(false);

			var rendered = new PdfRenderedPage(index, bytes, width, height, pageWidth, pageHeight);
			this.AddToCache(rendered);
			return rendered;
		} finally {
			this.ReleaseGate();
		}
	}

	/// <summary>
	/// 指定したページを描画してキャッシュに入れます（先読み）。
	/// </summary>
	/// <param name="index">ページ位置（0 始まり）。</param>
	/// <param name="viewportPixelWidth">表示領域の幅（物理ピクセル）。</param>
	/// <param name="viewportPixelHeight">表示領域の高さ（物理ピクセル）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>非同期タスク。</returns>
	public async Task PrefetchPageAsync(int index, double viewportPixelWidth, double viewportPixelHeight, CancellationToken cancellationToken = default) {
		await this.RenderPageAsync(index, viewportPixelWidth, viewportPixelHeight, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 描画中でなければ文書とファイルを閉じます。描画済みのキャッシュは残し、次に描画するときに開き直します。
	/// </summary>
	/// <returns>閉じた（または開いていなかった）場合は <c>true</c>。描画中で閉じられなかった場合は <c>false</c>。</returns>
	public bool TryReleaseDocument() {
		if (!this._gate.Wait(0)) {
			return false;
		}
		try {
			this.CloseDocument();
			return true;
		} finally {
			this._gate.Release();
		}
	}

	/// <inheritdoc/>
	public void Dispose() {
		if (Interlocked.Exchange(ref this._disposed, 1) != 0) {
			return;
		}
		// 描画中の場合は、その処理が終わるときに閉じる（ReleaseGate を参照）
		if (this._gate.Wait(0)) {
			try {
				this.CloseDocument();
				this._cache.Clear();
			} finally {
				this._gate.Release();
			}
		}
	}

	/// <summary>
	/// 文書を開いていなければ開いて返します。呼び出し元で排他を取っておく必要があります。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>開いた文書。</returns>
	private async Task<PdfDocument> EnsureDocumentAsync(CancellationToken cancellationToken) {
		if (this._document is { } opened) {
			return opened;
		}

		var fileStream = new FileStream(
			this._filePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.ReadWrite | FileShare.Delete,
			bufferSize: 4096,
			FileOptions.Asynchronous | FileOptions.RandomAccess);
		var randomAccessStream = fileStream.AsRandomAccessStream();
		try {
			var document = await PdfDocument.LoadFromStreamAsync(randomAccessStream).AsTask(cancellationToken).ConfigureAwait(false);
			this._fileStream = fileStream;
			this._randomAccessStream = randomAccessStream;
			this._document = document;
			return document;
		} catch {
			randomAccessStream.Dispose();
			await fileStream.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}

	/// <summary>
	/// 同じページを指定の大きさ以上で描画したキャッシュがあれば、最近使ったものとして返します。
	/// </summary>
	/// <param name="index">ページ位置（0 始まり）。</param>
	/// <param name="width">必要な幅。</param>
	/// <param name="height">必要な高さ。</param>
	/// <returns>キャッシュ。ない場合は null。</returns>
	private PdfRenderedPage? TryGetCachedPage(int index, uint width, uint height) {
		for (var node = this._cache.First; node != null; node = node.Next) {
			var page = node.Value;
			if (page.Index == index && page.PixelWidth >= width && page.PixelHeight >= height) {
				this._cache.Remove(node);
				this._cache.AddFirst(node);
				return page;
			}
		}
		return null;
	}

	/// <summary>
	/// 描画したページをキャッシュに入れます。同じページの古い描画は置き換え、上限を超えたら最も古いものから捨てます。
	/// </summary>
	/// <param name="page">描画したページ。</param>
	private void AddToCache(PdfRenderedPage page) {
		var node = this._cache.First;
		while (node != null) {
			var next = node.Next;
			if (node.Value.Index == page.Index) {
				this._cache.Remove(node);
			}
			node = next;
		}
		this._cache.AddFirst(page);
		while (this._cache.Count > MaxCachedPages) {
			this._cache.RemoveLast();
		}
	}

	/// <summary>
	/// 排他を解放します。処理中に破棄された場合は、ここで文書を閉じます。
	/// </summary>
	private void ReleaseGate() {
		if (Volatile.Read(ref this._disposed) != 0) {
			this.CloseDocument();
			this._cache.Clear();
		}
		this._gate.Release();
	}

	/// <summary>
	/// 文書とファイルを閉じます。呼び出し元で排他を取っておく必要があります。
	/// </summary>
	private void CloseDocument() {
		this._document = null;
		this._randomAccessStream?.Dispose();
		this._randomAccessStream = null;
		this._fileStream?.Dispose();
		this._fileStream = null;
	}
}