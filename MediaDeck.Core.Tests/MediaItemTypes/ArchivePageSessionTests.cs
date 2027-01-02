using System.IO.Compression;
using ImageMagick;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchivePageSession"/> および先読みインデックス計算の動作を検証する単体テスト。
/// </summary>
public sealed class ArchivePageSessionTests : IDisposable {
	private readonly string _tempDir;

	/// <summary>
	/// 一時ディレクトリを作成します。
	/// </summary>
	public ArchivePageSessionTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ArchiveSessionTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);
	}

	/// <summary>
	/// 一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	private static bool IsPng(string name) {
		return name.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
	}

	private string CreateZipWithPages(string fileName, params string[] entryNames) {
		var path = Path.Combine(this._tempDir, fileName);
		using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
		foreach (var name in entryNames) {
			using var stream = archive.CreateEntry(name).Open();
			var payload = System.Text.Encoding.UTF8.GetBytes($"data:{name}");
			stream.Write(payload);
		}
		return path;
	}

	/// <summary>
	/// ZIP / 7z の両方で <see cref="ArchivePageSession.OpenAndReadFirstPageAsync"/> が 1 回のオープンのみでページ一覧と 1 ページ目を同時取得し、
	/// キャッシュヒット時は追加オープンしないことを検証します。
	/// </summary>
	[Fact]
	public async Task OpenAndReadFirstPageAsync_OpensArchiveOnlyOnceForZipAndSevenZip() {
		var zipPath = this.CreateZipWithPages("sample.zip", "p1.png", "p2.png", "note.txt");
		var zipOpenCount = 0;
		using (var zipSession = new ArchivePageSession(
			zipPath,
			IsPng,
			p => {
				Interlocked.Increment(ref zipOpenCount);
				return ArchiveFileReader.Open(p);
			})) {
			var result = await zipSession.OpenAndReadFirstPageAsync();
			result.Pages.ShouldBe(["p1.png", "p2.png"]);
			result.FirstPageBytes.ShouldBe("data:p1.png"u8.ToArray());
			zipOpenCount.ShouldBe(1);
			zipSession.IsReaderOpen.ShouldBeTrue();

			// 2 ページ目は保持済みリーダーを使うためオープン回数は増えない
			var page2 = await zipSession.ReadPageAsync(1);
			page2.ShouldBe("data:p2.png"u8.ToArray());
			zipOpenCount.ShouldBe(1);

			// 1 ページ目はキャッシュヒット
			var page1Again = await zipSession.ReadPageAsync(0);
			page1Again.ShouldBe("data:p1.png"u8.ToArray());
			zipOpenCount.ShouldBe(1);
		}

		var sevenZipPath = Path.Combine(this._tempDir, "sample.7z");
		await File.WriteAllBytesAsync(sevenZipPath, ArchiveTestFixtures.SevenZip);
		var sevenZipOpenCount = 0;
		using (var sevenZipSession = new ArchivePageSession(
			sevenZipPath,
			IsPng,
			p => {
				Interlocked.Increment(ref sevenZipOpenCount);
				return ArchiveFileReader.Open(p);
			})) {
			var result = await sevenZipSession.OpenAndReadFirstPageAsync();
			result.Pages.ShouldBe(["pages/page1.png", "pages/page2.png"]);
			result.FirstPageBytes.ShouldNotBeNull();
			result.FirstPageBytes.Length.ShouldBeGreaterThan(8);
			sevenZipOpenCount.ShouldBe(1);

			// ソリッド 7z の 2 ページ目を同じリーダーで非同期読み出ししても例外にならず再オープンしないこと
			var sevenZipPage2 = await sevenZipSession.ReadPageAsync(1);
			sevenZipPage2.Length.ShouldBeGreaterThan(8);
			sevenZipPage2[1].ShouldBe((byte)'P');
			sevenZipOpenCount.ShouldBe(1);
		}
	}

	/// <summary>
	/// <see cref="ArchivePageSession.ReleaseReader"/> でリーダーが閉じられ、キャッシュ済みページは再オープンせずに返却され、
	/// 未キャッシュページ要求時のみ自動再オープンされることを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseReader_ClosesHandleAndReopensOnlyOnCacheMiss() {
		var zipPath = this.CreateZipWithPages("release.zip", "p1.png", "p2.png", "p3.png");
		var openCount = 0;
		using var session = new ArchivePageSession(
			zipPath,
			IsPng,
			p => {
				Interlocked.Increment(ref openCount);
				return ArchiveFileReader.Open(p);
			});

		await session.OpenAndReadFirstPageAsync();
		session.IsReaderOpen.ShouldBeTrue();
		openCount.ShouldBe(1);

		session.ReleaseReader();
		session.IsReaderOpen.ShouldBeFalse();

		// キャッシュ済みページ 0 はリーダーを再オープンせず取得できる
		var cachedPage = await session.ReadPageAsync(0);
		cachedPage.ShouldBe("data:p1.png"u8.ToArray());
		session.IsReaderOpen.ShouldBeFalse();
		openCount.ShouldBe(1);

		// 未キャッシュページ 2 は自動で再オープンして取得する
		var page3 = await session.ReadPageAsync(2);
		page3.ShouldBe("data:p3.png"u8.ToArray());
		session.IsReaderOpen.ShouldBeTrue();
		openCount.ShouldBe(2);
	}

	/// <summary>
	/// <see cref="ArchivePageSession.PrefetchPageAsync"/> で先読みされたページが後続の読み出しでキャッシュヒットすることを検証します。
	/// </summary>
	[Fact]
	public async Task PrefetchPageAsync_PopulatesCacheForSubsequentReads() {
		var zipPath = this.CreateZipWithPages("prefetch.zip", "p1.png", "p2.png", "p3.png");
		var openCount = 0;
		using var session = new ArchivePageSession(
			zipPath,
			IsPng,
			p => {
				Interlocked.Increment(ref openCount);
				return ArchiveFileReader.Open(p);
			});

		await session.OpenAndReadFirstPageAsync();
		await session.PrefetchPageAsync(1);
		session.TryGetCachedPage(1, out var prefetched).ShouldBeTrue();
		prefetched.ShouldBe("data:p2.png"u8.ToArray());

		// リーダーを閉じた後でも先読み済みページは再オープンせず返る
		session.ReleaseReader();
		var read = await session.ReadPageAsync(1);
		read.ShouldBe("data:p2.png"u8.ToArray());
		openCount.ShouldBe(1);
	}

	/// <summary>
	/// 読み出しと先読みを並列実行しても排他制御により破損せず全ページ正しく取得できることを検証します。
	/// </summary>
	[Fact]
	public async Task ConcurrentReadsAndPrefetches_CompleteSafely() {
		var zipPath = this.CreateZipWithPages("concurrent.zip", "p1.png", "p2.png", "p3.png", "p4.png", "p5.png");
		using var session = new ArchivePageSession(zipPath, IsPng);
		await session.OpenAndReadFirstPageAsync();

		var tasks = Enumerable.Range(0, 5)
			.Select(async i => {
				await session.PrefetchPageAsync(i);
				var bytes = await session.ReadPageAsync(i);
				return System.Text.Encoding.UTF8.GetString(bytes);
			});

		var results = await Task.WhenAll(tasks);
		results.ShouldBe(["data:p1.png", "data:p2.png", "data:p3.png", "data:p4.png", "data:p5.png"]);
	}

	/// <summary>
	/// 画像エントリが 0 件のアーカイブでは空一覧と <c>FirstPageBytes == null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task OpenAndReadFirstPageAsync_WhenNoImageEntries_ReturnsEmptyResult() {
		var zipPath = this.CreateZipWithPages("empty_images.zip", "readme.txt", "doc.md");
		using var session = new ArchivePageSession(zipPath, IsPng);

		var result = await session.OpenAndReadFirstPageAsync();

		result.Pages.ShouldBeEmpty();
		result.FirstPageBytes.ShouldBeNull();
	}

	/// <summary>
	/// 1 ページ目だけが読めない場合も、ページ一覧を返し、ほかのページを読めることを検証します。
	/// </summary>
	[Fact]
	public async Task OpenAndReadFirstPageAsync_WhenFirstPageIsBroken_ReturnsPagesWithoutFirstPageBytes() {
		var zipPath = this.CreateZipWithPages("broken_first.zip", "p1.png", "p2.png");
		BreakFirstEntry(zipPath, "p1.png");
		using var session = new ArchivePageSession(zipPath, IsPng);

		var result = await session.OpenAndReadFirstPageAsync();

		result.Pages.ShouldBe(["p1.png", "p2.png"]);
		result.FirstPageBytes.ShouldBeNull();
		await Should.ThrowAsync<InvalidDataException>(() => session.ReadPageAsync(0));
		(await session.ReadPageAsync(1)).ShouldBe("data:p2.png"u8.ToArray());
	}

	/// <summary>
	/// そのままでは表示できない形式のページを JPEG に変換し、次に読むときは変換済みの内容を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ConvertPageToJpegAsync_ReplacesCachedPage() {
		var zipPath = Path.Combine(this._tempDir, "tga.zip");
		using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
		using (var stream = archive.CreateEntry("p1.tga").Open())
		using (var image = new MagickImage(MagickColors.Red, 40, 30)) {
			stream.Write(image.ToByteArray(MagickFormat.Tga));
		}
		using var session = new ArchivePageSession(zipPath, _ => true);
		var original = (await session.OpenAndReadFirstPageAsync()).FirstPageBytes.ShouldNotBeNull();

		var converted = await session.ConvertPageToJpegAsync(0, original);

		var info = new MagickImageInfo(converted);
		info.Format.ShouldBe(MagickFormat.Jpeg);
		info.Width.ShouldBe(40u);
		info.Height.ShouldBe(30u);
		(await session.ReadPageAsync(0)).ShouldBeSameAs(converted);
	}

	/// <summary>
	/// 表示中のページの情報を、アーカイブを読み直さずに読み取ることを検証します。
	/// </summary>
	[Fact]
	public async Task ReadPageInfoAsync_CachedPage_ReadsInfoWithoutReadingArchive() {
		var content = CreateJpeg(48, 32, "TestMaker");
		var openCount = 0;
		using var session = new ArchivePageSession(
			this.CreateZip("info.zip", ("photos/p1.jpg", content)),
			_ => true,
			p => {
				Interlocked.Increment(ref openCount);
				return ArchiveFileReader.Open(p);
			});
		await session.OpenAndReadFirstPageAsync();
		session.ReleaseReader();

		var info = await new ArchivePage(session, 0).ReadInfoAsync();

		info.FileName.ShouldBe("p1.jpg");
		info.FileSize.ShouldBe(content.Length);
		info.Resolution.ToString().ShouldBe("48×32");
		info.Metadata.Entries.ShouldContain(x => x.Value == "TestMaker");
		openCount.ShouldBe(1);
	}

	/// <summary>
	/// 表示用に変換したページでも、元の画像の情報を読み取り、キャッシュは変換済みの内容のまま残すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadPageInfoAsync_ConvertedPage_ReadsOriginalAndKeepsConvertedCache() {
		// 変換すると長辺が上限まで縮み、元の画像と大きさが変わる
		var width = DisplayableJpegConverter.MaxLongEdge + 100;
		var content = CreateJpeg(width, 8, "TestMaker");
		using var session = new ArchivePageSession(this.CreateZip("converted.zip", ("p1.jpg", content)), _ => true);
		var original = (await session.OpenAndReadFirstPageAsync()).FirstPageBytes.ShouldNotBeNull();
		var converted = await session.ConvertPageToJpegAsync(0, original);

		var info = await session.ReadPageInfoAsync(0);

		info.FileSize.ShouldBe(content.Length);
		info.Resolution.ToString().ShouldBe($"{width}×8");
		(await session.ReadPageAsync(0)).ShouldBeSameAs(converted);
	}

	/// <summary>
	/// キャッシュにないページの情報を読み取ったあと、閉じてあったリーダーは閉じ直し、開いていたリーダーは開いたままにすることを検証します。
	/// </summary>
	/// <param name="isReaderOpen">読み取る前に、リーダーを開いておくかどうか。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task ReadPageInfoAsync_UncachedPage_RestoresReaderState(bool isReaderOpen) {
		var content = CreateJpeg(20, 10, "TestMaker");
		using var session = new ArchivePageSession(this.CreateZip("uncached.zip", ("p1.jpg", content), ("p2.jpg", content)), _ => true);
		await session.OpenAndReadFirstPageAsync();
		if (!isReaderOpen) {
			session.ReleaseReader();
		}

		var info = await session.ReadPageInfoAsync(1);

		info.FileName.ShouldBe("p2.jpg");
		session.IsReaderOpen.ShouldBe(isReaderOpen);
		session.TryGetCachedPage(1, out _).ShouldBeTrue();
	}

	/// <summary>
	/// メタデータの読み取りに対応していない形式でも大きさを返し、画像として読めないページでもファイル名とファイルサイズを返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadPageInfoAsync_UnsupportedOrBrokenImage_ReturnsReadableItems() {
		using var image = new MagickImage(MagickColors.Red, 40, 30);
		var broken = "broken"u8.ToArray();
		using var session = new ArchivePageSession(this.CreateZip("partial.zip", ("p1.tga", image.ToByteArray(MagickFormat.Tga)), ("p2.jpg", broken)), _ => true);

		var tga = await session.ReadPageInfoAsync(0);
		var brokenPage = await session.ReadPageInfoAsync(1);

		tga.Resolution.ToString().ShouldBe("40×30");
		tga.Metadata.Entries.ShouldBeEmpty();
		brokenPage.FileName.ShouldBe("p2.jpg");
		brokenPage.FileSize.ShouldBe(broken.Length);
		brokenPage.Resolution.ShouldBeNull();
		brokenPage.Metadata.Entries.ShouldBeEmpty();
	}

	/// <summary>
	/// アーカイブから取り出せないページでは例外になり、ほかのページの情報は読み取れることを検証します。
	/// </summary>
	[Fact]
	public async Task ReadPageInfoAsync_BrokenEntry_ThrowsAndKeepsOtherPagesReadable() {
		var zipPath = this.CreateZipWithPages("broken_info.zip", "p1.png", "p2.png");
		BreakFirstEntry(zipPath, "p1.png");
		using var session = new ArchivePageSession(zipPath, IsPng);
		await session.OpenAndReadFirstPageAsync();

		await Should.ThrowAsync<InvalidDataException>(() => session.ReadPageInfoAsync(0));
		(await session.ReadPageInfoAsync(1)).FileName.ShouldBe("p2.png");
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => session.ReadPageInfoAsync(2));
	}

	/// <summary>
	/// 同じセッションの同じページだけを等しいとみなすことを検証します。
	/// </summary>
	[Fact]
	public void ArchivePage_SameSessionAndIndex_AreEqual() {
		var zipPath = this.CreateZipWithPages("equality.zip", "p1.png", "p2.png");
		using var session = new ArchivePageSession(zipPath, IsPng);
		using var other = new ArchivePageSession(zipPath, IsPng);

		new ArchivePage(session, 0).ShouldBe(new ArchivePage(session, 0));
		new ArchivePage(session, 0).ShouldNotBe(new ArchivePage(session, 1));
		new ArchivePage(session, 0).ShouldNotBe(new ArchivePage(other, 0));
	}

	/// <summary>
	/// 指定した内容のエントリを持つ ZIP を作ります。
	/// </summary>
	/// <param name="fileName">ZIP のファイル名。</param>
	/// <param name="entries">エントリの名前と内容。</param>
	/// <returns>ZIP のパス。</returns>
	private string CreateZip(string fileName, params (string Name, byte[] Content)[] entries) {
		var path = Path.Combine(this._tempDir, fileName);
		using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
		foreach (var (name, content) in entries) {
			using var stream = archive.CreateEntry(name).Open();
			stream.Write(content);
		}
		return path;
	}

	/// <summary>
	/// EXIF にメーカー名を持つ JPEG を作ります。
	/// </summary>
	/// <param name="width">幅。</param>
	/// <param name="height">高さ。</param>
	/// <param name="make">メーカー名。</param>
	/// <returns>JPEG の内容。</returns>
	private static byte[] CreateJpeg(uint width, uint height, string make) {
		using var image = new MagickImage(MagickColors.Blue, width, height);
		var exif = new ExifProfile();
		exif.SetValue(ExifTag.Make, make);
		image.SetProfile(exif);
		return image.ToByteArray(MagickFormat.Jpeg);
	}

	/// <summary>
	/// ZIP の指定したエントリの圧縮データを壊します。
	/// </summary>
	/// <param name="zipPath">ZIP ファイルのパス。</param>
	/// <param name="entryName">壊すエントリの名前。最初に書き込んだエントリを指定します。</param>
	private static void BreakFirstEntry(string zipPath, string entryName) {
		// ローカルヘッダーは 30 バイトとファイル名の長さで、その直後に圧縮データが続く
		var bytes = File.ReadAllBytes(zipPath);
		bytes.AsSpan(30 + entryName.Length, 4).Fill(0xFF);
		File.WriteAllBytes(zipPath, bytes);
	}

	/// <summary>
	/// <see cref="ArchivePageSession.Dispose"/> 後はリーダーとキャッシュが解放され、操作が <see cref="ObjectDisposedException"/> になることを検証します。
	/// </summary>
	[Fact]
	public async Task Dispose_ReleasesResourcesAndThrowsOnSubsequentAccess() {
		var zipPath = this.CreateZipWithPages("dispose.zip", "p1.png", "p2.png");
		var session = new ArchivePageSession(zipPath, IsPng);
		await session.OpenAndReadFirstPageAsync();

		session.Dispose();

		session.IsReaderOpen.ShouldBeFalse();
		session.TryGetCachedPage(0, out _).ShouldBeFalse();
		await Should.ThrowAsync<ObjectDisposedException>(() => session.OpenAndReadFirstPageAsync());
		await Should.ThrowAsync<ObjectDisposedException>(() => session.ReadPageAsync(1));
	}

	/// <summary>
	/// <see cref="ArchivePageReader.GetPrefetchPageIndices"/> が進行方向優先・境界クランプで先読み対象を返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 1, 5, new[] { 1 })]
	[InlineData(2, 1, 5, new[] { 3, 1 })]
	[InlineData(2, -1, 5, new[] { 1, 3 })]
	[InlineData(4, 1, 5, new[] { 3 })]
	[InlineData(0, 1, 1, new int[0])]
	public void GetPrefetchPageIndices_PrioritizesTravelDirection(int current, int lastDelta, int count, int[] expected) {
		ArchivePageReader.GetPrefetchPageIndices(current, lastDelta, count).ShouldBe(expected);
	}
}