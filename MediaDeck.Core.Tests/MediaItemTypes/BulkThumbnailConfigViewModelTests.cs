using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Archive.ViewModels;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.FolderGroup.Models;
using MediaDeck.MediaItemTypes.FolderGroup.ViewModels;
using MediaDeck.MediaItemTypes.Image.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.MediaItemTypes.Pdf.ViewModels;
using MediaDeck.MediaItemTypes.Unknown.ViewModels;
using MediaDeck.MediaItemTypes.Video.Models;
using MediaDeck.MediaItemTypes.Video.ViewModels;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// 一括サムネイル再生成の種別ごとの設定 ViewModel（<see cref="IBulkThumbnailConfigViewModel"/>）の単体テスト。
/// </summary>
public class BulkThumbnailConfigViewModelTests {
	/// <summary>
	/// 取り出した設定値を別の画面に戻すと、同じ設定値になることを検証します。
	/// </summary>
	[Fact]
	public void ApplySettings_RestoresCreatedSettings() {
		AssertRestored(new VideoBulkThumbnailConfigViewModel(), new VideoThumbnailRegenerationSettings(VideoBulkThumbnailMode.Seconds, 12.5, 60));
		AssertRestored(new VideoBulkThumbnailConfigViewModel(), new VideoThumbnailRegenerationSettings(VideoBulkThumbnailMode.Random, 12.5, 60));
		AssertRestored(new PdfBulkThumbnailConfigViewModel(), new PdfThumbnailRegenerationSettings(3));
		AssertRestored(new PdfBulkThumbnailConfigViewModel(), new PdfThumbnailRegenerationSettings(3, IsRandom: true));
		AssertRestored(new ArchiveBulkThumbnailConfigViewModel(), new ArchiveThumbnailRegenerationSettings(4));
		AssertRestored(new ArchiveBulkThumbnailConfigViewModel(), new ArchiveThumbnailRegenerationSettings(4, IsRandom: true));
		AssertRestored(new FolderGroupBulkThumbnailConfigViewModel(), new FolderGroupThumbnailRegenerationSettings(5));
		AssertRestored(new FolderGroupBulkThumbnailConfigViewModel(), new FolderGroupThumbnailRegenerationSettings(5, IsRandom: true));
		AssertRestored(new ImageBulkThumbnailConfigViewModel(), new ThumbnailRegenerationSettings());
		AssertRestored(new UnknownBulkThumbnailConfigViewModel(), new ThumbnailRegenerationSettings());
	}

	/// <summary>
	/// 設定値を画面に戻し、取り出した値が一致することを確認します。
	/// </summary>
	/// <param name="viewModel">設定 ViewModel。</param>
	/// <param name="settings">戻す設定値。</param>
	private static void AssertRestored(BulkThumbnailConfigViewModelBase viewModel, ThumbnailRegenerationSettings settings) {
		using (viewModel) {
			viewModel.ApplySettings(settings);
			viewModel.CreateSettings().ShouldBe(settings);
		}
	}
}