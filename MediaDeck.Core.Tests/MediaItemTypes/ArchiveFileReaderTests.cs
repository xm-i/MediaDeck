using System.Globalization;
using System.IO.Compression;
using System.Text;
using MediaDeck.MediaItemTypes.Archive.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// テストで使うアーカイブのバイト列。
/// </summary>
internal static class ArchiveTestFixtures {
	/// <summary>
	/// 7z アーカイブ。中身は <c>pages/</c>（ディレクトリ）、<c>pages/page1.png</c>（3x2）、<c>pages/page2.png</c>（1x1）、<c>readme.txt</c>。
	/// </summary>
	public static byte[] SevenZip {
		get {
			return Convert.FromBase64String("N3q8ryccAASAj47kAwEAAAAAAAAWAAAAAAAAAGljNe3gAJIAaF0ARJQFxHon9vfuiY5QkIizqtVQIRkyP6SkDKFkPzVyI7Sy5QhJk0OoDK4kUlZ+3HdiRsFjD2i1UZv5XJ7JZM/di75LXZPOc78wRdBHba/y9XAMPEeYZQ9mDsPUTQkQCMb5oiSuMHfCqbEA4ADaAItdAACBMweuD9ReV/1CEPoia/m6TJqG7ZRJXuHTV0vp/dwpHixU4pgWg2JeZh3Jz86Vwr/+Q/cuUmDSCe22mw7G7qEZq8WidTv8UPpJX2W6UIOhxB77TjgJ+lwj2rojoAb3OmOc8ibuZP3s3f6o+kyNjQZLfwFQpHbLjs+swbFRjZ8bcXHyu01QcVoAAAAAFwZwAQmAkwAHCwEAASEhARgMgNsAAA==");
		}
	}
}

