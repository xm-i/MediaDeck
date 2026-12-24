using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.ImageComparison;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="ImageComparisonViewModel"/> の単体テスト。
/// </summary>
public sealed class ImageComparisonViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext = SynchronizationContext.Current;
	private readonly RateShortcutViewModel _rateShortcut;
	private readonly ImageComparisonViewModel _sut;

	/// <summary>
	/// <see cref="ImageComparisonViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ImageComparisonViewModelTests() {
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
		this._rateShortcut = new RateShortcutViewModel(
			new MediaItemRateEditor(new Mock<IDbContextFactory<MediaDeckDbContext>>().Object, new Mock<IDatabaseWriteCoordinator>().Object),
			new UiConfigModel(),
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider(),
			NullLogger<RateShortcutViewModel>.Instance);
		this._sut = new ImageComparisonViewModel(this._rateShortcut);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._rateShortcut.Dispose();
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 画像が 2～4 枚のときだけ比較できることを検証します。
	/// </summary>
	/// <param name="count">画像の枚数</param>
	/// <param name="expected">比較できるかどうか</param>
	[Theory]
	[InlineData(0, false)]
	[InlineData(1, false)]
	[InlineData(2, true)]
	[InlineData(4, true)]
	[InlineData(5, false)]
	public void CanCompare_DependsOnImageCount(int count, bool expected) {
		var files = Enumerable.Range(1, count).Select(x => CreateFile(x, $"/media/{x}.jpg")).ToArray();

		ImageComparisonViewModel.CanCompare(files).ShouldBe(expected);
	}

	/// <summary>
	/// 画像以外やパスのないものが混ざっているときは比較できず、始めようとしても何も起きないことを検証します。
	/// </summary>
	[Fact]
	public void Start_WhenFilesIncludeNonImage_DoesNothing() {
		var image = CreateFile(1, "/media/1.jpg");

		ImageComparisonViewModel.CanCompare(null).ShouldBeFalse();
		ImageComparisonViewModel.CanCompare([image, CreateFile(2, "")]).ShouldBeFalse();
		this._sut.Start([image, CreateFile(2, "/media/2.mp4", MediaType.Video)]);

		this._sut.IsComparing.Value.ShouldBeFalse();
		this._sut.Items.ShouldBeEmpty();
	}

	/// <summary>
	/// 比較を始めると、渡した順に並び、先頭の画像が対象になり、連動がオンに戻ることを検証します。
	/// </summary>
	[Fact]
	public void Start_ShowsFilesInOrderAndActivatesFirst() {
		this._sut.IsViewLinked.Value = false;

		this._sut.Start([CreateFile(3, "/media/3.jpg"), CreateFile(1, "/media/1.jpg")]);

		this._sut.IsComparing.Value.ShouldBeTrue();
		this._sut.IsViewLinked.Value.ShouldBeTrue();
		this.GetFileIds().ShouldBe([3L, 1L]);
		this.GetActiveFileId().ShouldBe(3L);
		this._sut.Items.Select(x => x.IsActive.Value).ShouldBe([true, false]);
	}

	/// <summary>
	/// 解像度・サイズ・撮影日時（秒まで）を表示し、いちばん大きい解像度とサイズだけに印が付くことを検証します。
	/// </summary>
	[Fact]
	public void Start_ShowsDifferencesAndMarksLargest() {
		using var culture = new TestCultureScope("ja-JP");
		var takenTime = new DateTime(2026, 5, 6, 12, 34, 56);

		this._sut.Start([
			CreateFile(1, "/media/a.jpg", resolution: new ComparableSize(6000, 4000), fileSize: 1024, takenTime: takenTime),
			CreateFile(2, "/media/b.jpg", resolution: new ComparableSize(1920, 1080), fileSize: 2048),
			CreateFile(3, "/media/c.jpg", fileSize: 2048),
		]);

		var items = this._sut.Items.Select(x => x).ToArray();
		items.Select(x => x.FileName).ShouldBe(["a.jpg", "b.jpg", "c.jpg"]);
		items.Select(x => x.ResolutionText).ShouldBe(["6000×4000", "1920×1080", "-"]);
		items.Select(x => x.FileSizeText).ShouldBe(["1.00 KB", "2.00 KB", "2.00 KB"]);
		items[0].TakenTimeText.ShouldContain("12:34:56");
		items[1].TakenTimeText.ShouldBe("-");
		items.Select(x => x.AspectRatio).ShouldBe([1.5, 1920d / 1080, 1]);
		items.Select(x => x.IsLargestResolution.Value).ShouldBe([true, false, false]);
		items.Select(x => x.IsLargestFileSize.Value).ShouldBe([false, true, true]);
	}

	/// <summary>
	/// 対象は並んでいる順に移り、端より先へは移らず、比較していない画像は対象にできないことを検証します。
	/// </summary>
	[Fact]
	public void MoveActive_StopsAtEnds() {
		this._sut.MoveActive(1);
		this._sut.ActiveItem.Value.ShouldBeNull();
		this._sut.Start(CreateFiles(3));

		this._sut.MoveActive(-1);
		this.GetActiveFileId().ShouldBe(1L);
		this._sut.MoveActive(1);
		this.GetActiveFileId().ShouldBe(2L);
		this._sut.Activate(this._sut.Items.Last());
		this._sut.MoveActive(1);
		this.GetActiveFileId().ShouldBe(3L);
		this._sut.Items.Select(x => x.IsActive.Value).ShouldBe([false, false, true]);

		using var other = new ImageComparisonItemViewModel(CreateFile(9, "/media/9.jpg"));
		this._sut.Activate(other);
		this.GetActiveFileId().ShouldBe(3L);
	}

	/// <summary>
	/// 評価は、比較中で対象の画像があるときだけ付けられることを検証します。
	/// </summary>
	[Fact]
	public void ApplyRate_RequiresActiveImage() {
		this._sut.ApplyRate(3).ShouldBeNull();
		this._sut.Start(CreateFiles(2));

		this._sut.ApplyRate(3).ShouldNotBeNull();
	}

	/// <summary>
	/// 比較を終えると、並べた画像と対象が片付くことを検証します。
	/// </summary>
	[Fact]
	public void End_ClearsImages() {
		this._sut.Start(CreateFiles(2));

		this._sut.End();

		this._sut.IsComparing.Value.ShouldBeFalse();
		this._sut.ActiveItem.Value.ShouldBeNull();
		this._sut.Items.ShouldBeEmpty();
	}

	/// <summary>
	/// 比較から外しても対象の画像は変わらず、対象の画像を外したときだけ隣の画像へ移ることを検証します。
	/// 最大の値の印は、残りの画像で付け直します。
	/// </summary>
	[Fact]
	public void Remove_KeepsActiveImage() {
		this._sut.Start(CreateFiles(4));
		this._sut.MoveActive(1);
		var last = this._sut.Items.Last();

		this._sut.Remove(last);
		this.GetFileIds().ShouldBe([1L, 2L, 3L]);
		this.GetActiveFileId().ShouldBe(2L);
		this._sut.Items.Select(x => x.IsLargestFileSize.Value).ShouldBe([false, false, true]);

		// すでに外した画像を指定しても何も起きない
		this._sut.Remove(last);
		this.GetFileIds().ShouldBe([1L, 2L, 3L]);

		this._sut.Remove(this._sut.ActiveItem.Value!);
		this.GetFileIds().ShouldBe([1L, 3L]);
		this.GetActiveFileId().ShouldBe(3L);
	}

	/// <summary>
	/// 最後の 1 枚は、比べる相手がないので最大の値の印を付けずに表示したままにし、
	/// それも外したら比較を終えることを検証します。
	/// </summary>
	[Fact]
	public void Remove_KeepsLastImageUntilItIsRemoved() {
		this._sut.Start(CreateFiles(2));

		this._sut.Remove(this._sut.Items.First());
		this._sut.IsComparing.Value.ShouldBeTrue();
		this.GetFileIds().ShouldBe([2L]);
		this.GetActiveFileId().ShouldBe(2L);
		this._sut.Items.First().IsLargestFileSize.Value.ShouldBeFalse();

		this._sut.Remove(this._sut.Items.First());
		this._sut.IsComparing.Value.ShouldBeFalse();
		this._sut.ActiveItem.Value.ShouldBeNull();
	}

	private long[] GetFileIds() {
		return this._sut.Items.Select(x => x.Item.FileModel.Id).ToArray();
	}

	private long? GetActiveFileId() {
		return this._sut.ActiveItem.Value?.Item.FileModel.Id;
	}

	/// <summary>
	/// 画像を指定した枚数だけ作ります。ファイルサイズは番号が大きいほど大きくします。
	/// </summary>
	/// <param name="count">作る枚数</param>
	/// <returns>画像の ViewModel</returns>
	private static IMediaItemViewModel[] CreateFiles(int count) {
		return Enumerable.Range(1, count).Select(x => CreateFile(x, $"/media/{x}.jpg", fileSize: x * 100)).ToArray();
	}

	private static IMediaItemViewModel CreateFile(
		long id,
		string filePath,
		MediaType mediaType = MediaType.Image,
		ComparableSize? resolution = null,
		long fileSize = 0,
		DateTime? takenTime = null) {
		var model = new Mock<IMediaItemModel>();
		model.SetupGet(x => x.Id).Returns(id);
		model.SetupGet(x => x.FilePath).Returns(filePath);
		model.SetupGet(x => x.MediaType).Returns(mediaType);
		model.SetupGet(x => x.Resolution).Returns(resolution);
		model.SetupGet(x => x.FileSize).Returns(fileSize);
		model.SetupGet(x => x.TakenTime).Returns(takenTime);
		var viewModel = new Mock<IMediaItemViewModel>();
		viewModel.SetupGet(x => x.FileModel).Returns(model.Object);
		viewModel.SetupGet(x => x.FilePath).Returns(filePath);
		viewModel.SetupGet(x => x.MediaType).Returns(mediaType);
		return viewModel.Object;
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