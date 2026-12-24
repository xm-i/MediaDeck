using System.IO.Compression;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.MediaItemTypes.Archive.Models;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchivePageReader"/> のテスト。
/// </summary>
public sealed class ArchivePageReaderTests : IDisposable {
	private readonly string _tempDir;
	private readonly ArchivePageReader _sut;

	/// <summary>
	/// 一時ディレクトリと、.png を画像とみなすテスト対象を用意します。
	/// </summary>
	public ArchivePageReaderTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ArchivePageTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
		this._sut = new ArchivePageReader(typeService.Object);
	}

	/// <summary>
	/// 一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._tempDir)) {
			Directory.Delete(this._tempDir, recursive: true);
		}
	}

	/// <summary>
	/// 画像エントリだけがページとして自然順に並び、ページの内容を読み出せることを検証します。
	/// </summary>
	[Fact]
	public async Task GetPagesAsyncAndReadPageAsync_ReturnImagePagesInOrder() {
		var path = Path.Combine(this._tempDir, "book.7z");
		await File.WriteAllBytesAsync(path, ArchiveTestFixtures.SevenZip);

		var pages = await this._sut.GetPagesAsync(path);
		pages.ShouldBe(["pages/page1.png", "pages/page2.png"]);

		var bytes = await this._sut.ReadPageAsync(path, pages[1]);
		bytes.Length.ShouldBeGreaterThan(8);
		bytes[1].ShouldBe((byte)'P');
	}

	/// <summary>
	/// ZIP アーカイブ内のページ一覧が自然順（1, 2, 10）で返されることを検証します。
	/// </summary>
	[Fact]
	public async Task GetPagesAsync_WithZipArchive_ReturnsPagesInNaturalOrder() {
		var path = Path.Combine(this._tempDir, "natural_pages.zip");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			foreach (var name in new[] { "m1.png", "m10.png", "m2.png", "note.txt" }) {
				using var stream = archive.CreateEntry(name).Open();
				stream.Write([1, 2, 3]);
			}
		}

		var pages = await this._sut.GetPagesAsync(path);

		pages.ShouldBe(["m1.png", "m2.png", "m10.png"]);
	}

	/// <summary>
	/// ページ移動が先頭・末尾で止まることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 1, 3, 1)]
	[InlineData(2, 1, 3, 2)]
	[InlineData(0, -1, 3, 0)]
	[InlineData(1, -5, 3, 0)]
	[InlineData(0, 1, 0, 0)]
	public void MovePage_ClampsToRange(int current, int delta, int count, int expected) {
		ArchivePageReader.MovePage(current, delta, count).ShouldBe(expected);
	}
}