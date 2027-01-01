using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels.ImageComparison;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="ViewerPaneViewModelBase"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class ViewerPaneViewModelBaseTests : IDisposable {
	/// <summary>
	/// <see cref="CopyFilesAsync_CopiesDistinctFilePaths"/> でコピーされるはずのパス一覧。
	/// </summary>
	private static readonly string[] ExpectedCopiedFilePaths = [@"C:\media\Photo.JPG", @"C:\media\movie.mp4"];

	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="ViewerPaneViewModelBaseTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ViewerPaneViewModelBaseTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 対象アイテムが現在の選択一覧に含まれる場合、選択一覧全体が操作対象として返されることを検証します。
	/// </summary>
	[Fact]
	public void ResolveContextMenuTargetFiles_ReturnsSelectedFiles_WhenTargetIsInSelection() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\a.jpg");
		var item2 = CreateMediaItem(@"C:\media\b.jpg");
		vm.MediaContentLibraryViewModel.SelectedFiles.Value = [item1, item2];

		var result = vm.ResolveContextMenuTargetFiles(item2);

		result.ShouldBe([item1, item2]);
	}

	/// <summary>
	/// 対象アイテムが現在の選択一覧に含まれない場合、対象アイテム単体のみが返されることを検証します。
	/// </summary>
	[Fact]
	public void ResolveContextMenuTargetFiles_ReturnsSingleTarget_WhenTargetIsNotInSelection() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\a.jpg");
		var item2 = CreateMediaItem(@"C:\media\b.jpg");
		var item3 = CreateMediaItem(@"C:\media\c.jpg");
		vm.MediaContentLibraryViewModel.SelectedFiles.Value = [item1, item2];

		var result = vm.ResolveContextMenuTargetFiles(item3);

		result.ShouldBe([item3]);
	}

	/// <summary>
	/// 選択一覧が空の場合、対象アイテム単体が返されることを検証します。
	/// </summary>
	[Fact]
	public void ResolveContextMenuTargetFiles_ReturnsSingleTarget_WhenSelectionIsEmpty() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\a.jpg");

		var result = vm.ResolveContextMenuTargetFiles(item1);

		result.ShouldBe([item1]);
	}

	/// <summary>
	/// 対象アイテムが null の場合、空配列が返されることを検証します。
	/// </summary>
	[Fact]
	public void ResolveContextMenuTargetFiles_ReturnsEmpty_WhenTargetIsNull() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\a.jpg");
		vm.MediaContentLibraryViewModel.SelectedFiles.Value = [item1];

		var result = vm.ResolveContextMenuTargetFiles(null);

		result.ShouldBeEmpty();
	}

	/// <summary>
	/// 1 枚だけのときや、比較画面を渡していないビューアでは、比較できないことを検証します。
	/// </summary>
	[Fact]
	public void CanCompareFiles_RequiresMultipleImagesAndComparison() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		using var mapVm = env.GetService<MapViewerViewModel>();
		var files = new[] { CreateMediaItem(@"C:\media\a.jpg"), CreateMediaItem(@"C:\media\b.jpg") };

		vm.CanCompareFiles([files[0]]).ShouldBeFalse();
		vm.CanCompareFiles(files).ShouldBeTrue();
		mapVm.CanCompareFiles(files).ShouldBeFalse();
	}

	/// <summary>
	/// 単一アイテムのファイルパスをクリップボードへコピーできることを検証します。
	/// </summary>
	[Fact]
	public void CopyFilePaths_CopiesSingleFilePath() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item = CreateMediaItem(@"C:\media\single.png");

		vm.CopyFilePaths([item]);

		env.ClipboardMock.Verify(x => x.SetText(@"C:\media\single.png"), Times.Once);
	}

	/// <summary>
	/// 複数アイテムのファイルパスが改行区切りで連結されてクリップボードへコピーされることを検証します。
	/// </summary>
	[Fact]
	public void CopyFilePaths_CopiesMultipleFilePathsJoinedByNewLine() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\one.png");
		var item2 = CreateMediaItem(@"C:\media\two.mp4");

		vm.CopyFilePaths([item1, item2]);

		var expected = string.Join(Environment.NewLine, [@"C:\media\one.png", @"C:\media\two.mp4"]);
		env.ClipboardMock.Verify(x => x.SetText(expected), Times.Once);
	}

	/// <summary>
	/// 空白パスを除外し、大文字・小文字の違いのみの重複パスが排除されてコピーされることを検証します。
	/// </summary>
	[Fact]
	public void CopyFilePaths_IgnoresWhitespaceAndDeduplicatesCaseInsensitively() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\Photo.JPG");
		var item2 = CreateMediaItem("   ");
		var item3 = CreateMediaItem(@"c:\MEDIA\photo.jpg");
		var item4 = CreateMediaItem(string.Empty);
		var item5 = CreateMediaItem(@"C:\media\Second.png");

		vm.CopyFilePaths([item1, item2, item3, item4, item5]);

		var expected = string.Join(Environment.NewLine, [@"C:\media\Photo.JPG", @"C:\media\Second.png"]);
		env.ClipboardMock.Verify(x => x.SetText(expected), Times.Once);
	}

	/// <summary>
	/// null、空一覧、または空白のみのパスしか含まれない場合はクリップボード操作を行わないことを検証します。
	/// </summary>
	[Fact]
	public void CopyFilePaths_DoesNothing_WhenEmptyOrNullOrWhitespaceOnly() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var blankItem = CreateMediaItem("  \t ");

		vm.CopyFilePaths(null);
		vm.CopyFilePaths([]);
		vm.CopyFilePaths([blankItem]);

		env.ClipboardMock.Verify(x => x.SetText(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 複数アイテムが、空白パスと大文字・小文字違いの重複を除いてファイルとしてコピーされることを検証します。
	/// </summary>
	[Fact]
	public async Task CopyFilesAsync_CopiesDistinctFilePaths() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var item1 = CreateMediaItem(@"C:\media\Photo.JPG");
		var item2 = CreateMediaItem("  ");
		var item3 = CreateMediaItem(@"c:\MEDIA\photo.jpg");
		var item4 = CreateMediaItem(@"C:\media\movie.mp4", MediaType.Video);

		await vm.CopyFilesAsync([item1, item2, item3, item4]);

		env.ClipboardMock.Verify(
			x => x.SetFilesAsync(It.Is<IReadOnlyList<string>>(p => p.SequenceEqual(ExpectedCopiedFilePaths))),
			Times.Once);
	}

	/// <summary>
	/// コピーできるパスがない場合は、ファイルのコピーを行わないことを検証します。
	/// </summary>
	[Fact]
	public async Task CopyFilesAsync_DoesNothing_WhenNoValidPath() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();

		await vm.CopyFilesAsync(null);
		await vm.CopyFilesAsync([]);
		await vm.CopyFilesAsync([CreateMediaItem(" ")]);

		env.ClipboardMock.Verify(x => x.SetFilesAsync(It.IsAny<IReadOnlyList<string>>()), Times.Never);
	}

	/// <summary>
	/// 画像は画像としてコピーされ、画像以外やパスのないアイテムはコピーされないことを検証します。
	/// </summary>
	[Fact]
	public async Task CopyImageAsync_CopiesOnlyImages() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();

		await vm.CopyImageAsync(CreateMediaItem(@"C:\media\photo.png"));
		await vm.CopyImageAsync(CreateMediaItem(@"C:\media\movie.mp4", MediaType.Video));
		await vm.CopyImageAsync(CreateMediaItem(" "));
		await vm.CopyImageAsync(null);

		env.ClipboardMock.Verify(x => x.SetImageAsync(@"C:\media\photo.png"), Times.Once);
		env.ClipboardMock.Verify(x => x.SetImageAsync(It.IsAny<string>()), Times.Once);
	}

	/// <summary>
	/// 検索条件を外すと、その条件の ViewModel が一覧から消えて破棄されることを検証します。
	/// </summary>
	[Fact]
	public void SearchConditionManager_DisposesViewModelOfRemovedCondition() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var manager = vm.SearchConditionManagerViewModel;

		manager.AddWordCondition("cat");
		var conditionVm = manager.SearchConditions.ShouldHaveSingleItem();
		conditionVm.DisposeState.ShouldBe(DisposeState.NotDisposed);

		manager.RemoveCondition(conditionVm);

		manager.SearchConditions.ShouldBeEmpty();
		conditionVm.DisposeState.ShouldBe(DisposeState.Disposed);
	}

	/// <summary>
	/// 動画で有効な再生位置が記録されている場合だけ、サムネイルの再生位置を返すことを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="seconds">記録されている再生位置（秒）。</param>
	/// <param name="expectedSeconds">期待する再生位置（秒）。null は取得できないこと。</param>
	[Theory]
	[InlineData(MediaType.Video, 83.5, 83.5)]
	[InlineData(MediaType.Video, 0d, 0d)]
	[InlineData(MediaType.Video, null, null)]
	[InlineData(MediaType.Video, -1d, null)]
	[InlineData(MediaType.Video, double.NaN, null)]
	[InlineData(MediaType.Video, double.PositiveInfinity, null)]
	[InlineData(MediaType.Image, 10d, null)]
	public void GetThumbnailTime_ReturnsOnlyValidVideoThumbnailTime(MediaType mediaType, double? seconds, double? expectedSeconds) {
		var item = CreateMediaItemWithThumbnailTime(@"C:\media\movie.mp4", mediaType, seconds);

		var result = ViewerPaneViewModelBase.GetThumbnailTime(item);

		result.ShouldBe(expectedSeconds is { } s ? TimeSpan.FromSeconds(s) : null);
	}

	/// <summary>
	/// 番号でビューを切り替えるとき、設定で隠したビューを飛ばして数え、番号のビューがなければ切り替えないことを検証します。
	/// </summary>
	[Fact]
	public void SelectViewerByNumber_CountsVisibleViewersOnly() {
		using var env = new TestEnvironment();
		env.GetService<UiConfigModel>().ShowDetailViewer.Value = false;
		var selector = env.GetService<ViewerSelectorViewModel>();

		selector.SelectViewerByNumber(2).ShouldBeTrue();
		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(ViewerType.List);
		selector.SelectViewerByNumber(3).ShouldBeTrue();
		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(ViewerType.Map);
		selector.SelectViewerByNumber(5).ShouldBeFalse();
		selector.SelectViewerByNumber(0).ShouldBeFalse();
		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(ViewerType.Map);
	}

	/// <summary>
	/// サムネイルの位置から再生すると、元のビューアを変えずに内部ビューアで開き、詳細ビューアの表示を外してから再生要求を置くことを検証します。
	/// 詳細ビューアを隠していても開けます。
	/// </summary>
	/// <param name="viewerType">元のビューア。</param>
	/// <param name="showsDetail">詳細ビューアを表示する設定かどうか。</param>
	[Theory]
	[InlineData(ViewerType.Wrap, true)]
	[InlineData(ViewerType.Wrap, false)]
	[InlineData(ViewerType.Detail, true)]
	public void OpenFromThumbnailPosition_Video_OpensInternalViewerThenSetsRequest(ViewerType viewerType, bool showsDetail) {
		using var env = new TestEnvironment();
		env.GetService<UiConfigModel>().ShowDetailViewer.Value = showsDetail;
		env.TabState.ViewerState.ActiveViewer.Value = viewerType;
		var selector = env.GetService<ViewerSelectorViewModel>();
		using var vm = env.CreateViewModel();
		var library = vm.MediaContentLibraryViewModel;
		var other = CreateMediaItem(@"C:\media\other.jpg");
		library.SelectedFiles.Value = [other];
		library.SelectedFile.Value = other;
		var item = CreateMediaItemWithThumbnailTime(@"C:\media\movie.mp4", MediaType.Video, 42);
		var isDetailActiveOnRequest = true;
		using var subscription = library.PendingPreviewStart
			.Where(x => x is not null)
			.Subscribe(_ => isDetailActiveOnRequest = selector.DetailViewerViewModel.Preview.IsActive.Value);

		vm.OpenFromThumbnailPosition(item).ShouldBeTrue();

		selector.InternalViewer.IsOpen.Value.ShouldBeTrue();
		selector.InternalViewer.Preview.SelectedFile.Value.ShouldBeSameAs(item);
		library.PendingPreviewStart.Value.ShouldBe(new PreviewStartRequest(item, StartPosition.FromTime(TimeSpan.FromSeconds(42))));
		isDetailActiveOnRequest.ShouldBeFalse("詳細ビューアが先に要求を拾うと、内部ビューアで先頭から始まる");
		library.SelectedFiles.Value.ShouldBe([item]);
		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(viewerType);
	}

	/// <summary>
	/// サムネイルの位置が分からない動画では、要求も選択も表示も変えずに false を返すことを検証します。
	/// </summary>
	[Fact]
	public void OpenFromThumbnailPosition_WithoutThumbnailTime_ReturnsFalseAndChangesNothing() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var viewerBefore = env.TabState.ViewerState.ActiveViewer.Value;
		var item = CreateMediaItemWithThumbnailTime(@"C:\media\movie.mp4", MediaType.Video, null);

		vm.OpenFromThumbnailPosition(item).ShouldBeFalse();

		vm.MediaContentLibraryViewModel.PendingPreviewStart.Value.ShouldBeNull();
		vm.MediaContentLibraryViewModel.SelectedFile.Value.ShouldBeNull();
		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(viewerBefore);
	}

	/// <summary>
	/// 地図の範囲を一覧表示するとグリッドに切り替わり、グリッドを隠しているときはリストに切り替わることを検証します。
	/// </summary>
	/// <param name="showsGrid">グリッドを表示しているかどうか。</param>
	/// <param name="expectedViewer">切り替え先のビュー。</param>
	[Theory]
	[InlineData(true, ViewerType.Wrap)]
	[InlineData(false, ViewerType.List)]
	public void ShowItemsInView_SwitchesToVisibleFileListViewer(bool showsGrid, ViewerType expectedViewer) {
		using var env = new TestEnvironment();
		env.GetService<UiConfigModel>().ShowWrapViewer.Value = showsGrid;
		env.TabState.ViewerState.ActiveViewer.Value = ViewerType.Map;
		using var vm = env.GetService<MapViewerViewModel>();
		var locationFactory = env.GetService<ILocationFactory>();
		vm.BoundsNorthWest.Value = locationFactory.Create(36, 135);
		vm.BoundsSouthEast.Value = locationFactory.Create(35, 136);

		vm.ShowItemsInView().ShouldBeTrue();

		env.TabState.ViewerState.ActiveViewer.Value.ShouldBe(expectedViewer);
	}

	/// <summary>
	/// 外部プログラムでサムネイルの位置から開くと、各ファイルにサムネイルの再生位置を渡し、分からないファイルは 0 を渡すことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFilesFromThumbnailPositionAsync_PassesThumbnailTimeOrZero() {
		var program = new Mock<IExecutionProgramObjectModel>().Object;
		var withTime = new Mock<IMediaItemViewModel>();
		withTime.SetupGet(x => x.MediaType).Returns(MediaType.Video);
		withTime.SetupGet(x => x.FileModel).Returns(CreateFileModel(12.25));
		var withoutTime = new Mock<IMediaItemViewModel>();
		withoutTime.SetupGet(x => x.MediaType).Returns(MediaType.Video);
		withoutTime.SetupGet(x => x.FileModel).Returns(CreateFileModel(null));

		await ViewerPaneViewModelBase.ExecuteFilesFromThumbnailPositionAsync(program, [withTime.Object, withoutTime.Object]);

		withTime.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromTime(TimeSpan.FromSeconds(12.25))), Times.Once);
		withoutTime.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromTime(TimeSpan.Zero)), Times.Once);
	}

	/// <summary>
	/// PDF はサムネイルのページ番号を、アーカイブはサムネイルのエントリ名をサムネイルの位置として返し、
	/// 記録がない場合や 1 より小さいページ番号、空のエントリ名では null を返すことを検証します。
	/// </summary>
	[Fact]
	public void GetThumbnailPosition_ReturnsPageForPdfAndEntryForArchive() {
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Pdf, 5, null)).ShouldBe(StartPosition.FromPage(5));
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Pdf, null, null)).ShouldBeNull();
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Pdf, 0, null)).ShouldBeNull();
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Archive, null, "b/002.jpg")).ShouldBe(StartPosition.FromEntry("b/002.jpg"));
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Archive, null, null)).ShouldBeNull();
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Archive, null, string.Empty)).ShouldBeNull();
		// 種別に合わない記録は使わない
		ViewerPaneViewModelBase.GetThumbnailPosition(CreatePagedMediaItem(MediaType.Image, 3, "a.jpg")).ShouldBeNull();
	}

	/// <summary>
	/// サムネイルの位置が分からないときの開始位置が、動画は先頭、PDF とアーカイブは 1 ページ目で、それ以外の種別にはないことを検証します。
	/// </summary>
	[Fact]
	public void GetDefaultStartPosition_DependsOnMediaType() {
		ViewerPaneViewModelBase.GetDefaultStartPosition(MediaType.Video).ShouldBe(StartPosition.FromTime(TimeSpan.Zero));
		ViewerPaneViewModelBase.GetDefaultStartPosition(MediaType.Pdf).ShouldBe(StartPosition.FromPage(1));
		ViewerPaneViewModelBase.GetDefaultStartPosition(MediaType.Archive).ShouldBe(StartPosition.FromPage(1));
		ViewerPaneViewModelBase.GetDefaultStartPosition(MediaType.Image).ShouldBeNull();
		ViewerPaneViewModelBase.HasThumbnailPosition(MediaType.Pdf).ShouldBeTrue();
		ViewerPaneViewModelBase.HasThumbnailPosition(MediaType.Image).ShouldBeFalse();
	}

	/// <summary>
	/// PDF はサムネイルのページを、アーカイブはサムネイルのエントリを内部ビューアで表示する要求を置き、
	/// サムネイルのページが記録されていない PDF では要求を置かないことを検証します。
	/// </summary>
	[Fact]
	public void OpenFromThumbnailPosition_PdfSetsPageRequest_ArchiveSetsEntryRequest() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var viewer = env.GetService<InternalViewerViewModel>();
		// サムネイルのページが記録されていない PDF は要求を置かない
		vm.OpenFromThumbnailPosition(CreatePagedMediaItem(MediaType.Pdf, null, null)).ShouldBeFalse();
		vm.MediaContentLibraryViewModel.PendingPreviewStart.Value.ShouldBeNull();
		viewer.IsOpen.Value.ShouldBeFalse();

		var pdf = CreatePagedMediaItem(MediaType.Pdf, 3, null);
		vm.OpenFromThumbnailPosition(pdf).ShouldBeTrue();
		vm.MediaContentLibraryViewModel.PendingPreviewStart.Value.ShouldBe(new PreviewStartRequest(pdf, StartPosition.FromPage(3)));
		vm.MediaContentLibraryViewModel.SelectedFile.Value.ShouldBeSameAs(pdf);
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(pdf);

		var archive = CreatePagedMediaItem(MediaType.Archive, null, "page010.png");
		vm.OpenFromThumbnailPosition(archive).ShouldBeTrue();
		vm.MediaContentLibraryViewModel.PendingPreviewStart.Value.ShouldBe(new PreviewStartRequest(archive, StartPosition.FromEntry("page010.png")));
		vm.MediaContentLibraryViewModel.SelectedFile.Value.ShouldBeSameAs(archive);
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(archive);
	}

	/// <summary>
	/// 外部プログラムでサムネイルの位置から開くと、PDF にはページ番号を、アーカイブにはエントリ名を渡し、
	/// 記録がないファイルには 1 ページ目を渡すことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFilesFromThumbnailPositionAsync_PassesPageOrEntryOrFirstPage() {
		var program = new Mock<IExecutionProgramObjectModel>().Object;
		var pdfWithPage = CreatePagedMediaItemMock(MediaType.Pdf, 7, null);
		var pdfWithoutPage = CreatePagedMediaItemMock(MediaType.Pdf, null, null);
		var archiveWithEntry = CreatePagedMediaItemMock(MediaType.Archive, null, "c.jpg");
		var archiveWithoutEntry = CreatePagedMediaItemMock(MediaType.Archive, null, null);

		await ViewerPaneViewModelBase.ExecuteFilesFromThumbnailPositionAsync(program, [pdfWithPage.Object, pdfWithoutPage.Object, archiveWithEntry.Object, archiveWithoutEntry.Object]);

		pdfWithPage.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromPage(7)), Times.Once);
		pdfWithoutPage.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromPage(1)), Times.Once);
		archiveWithEntry.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromEntry("c.jpg")), Times.Once);
		archiveWithoutEntry.Verify(x => x.ExecuteFileAsync(program, StartPosition.FromPage(1)), Times.Once);
	}

	/// <summary>
	/// 「開く」には、同じメディア種別のプログラムだけを、既定のもの、ほかは登録した順に並べ、保存する登録の順は変えないことを検証します。
	/// </summary>
	[Fact]
	public void GetOpenChoices_PutsDefaultFirstWithoutReorderingConfig() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var first = CreateProgram(MediaType.Video, "a");
		var second = CreateProgram(MediaType.Video, "b");
		var defaultProgram = CreateProgram(MediaType.Video, "c", isDefault: true, executionType: ExecutionType.Internal);
		var registered = new[] { first, CreateProgram(MediaType.Image, "image", isDefault: true), second, defaultProgram };
		var programs = env.GetService<ExecutionConfigModel>().ExecutionPrograms;
		programs.AddRange(registered);

		var choices = vm.GetOpenChoices(CreateOpenTarget(MediaType.Video));

		choices.ShouldBe([new(defaultProgram, true, true), new(first, false, false), new(second, false, false)]);
		programs.ShouldBe(registered);
	}

	/// <summary>
	/// 既定にしたプログラムがないときは、ダブルクリックで開く先頭のプログラムを既定として扱い、登録がないときは何も返さないことを検証します。
	/// </summary>
	[Fact]
	public void GetOpenChoices_WithoutDefaultFlag_UsesProgramOpenedByDoubleClick() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var file = CreateOpenTarget(MediaType.Video);
		vm.GetOpenChoices(file).ShouldBeEmpty();
		var config = env.GetService<ExecutionConfigModel>();
		config.ExecutionPrograms.AddRange([CreateProgram(MediaType.Video, "a"), CreateProgram(MediaType.Video, "b")]);

		var choices = vm.GetOpenChoices(file);

		choices.Select(x => x.IsDefault).ShouldBe([true, false]);
		choices[0].Program.ShouldBeSameAs(config.GetDefaultProgram(MediaType.Video));
	}

	/// <summary>
	/// サムネイルの位置から開く方法には、MediaDeck と開始位置を渡せるプログラムだけを、「開く」と同じ順に並べることを検証します。
	/// 既定のプログラムに開始位置を渡せないときは、どれにも既定の印を付けません。
	/// </summary>
	/// <param name="defaultName">既定にするプログラムの名前。</param>
	/// <param name="expected">期待する並び。MediaDeck 以外はプログラムの名前で、既定のものには * を付ける。</param>
	[Theory]
	[InlineData("mpv", "mpv*,VLC,MediaDeck")]
	[InlineData("no-position", "VLC,MediaDeck,mpv")]
	[InlineData("internal", "MediaDeck*,VLC,mpv")]
	public void GetThumbnailPositionChoices_FollowsOpenChoices(string defaultName, string expected) {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		env.GetService<ExecutionConfigModel>().ExecutionPrograms.AddRange([
			CreateProgram(MediaType.Pdf, "VLC", defaultName == "VLC", positionArgs: "{path}"),
			CreateProgram(MediaType.Pdf, "no-position", defaultName == "no-position"),
			CreateProgram(MediaType.Pdf, "internal", defaultName == "internal", ExecutionType.Internal, "{path}"),
			CreateProgram(MediaType.Pdf, "mpv", defaultName == "mpv", positionArgs: "{path}"),
		]);

		var choices = vm.GetThumbnailPositionChoices(CreateOpenTarget(MediaType.Pdf));

		string.Join(',', choices.Select(x => $"{(x.IsInMediaDeck ? "MediaDeck" : x.Program!.Name.Value)}{(x.IsDefault ? "*" : string.Empty)}")).ShouldBe(expected);
	}

	/// <summary>
	/// 「MediaDeck 内で開く」の登録がなくても MediaDeck を最後に加え、サムネイルの位置を持たないメディア種別では何も返さないことを検証します。
	/// </summary>
	[Fact]
	public void GetThumbnailPositionChoices_AlwaysOffersMediaDeck() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var file = CreateOpenTarget(MediaType.Video);
		vm.GetThumbnailPositionChoices(file).ShouldBe([new(null, true, true)]);
		var program = CreateProgram(MediaType.Video, "VLC", isDefault: true, positionArgs: "{path}");
		env.GetService<ExecutionConfigModel>().ExecutionPrograms.Add(program);

		vm.GetThumbnailPositionChoices(file).ShouldBe([new(program, false, true), new(null, true, false)]);
		vm.GetThumbnailPositionChoices(CreateOpenTarget(MediaType.Image)).ShouldBeEmpty();
	}

	/// <summary>
	/// 実行プログラムの設定を作ります。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="name">名前。</param>
	/// <param name="isDefault">既定にするかどうか。</param>
	/// <param name="executionType">実行方法。</param>
	/// <param name="positionArgs">位置を指定して開くときの引数。</param>
	/// <returns>実行プログラムの設定。</returns>
	private static DefaultExecutionProgramObjectModel CreateProgram(MediaType mediaType, string name, bool isDefault = false, ExecutionType executionType = ExecutionType.External, string positionArgs = "") {
		var program = new DefaultExecutionProgramObjectModel { MediaType = mediaType };
		program.Name.Value = name;
		program.IsDefault.Value = isDefault;
		program.ExecutionType.Value = executionType;
		program.Path.Value = "tool.exe";
		program.PositionArgs.Value = positionArgs;
		return program;
	}

	/// <summary>
	/// 右クリックするファイルを作ります。プログラムの判定は、設定の内容に従います。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>メディアアイテム。</returns>
	private static IMediaItemViewModel CreateOpenTarget(MediaType mediaType) {
		var model = new Mock<IMediaItemModel>();
		model.Setup(x => x.OpensInMediaDeck(It.IsAny<IExecutionProgramObjectModel>()))
			.Returns<IExecutionProgramObjectModel>(x => x is DefaultExecutionProgramObjectModel { IsInternal: true });
		model.Setup(x => x.CanPassStartPosition(It.IsAny<IExecutionProgramObjectModel>()))
			.Returns<IExecutionProgramObjectModel>(x => x is DefaultExecutionProgramObjectModel { HasPositionArgs: true });
		var mock = new Mock<IMediaItemViewModel>();
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		mock.SetupGet(x => x.FileModel).Returns(model.Object);
		return mock.Object;
	}

	private static IMediaItemViewModel CreatePagedMediaItem(MediaType mediaType, int? thumbnailPage, string? thumbnailEntry) {
		return CreatePagedMediaItemMock(mediaType, thumbnailPage, thumbnailEntry).Object;
	}

	private static Mock<IMediaItemViewModel> CreatePagedMediaItemMock(MediaType mediaType, int? thumbnailPage, string? thumbnailEntry) {
		var model = new Mock<IMediaItemModel>();
		model.SetupGet(x => x.ThumbnailPage).Returns(thumbnailPage);
		model.SetupGet(x => x.ThumbnailEntry).Returns(thumbnailEntry);
		var mock = new Mock<IMediaItemViewModel>();
		mock.SetupGet(x => x.FilePath).Returns(@"C:\media\book.zip");
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		mock.SetupGet(x => x.FileModel).Returns(model.Object);
		return mock;
	}

	private static IMediaItemViewModel CreateMediaItemWithThumbnailTime(string filePath, MediaType mediaType, double? thumbnailTime) {
		var mock = new Mock<IMediaItemViewModel>();
		mock.SetupGet(x => x.FilePath).Returns(filePath);
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		mock.SetupGet(x => x.FileModel).Returns(CreateFileModel(thumbnailTime));
		return mock.Object;
	}

	private static IMediaItemModel CreateFileModel(double? thumbnailTime) {
		var model = new Mock<IMediaItemModel>();
		model.SetupGet(x => x.ThumbnailTime).Returns(thumbnailTime);
		return model.Object;
	}

	private static IMediaItemViewModel CreateMediaItem(string filePath, MediaType mediaType = MediaType.Image) {
		var mock = new Mock<IMediaItemViewModel>();
		mock.SetupGet(x => x.FilePath).Returns(filePath);
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		return mock.Object;
	}

	private sealed class TestViewerPaneViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		ImageComparisonViewModel comparison)
		: ViewerPaneViewModelBase(
			ViewerType.Wrap,
			"Test",
			filesManager,
			mediaContentLibraryViewModel,
			searchConditionManagerViewModel,
			tabState,
			executionConfig,
			uiConfig,
			clipboardService,
			fileRecycler,
			internalViewerLauncher,
			comparison: comparison);

	private sealed class TestEnvironment : IDisposable {
		private readonly SqliteTestDbFactory _dbFactory = new();
		private readonly StubAppPathProvider _pathProvider = new();
		private readonly ServiceProvider _rootProvider;
		private readonly IServiceScope _scope;

		public TestEnvironment() {
			this.ClipboardMock = new Mock<IClipboardService>();

			var services = new ServiceCollection();
			services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));

			global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);

			services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
			services.AddSingleton<IAppPathProvider>(this._pathProvider);
			services.AddSingleton<IStringProvider, StubStringProvider>();

			var uiDispatcherMock = new Mock<IUiDispatcher>();
			uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
				a();
				return Task.CompletedTask;
			});
			uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
			services.AddSingleton(uiDispatcherMock.Object);

			var locationFactoryMock = new Mock<ILocationFactory>();
			locationFactoryMock.Setup(x => x.Create(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double?>()))
				.Returns<double, double, double?>((lat, lon, alt) => {
					var loc = new Mock<ILocation>();
					loc.Setup(l => l.Latitude).Returns(lat);
					loc.Setup(l => l.Longitude).Returns(lon);
					loc.Setup(l => l.Altitude).Returns(alt);
					return loc.Object;
				});
			services.AddSingleton(locationFactoryMock.Object);

			var appEnvMock = new Mock<IAppEnvironmentService>();
			appEnvMock.Setup(x => x.IsUnpackaged).Returns(true);
			services.AddSingleton(appEnvMock.Object);

			var appUpdateMock = new Mock<IAppUpdateService>();
			appUpdateMock.Setup(x => x.AvailableUpdate).Returns(new ReactiveProperty<AppUpdateInfo?>(null));
			services.AddSingleton(appUpdateMock.Object);

			services.AddSingleton(new Mock<IFilePickerService>().Object);
			services.AddSingleton(this.ClipboardMock.Object);
			services.AddTransient(_ => new Mock<IPdfDocumentOperator>().Object);

			this._rootProvider = services.BuildServiceProvider();
			this._scope = this._rootProvider.CreateScope();
		}

		public Mock<IClipboardService> ClipboardMock {
			get;
		}

		public TabStateModel TabState {
			get {
				return this._scope.ServiceProvider.GetRequiredService<TabStateModel>();
			}
		}

		public T GetService<T>() where T : notnull {
			return this._scope.ServiceProvider.GetRequiredService<T>();
		}

		public TestViewerPaneViewModel CreateViewModel() {
			return ActivatorUtilities.CreateInstance<TestViewerPaneViewModel>(this._scope.ServiceProvider);
		}

		public void Dispose() {
			this._scope.Dispose();
			this._rootProvider.Dispose();
			this._dbFactory.Dispose();
			this._pathProvider.Cleanup();
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}