/// <summary>
/// <see cref="ArchiveFileReader"/> のテスト。
/// </summary>
public sealed class ArchiveFileReaderTests : IDisposable {
	private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47];
	private readonly string _tempDir;

	/// <summary>
	/// 一時ディレクトリを作成します。
	/// </summary>
	public ArchiveFileReaderTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ArchiveReaderTests_{Guid.NewGuid():N}");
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

	/// <summary>
	/// 7z アーカイブのファイルエントリだけが自然順で列挙され、内容を読み出せることを検証します。
	/// </summary>
	[Fact]
	public void Open_SevenZip_ListsFileEntriesAndReadsContent() {
		var path = Path.Combine(this._tempDir, "sample.7z");
		File.WriteAllBytes(path, ArchiveTestFixtures.SevenZip);

		using var reader = ArchiveFileReader.Open(path);

		reader.EntryNames.ShouldBe(["pages/page1.png", "pages/page2.png", "readme.txt"]);
		reader.GetEntryNames(x => x.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).ShouldBe(["pages/page1.png", "pages/page2.png"]);
		reader.Contains("pages/page2.png").ShouldBeTrue();
		reader.Contains("pages").ShouldBeFalse();

		using var stream = reader.OpenEntry("pages/page1.png");
		using var ms = new MemoryStream();
		stream.CopyTo(ms);
		ms.ToArray().Take(4).ShouldBe(PngSignature);

		using var text = new StreamReader(reader.OpenEntry("readme.txt"));
		text.ReadToEnd().ShouldBe("hello");
	}

	/// <summary>
	/// ZIP アーカイブではディレクトリエントリが除外され、存在しないエントリの読み出しは例外になることを検証します。
	/// </summary>
	[Fact]
	public void Open_Zip_SkipsDirectoriesAndThrowsForMissingEntry() {
		var path = Path.Combine(this._tempDir, "sample.ZIP");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			archive.CreateEntry("dir/");
			using var writer = new StreamWriter(archive.CreateEntry("dir/a.txt").Open());
			writer.Write("a");
		}

		using var reader = ArchiveFileReader.Open(path);

		reader.EntryNames.ShouldBe(["dir/a.txt"]);
		Should.Throw<FileNotFoundException>(() => reader.OpenEntry("missing.jpg"));
	}

	/// <summary>
	/// ZIP アーカイブのエントリが格納順ではなく自然順で列挙され、元のエントリ名で読み出せることを検証します。
	/// </summary>
	[Fact]
	public void Open_Zip_ListsEntriesInNaturalOrderAndOpensByOriginalName() {
		var path = Path.Combine(this._tempDir, "natural.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			foreach (var name in new[] { "m1.jpg", "m10.jpg", "m2.jpg", "dir/p10.jpg", "dir/p2.jpg", "dir/p1.jpg", "readme.txt" }) {
				using var writer = new StreamWriter(archive.CreateEntry(name).Open());
				writer.Write($"content:{name}");
			}
		}

		using var reader = ArchiveFileReader.Open(path);

		reader.EntryNames.ShouldBe(["dir/p1.jpg", "dir/p2.jpg", "dir/p10.jpg", "m1.jpg", "m2.jpg", "m10.jpg", "readme.txt"]);
		reader.GetEntryNames(x => x.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
			.ShouldBe(["dir/p1.jpg", "dir/p2.jpg", "dir/p10.jpg", "m1.jpg", "m2.jpg", "m10.jpg"]);

		using var text = new StreamReader(reader.OpenEntry("m2.jpg"));
		text.ReadToEnd().ShouldBe("content:m2.jpg");
	}

	/// <summary>
	/// 文字コードの印がない ZIP で、名前が日本語のエントリが 1 つにまとまらず、すべて読み出せることを検証します。
	/// </summary>
	[Fact]
	public void Open_ZipWithoutUtf8Flag_KeepsAllEntries() {
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		var path = Path.Combine(this._tempDir, "names.zip");
		string[] names = ["上.jpg", "下.jpg", "表紙.jpg"];
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create, Encoding.GetEncoding(932))) {
			foreach (var name in names) {
				using var writer = new StreamWriter(archive.CreateEntry(name).Open());
				writer.Write(name);
			}
		}

		using var reader = ArchiveFileReader.Open(path);

		reader.EntryNames.Select(name => {
			using var text = new StreamReader(reader.OpenEntry(name));
			return text.ReadToEnd();
		}).ShouldBe(names, ignoreOrder: true);
	}

	/// <summary>
	/// 文字コードの印がないエントリ名を、UTF-8 として正しければ UTF-8、それ以外は指定した文字コードで読むことを検証します。
	/// </summary>
	/// <param name="codePage">エントリ名を書いた文字コードのコードページ。</param>
	[Theory]
	[InlineData(932)]
	[InlineData(65001)]
	public void ZipEntryNameEncoding_SelectsEncodingByContent(int codePage) {
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		var target = new ZipEntryNameEncoding(Encoding.GetEncoding(932));

		foreach (var name in new[] { "写真/表紙.jpg", "001.jpg", "" }) {
			target.GetString(Encoding.GetEncoding(codePage).GetBytes(name)).ShouldBe(name);
		}
	}

	/// <summary>
	/// どの言語の Windows でも、UTF-8 として読めない別の名前が、同じ名前にならないことを検証します（#625）。
	/// 専用の文字コードがない言語（ヒンディー語）を含みます。
	/// </summary>
	/// <param name="cultureName">Windows の言語。</param>
	/// <param name="codePage">エントリ名を読むのに使う文字コードのコードページ。</param>
	[Theory]
	[InlineData("en-US", 437)]
	[InlineData("de-DE", 850)]
	[InlineData("ru-RU", 866)]
	[InlineData("hi-IN", 437)]
	public void ZipEntryNameEncoding_GetOemEncoding_KeepsDifferentNamesDifferent(string cultureName, int codePage) {
		var oemEncoding = ZipEntryNameEncoding.GetOemEncoding(new CultureInfo(cultureName));
		var target = new ZipEntryNameEncoding(oemEncoding);
		string[] names = ["上.jpg", "下.jpg"];

		oemEncoding.CodePage.ShouldBe(codePage);
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		names.Select(x => target.GetString(Encoding.GetEncoding(932).GetBytes(x))).ShouldBeUnique();
	}

	/// <summary>
	/// macOS で作った ZIP に入る付加情報のファイルが、ページとして数えられないことを検証します。
	/// </summary>
	[Fact]
	public void Open_ZipCreatedOnMac_SkipsMetadataFiles() {
		var path = Path.Combine(this._tempDir, "mac.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			foreach (var name in new[] { "photos/001.jpg", "__MACOSX/photos/._001.jpg", "__MACOSX/._photos", "photos/._002.jpg", "photos/002.jpg" }) {
				archive.CreateEntry(name);
			}
		}

		using var reader = ArchiveFileReader.Open(path);

		reader.EntryNames.ShouldBe(["photos/001.jpg", "photos/002.jpg"]);
	}

	/// <summary>
	/// エントリ名からファイル名部分を取り出せることを検証します。
	/// </summary>
	[Theory]
	[InlineData("a.jpg", "a.jpg")]
	[InlineData("dir/a.jpg", "a.jpg")]
	[InlineData(@"dir\sub\a.jpg", "a.jpg")]
	public void GetFileName_ReturnsLastSegment(string entryName, string expected) {
		ArchiveFileReader.GetFileName(entryName).ShouldBe(expected);
	}

	/// <summary>
	/// 拡張子が .zip のときだけ ZIP として扱うことを検証します。
	/// </summary>
	[Theory]
	[InlineData(@"C:\a\b.zip", true)]
	[InlineData(@"C:\a\b.ZIP", true)]
	[InlineData(@"C:\a\b.7z", false)]
	[InlineData(@"C:\a\b.rar", false)]
	public void IsZipPath_ChecksExtension(string path, bool expected) {
		ArchiveFileReader.IsZipPath(path).ShouldBe(expected);
	}

	/// <summary>
	/// 開いたエントリのストリームに、読み出せる量の上限がかかっていることを検証します（いわゆる zip 爆弾でメモリを使い切らないため）。
	/// </summary>
	[Fact]
	public void OpenEntry_ReturnsStreamLimitedToMaxEntryBytes() {
		var path = Path.Combine(this._tempDir, "limited.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			using var writer = new StreamWriter(archive.CreateEntry("page.txt").Open());
			writer.Write("hello");
		}

		using var reader = ArchiveFileReader.Open(path);
		var stream = reader.OpenEntry("page.txt");
		using var text = new StreamReader(stream);

		stream.ShouldBeOfType<ArchiveEntryReadLimitStream>();
		text.ReadToEnd().ShouldBe("hello");
	}

	/// <summary>
	/// <see cref="ArchiveFileReader.OpenEntryAsync"/> で 7z の複数エントリを非同期で連続読み出しでき、
	/// 存在しないエントリは <see cref="FileNotFoundException"/> になることを検証します。
	/// </summary>
	[Fact]
	public async Task OpenEntryAsync_SevenZip_ReadsMultipleEntriesAsynchronouslyAndThrowsForMissingEntry() {
		var path = Path.Combine(this._tempDir, "async.7z");
		await File.WriteAllBytesAsync(path, ArchiveTestFixtures.SevenZip);

		using var reader = ArchiveFileReader.Open(path);

		await using (var page1Stream = await reader.OpenEntryAsync("pages/page1.png")) {
			using var ms = new MemoryStream();
			await page1Stream.CopyToAsync(ms);
			ms.ToArray().Take(4).ShouldBe(PngSignature);
		}

		await using (var page2Stream = await reader.OpenEntryAsync("pages/page2.png")) {
			using var ms = new MemoryStream();
			await page2Stream.CopyToAsync(ms);
			ms.ToArray().Take(4).ShouldBe(PngSignature);
		}

		await using (var textStream = await reader.OpenEntryAsync("readme.txt")) {
			using var text = new StreamReader(textStream);
			(await text.ReadToEndAsync()).ShouldBe("hello");
		}

		await Should.ThrowAsync<FileNotFoundException>(async () => await reader.OpenEntryAsync("missing.png"));
	}

	/// <summary>
	/// <see cref="ArchiveFileReader.OpenEntryAsync"/> で ZIP のエントリを非同期読み出しでき、
	/// 存在しないエントリは <see cref="FileNotFoundException"/> になることを検証します。
	/// </summary>
	[Fact]
	public async Task OpenEntryAsync_Zip_ReadsEntryAsynchronouslyAndThrowsForMissingEntry() {
		var path = Path.Combine(this._tempDir, "async.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			using var writer = new StreamWriter(archive.CreateEntry("dir/a.txt").Open());
			writer.Write("hello-zip");
		}

		using var reader = ArchiveFileReader.Open(path);

		await using (var stream = await reader.OpenEntryAsync("dir/a.txt")) {
			stream.ShouldBeOfType<ArchiveEntryReadLimitStream>();
			using var ms = new MemoryStream();
			await stream.CopyToAsync(ms);
			Encoding.UTF8.GetString(ms.ToArray()).ShouldBe("hello-zip");
		}

		await Should.ThrowAsync<FileNotFoundException>(async () => await reader.OpenEntryAsync("missing.jpg"));
	}
}