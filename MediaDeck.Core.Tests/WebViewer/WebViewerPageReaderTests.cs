using System.IO.Compression;
using ImageMagick;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Tests.MediaItemTypes;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.WebViewer.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerPageReader"/> と、その読み出し元の単体テスト。
/// </summary>
public sealed class WebViewerPageReaderTests : IDisposable {
	private readonly string _directory = Path.Combine(Path.GetTempPath(), $"MediaDeckWebViewerPages_{Guid.NewGuid():N}");
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly BrowserImageConverter _imageConverter;

	/// <summary>
	/// 一時フォルダーと、画像の変換を用意します。
	/// </summary>
	public WebViewerPageReaderTests() {
		Directory.CreateDirectory(this._directory);
		var pathConfig = new PathConfigModel();
		pathConfig.TemporaryFolderPath.Value = this._directory;
		this._imageConverter = new BrowserImageConverter(pathConfig, NullLogger<BrowserImageConverter>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._imageConverter.Dispose();
		Directory.Delete(this._directory, true);
	}

	/// <summary>
	/// アーカイブの画像だけを自然順のページとして返し、ブラウザが表示できない形式は JPEG に変換することを検証します。
	/// </summary>
	[Fact]
	public async Task Archive_ReturnsImagesAsPages() {
		var path = Path.Combine(this._directory, "book.zip");
		CreateArchive(path);
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image)).Returns<string, MediaType>((name, _) => !name.EndsWith(".txt", StringComparison.Ordinal));
		var archiveReader = new ArchivePageReader(typeService.Object);
		using var sut = new WebViewerPageReader(x => new ArchivePageSource(archiveReader.CreateSession(x.FilePath), this._imageConverter), this._timeProvider);
		var record = CreateRecord(1, path);

