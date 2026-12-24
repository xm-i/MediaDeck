using MediaDeck.MediaItemTypes.Archive;
using MediaDeck.MediaItemTypes.Archive.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.ViewModels;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// PDF・アーカイブのサムネイルの位置（ページ・エントリ）の扱いの単体テスト。
/// </summary>
public class PdfArchiveThumbnailPositionTests {
	/// <summary>
	/// PDF のサムネイルピッカーを開いたときのページ番号が、記録済みのページを総ページ数の範囲に収めた値になり、
	/// 記録がない場合や 1 より小さい場合は 1 ページ目になることを検証します。
	/// </summary>
	/// <param name="thumbnailPage">記録済みのページ番号。</param>
	/// <param name="pageCount">総ページ数。</param>
	/// <param name="expected">期待するページ番号。</param>
	[Theory]
	[InlineData(null, null, 1)]
	[InlineData(null, 10, 1)]
	[InlineData(5, null, 5)]
	[InlineData(5, 10, 5)]
	[InlineData(15, 10, 10)]
	[InlineData(0, 10, 1)]
	[InlineData(-2, null, 1)]
	public void PdfPicker_GetInitialPageNumber_UsesRecordedPageWithinRange(int? thumbnailPage, int? pageCount, int expected) {
		PdfThumbnailPickerViewModel.GetInitialPageNumber(thumbnailPage, pageCount).ShouldBe(expected);
	}

	/// <summary>
	/// アーカイブのサムネイルピッカーを開いたときに、記録済みのエントリが一覧にあればそれを選び、
	/// 記録がない場合や見つからない場合（大文字小文字だけ違う場合を含む）は何も選ばないことを検証します。
	/// </summary>
	[Fact]
	public void ArchivePicker_FindInitialEntry_SelectsRecordedEntryOnlyWhenPresent() {
		string[] entries = ["p1.jpg", "dir/p2.jpg", "p10.jpg"];

		ArchiveThumbnailPickerViewModel.FindInitialEntry(entries, "dir/p2.jpg").ShouldBe("dir/p2.jpg");
		ArchiveThumbnailPickerViewModel.FindInitialEntry(entries, null).ShouldBeNull();
		ArchiveThumbnailPickerViewModel.FindInitialEntry(entries, "missing.jpg").ShouldBeNull();
		ArchiveThumbnailPickerViewModel.FindInitialEntry(entries, "P1.JPG").ShouldBeNull();
	}

	/// <summary>
	/// アーカイブのエントリ名から外部プログラムに渡すページ番号（1 始まり）を求め、見つからない場合は 1 ページ目にすることを検証します。
	/// </summary>
	[Fact]
	public void ArchiveProvider_FindEntryPage_ReturnsOneBasedPageOrFirstPage() {
		string[] entries = ["p1.jpg", "p2.jpg", "p10.jpg"];

		ArchiveMediaItemTypeProvider.FindEntryPage(entries, "p1.jpg").ShouldBe(1);
		ArchiveMediaItemTypeProvider.FindEntryPage(entries, "p10.jpg").ShouldBe(3);
		ArchiveMediaItemTypeProvider.FindEntryPage(entries, "gone.jpg").ShouldBe(1);
		ArchiveMediaItemTypeProvider.FindEntryPage([], "p1.jpg").ShouldBe(1);
	}
}