		(await sut.GetPageCountAsync(record, CancellationToken.None)).ShouldBe(3);
		var second = (await sut.ReadPageAsync(record, 1, CancellationToken.None)).ShouldNotBeNull();
		second.ContentType.ShouldBe("image/png");
		second.Content.ShouldBe("page2"u8.ToArray());
		var converted = (await sut.ReadPageAsync(record, 2, CancellationToken.None)).ShouldNotBeNull();
		converted.ContentType.ShouldBe("image/jpeg");
		new MagickImageInfo(converted.Content).Format.ShouldBe(MagickFormat.Jpeg);
		(await sut.ReadPageAsync(record, 3, CancellationToken.None)).ShouldBeNull();
		(await sut.ReadPageAsync(record, -1, CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// PDF のページを JPEG の画像として返し、読み終えると PDF を閉じることを検証します。
	/// </summary>
	[Fact]
	public async Task Pdf_ReturnsRenderedPages() {
		var renderer = new Mock<IPdfPageRenderer>();
		renderer.Setup(x => x.GetPageCountAsync(It.IsAny<CancellationToken>())).ReturnsAsync(2);
		renderer.Setup(x => x.RenderJpegAsync(1, PdfPageSource.MaxLongEdge, It.IsAny<CancellationToken>())).ReturnsAsync("jpeg"u8.ToArray());
		using var sut = new WebViewerPageReader(_ => new PdfPageSource(renderer.Object), this._timeProvider);

		var page = (await sut.ReadPageAsync(CreateRecord(1, "a.pdf"), 1, CancellationToken.None)).ShouldNotBeNull();
		page.ContentType.ShouldBe("image/jpeg");
		page.Content.ShouldBe("jpeg"u8.ToArray());

		sut.CloseAll();
		renderer.Verify(x => x.Dispose(), Times.Once);
	}

	/// <summary>
	/// 続けて読む間は同じファイルを開いたままにし、しばらく読まれないと閉じることを検証します。
	/// </summary>
	[Fact]
	public async Task Source_IsReusedAndClosedAfterIdle() {
		var sources = new List<StubPageSource>();
		using var sut = this.CreateReader(sources);
		var record = CreateRecord(1, "a.zip");

		await sut.GetPageCountAsync(record, CancellationToken.None);
		this._timeProvider.Now += WebViewerPageReader.IdleTimeout / 2;
		await sut.ReadPageAsync(record, 0, CancellationToken.None);
		this._timeProvider.Now += WebViewerPageReader.IdleTimeout / 2;
		sut.CloseIdleSources();
		sources.ShouldHaveSingleItem().IsDisposed.ShouldBeFalse();

		this._timeProvider.Now += WebViewerPageReader.IdleTimeout;
		sut.CloseIdleSources();
		sources[0].IsDisposed.ShouldBeTrue();
		await sut.ReadPageAsync(record, 0, CancellationToken.None);
		sources.Count.ShouldBe(2);
	}

	/// <summary>
	/// 読み出している間はファイルを閉じず、終わってから閉じることを検証します。
	/// </summary>
	[Fact]
	public async Task Source_IsNotClosedWhileReading() {
		var sources = new List<StubPageSource>();
		using var sut = this.CreateReader(sources);
		await sut.GetPageCountAsync(CreateRecord(1, "a.zip"), CancellationToken.None);
		sources[0].Gate = new TaskCompletionSource();
		var reading = sut.ReadPageAsync(CreateRecord(1, "a.zip"), 0, CancellationToken.None);

		sut.CloseAll();
		sources[0].IsDisposed.ShouldBeFalse();

		sources[0].Gate!.SetResult();
		(await reading).ShouldNotBeNull();
		sources[0].IsDisposed.ShouldBeTrue();
	}

	/// <summary>
	/// 開いたままにするファイルが増えすぎないよう、古いものから閉じることを検証します。
	/// </summary>
	[Fact]
	public async Task Sources_OverLimit_ClosesOldest() {
		var sources = new List<StubPageSource>();
		using var sut = this.CreateReader(sources);
		for (var i = 0; i <= WebViewerPageReader.MaxOpenSources; i++) {
			this._timeProvider.Now += TimeSpan.FromSeconds(1);
			await sut.GetPageCountAsync(CreateRecord(i, "a.zip"), CancellationToken.None);
		}

		sources.Select(x => x.IsDisposed).ShouldBe([true, .. Enumerable.Repeat(false, WebViewerPageReader.MaxOpenSources)]);
	}

	/// <summary>
	/// 画像 3 枚と、画像でないファイルを含む ZIP を作成します。
	/// </summary>
	/// <param name="path">保存先のパス</param>
	internal static void CreateArchive(string path) {
		using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
		using var tiff = new MagickImage(MagickColors.Red, 8, 8) {
			Format = MagickFormat.Tiff
		};
		foreach (var (name, content) in new[] { ("10.tiff", tiff.ToByteArray()), ("2.png", "page2"u8.ToArray()), ("1.jpg", "page1"u8.ToArray()), ("readme.txt", "text"u8.ToArray()) }) {
			using var stream = archive.CreateEntry(name).Open();
			stream.Write(content);
		}
	}

	/// <summary>
	/// 作成した読み出し元を記録する <see cref="WebViewerPageReader"/> を作成します。
	/// </summary>
	/// <param name="sources">作成した読み出し元の記録先</param>
	/// <returns>テスト対象</returns>
	private WebViewerPageReader CreateReader(List<StubPageSource> sources) {
		return new WebViewerPageReader(_ => {
			var source = new StubPageSource();
			sources.Add(source);
			return source;
		}, this._timeProvider);
	}

	/// <summary>
	/// RAW ファイルが、先頭の縮小画像ではなく本体の大きさと正しい向きで、JPEG に変換されることを検証します。
	/// </summary>
	[Fact]
	public async Task ImageConverter_WithRaw_ConvertsFullSizeImage() {
		var path = Path.Combine(this._directory, "photo.dng");
		TiffTestFile.WriteDng(path, 240, 160, orientation: 6);

		var converted = new MagickImageInfo(await this._imageConverter.GetConvertedImagePathAsync(CreateRecord(1, path), CancellationToken.None));

		converted.Format.ShouldBe(MagickFormat.Jpeg);
		converted.Width.ShouldBe(160u);
		converted.Height.ShouldBe(240u);
	}

	/// <summary>
	/// 待っていた要求がすべて取り消された変換の結果を使い回さず、キャッシュを削除したあとの要求では変換し直すことを検証します。
	/// </summary>
	[Fact]
	public async Task ImageConverter_AfterCancelledRequest_ConvertsAgain() {
		var path = Path.Combine(this._directory, "photo.tiff");
		using (var image = new MagickImage(MagickColors.Blue, 8, 8)) {
			await image.WriteAsync(path);
		}
		var record = CreateRecord(1, path);
		try {
			await this._imageConverter.GetConvertedImagePathAsync(record, new CancellationToken(true));
		} catch (OperationCanceledException) {
			// 変換が待ち始めるより先に終わった場合だけ、取り消されずに結果が返る
		}
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		while (!File.Exists(Path.Combine(this._imageConverter.CacheDirectory, BrowserImageConverter.CreateCacheFileName(record)))) {
			// 始まっていた変換は最後まで続く
			await Task.Delay(10, timeout.Token);
		}
		this._imageConverter.ClearCache();

		File.Exists(await this._imageConverter.GetConvertedImagePathAsync(record, CancellationToken.None)).ShouldBeTrue();
	}

	/// <summary>
	/// 先頭のページが壊れているアーカイブでも、ページ数と、ほかのページを返すことを検証します。
	/// </summary>
	[Fact]
	public async Task Archive_WithBrokenFirstPage_ReturnsOtherPages() {
		var path = Path.Combine(this._directory, "broken-first.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			foreach (var name in new[] { "1.jpg", "2.jpg" }) {
				using var stream = archive.CreateEntry(name).Open();
				stream.Write(new byte[1000]);
			}
		}
		// 先頭のエントリの圧縮データ（30 バイトのヘッダーとファイル名の後ろ）を、Deflate として読めない値で上書きする
		await using (var file = File.OpenWrite(path)) {
			file.Position = 30 + "1.jpg".Length;
			file.WriteByte(0xFF);
		}
		using var sut = new WebViewerPageReader(x => new ArchivePageSource(new ArchivePageSession(x.FilePath, _ => true), this._imageConverter), this._timeProvider);
		var record = CreateRecord(1, path);

		(await sut.GetPageCountAsync(record, CancellationToken.None)).ShouldBe(2);
		await Should.ThrowAsync<InvalidDataException>(() => sut.ReadPageAsync(record, 0, CancellationToken.None));
		(await sut.ReadPageAsync(record, 1, CancellationToken.None)).ShouldNotBeNull().Content.Length.ShouldBe(1000);
	}

	/// <summary>
	/// メディアアイテムを作成します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="path">ファイルのパス</param>
	/// <returns>メディアアイテム</returns>
	private static WebViewerMediaRecord CreateRecord(long id, string path) {
		return new WebViewerMediaRecord(id, MediaType.Archive, path, 0, 0, 1, null, DateTime.UnixEpoch, null, 0, null);
	}

	/// <summary>
	/// 1 ページだけを返す読み出し元
	/// </summary>
	private sealed class StubPageSource : IWebViewerPageSource {
		/// <summary>
		/// 設定した場合は、完了するまでページの読み出しを終えない
		/// </summary>
		public TaskCompletionSource? Gate {
			get;
			set;
		}

		/// <summary>
		/// 破棄されたかどうか
		/// </summary>
		public bool IsDisposed {
			get;
			private set;
		}

		/// <inheritdoc />
		public Task<int> GetPageCountAsync(CancellationToken cancellationToken) {
			return Task.FromResult(1);
		}

		/// <inheritdoc />
		public async Task<WebViewerPageImage> ReadPageAsync(int index, CancellationToken cancellationToken) {
			if (this.Gate is { } gate) {
				await gate.Task;
			}
			return new WebViewerPageImage([], "image/png");
		}

		/// <inheritdoc />
		public void Dispose() {
			this.IsDisposed = true;
		}
	}
}