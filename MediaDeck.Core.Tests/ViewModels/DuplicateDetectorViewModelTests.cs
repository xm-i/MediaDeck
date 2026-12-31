using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.DuplicateFileDetector;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.ViewModels.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="DuplicateDetectorViewModel"/> の単体テスト。
/// </summary>
public sealed class DuplicateDetectorViewModelTests : IDisposable {
	private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MediaDeckDuplicateDetectorTests_" + Guid.NewGuid().ToString("N"));
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly FileChangeTracker _tracker;
	private readonly DuplicateFileDetectorService _detector;
	private readonly Mock<IRecycleBinService> _recycleBin = new();
	private readonly Mock<IMediaItemTypeService> _mediaItemTypeService = new();
	private readonly List<Mock<IMediaItemModel>> _createdModels = [];
	private readonly FileRecycler _recycler;

	/// <summary>
	/// <see cref="DuplicateDetectorViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DuplicateDetectorViewModelTests() {
		Directory.CreateDirectory(this._tempDir);
		var notificationDispatcher = new AppNotificationDispatcher();
		this._tracker = new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, TestConfigModelFactory.Create());
		var filesManager = new FilesManager(this._dbFactory, notificationDispatcher, new DatabaseWriteCoordinator(), new StubStringProvider(), new Mock<IFilePathService>().Object, TestTagUsageCountUpdater.Create());
		this._recycler = new FileRecycler(filesManager, this._recycleBin.Object, new Mock<IOpenFileReleaseService>().Object, this._tracker, notificationDispatcher, new StubStringProvider(), NullLogger<FileRecycler>.Instance);
		this._detector = new DuplicateFileDetectorService(this._dbFactory);

		this._recycleBin.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns<IReadOnlyList<string>>(paths => {
			foreach (var path in paths) {
				TestFiles.Delete(path);
			}
			return paths;
		});
		this._mediaItemTypeService.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>())).Returns<MediaItem>(record => {
			var model = new Mock<IMediaItemModel>();
			model.SetupGet(x => x.Id).Returns(record.MediaItemId);
			model.SetupGet(x => x.FilePath).Returns(record.FilePath);
			model.SetupGet(x => x.DirectoryPath).Returns(record.DirectoryPath);
			model.SetupGet(x => x.MediaType).Returns(record.MediaType);
			model.SetupGet(x => x.Tags).Returns([]);
			this._createdModels.Add(model);
			return model.Object;
		});
		this._mediaItemTypeService.Setup(x => x.CreateMediaItemViewModel(It.IsAny<IMediaItemModel>())).Returns<IMediaItemModel>(model => {
			var viewModel = new Mock<IMediaItemViewModel>();
			viewModel.SetupGet(x => x.FileModel).Returns(model);
			return viewModel.Object;
		});
	}

	/// <inheritdoc />
	public void Dispose() {
		this._detector.Dispose();
		this._tracker.Dispose();
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._tempDir);
	}

	/// <summary>
	/// 検出が終わると先頭のグループが選ばれ、その中のファイルが並ぶことを検証します。
	/// </summary>
	[Fact]
	public async Task Detect_SelectsFirstGroup() {
		await this.SeedAsync();
		using var sut = this.CreateSut();

		await this.DetectAsync(sut);

		GetFileIds(sut).ShouldBe([1L, 2L, 3L]);
		sut.ShowResults.Value.ShouldBeTrue();
		sut.ShowIntro.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 3 件のグループから 1 件をごみ箱へ送ると、同じグループの残り 2 件が選ばれたままになることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBin_WhenDuplicatesRemain_StaysOnSameGroup() {
		await this.SeedAsync();
		using var sut = this.CreateSut();
		await this.DetectAsync(sut);

		await sut.MoveToRecycleBinAsync(sut.SelectedGroupFiles.Value![1]);

		GetFileIds(sut).ShouldBe([1L, 3L]);
		sut.DuplicateGroupCount.Value.ShouldBe(2);
		(await this.GetRegisteredIdsAsync()).ShouldBe([1L, 3L, 4L, 5L]);
	}

	/// <summary>
	/// 残りが 1 件になったグループが一覧から消え、次のグループが選ばれることを検証します。最後のグループが消えたら選択も空になる。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBin_WhenGroupIsResolved_SelectsNextGroupThenNothing() {
		await this.SeedAsync();
		using var sut = this.CreateSut();
		await this.DetectAsync(sut);
		await sut.MoveToRecycleBinAsync(sut.SelectedGroupFiles.Value![0]);

		await sut.MoveToRecycleBinAsync(sut.SelectedGroupFiles.Value![0]);
		GetFileIds(sut).ShouldBe([4L, 5L]);

		await sut.MoveToRecycleBinAsync(sut.SelectedGroupFiles.Value![0]);
		sut.SelectedGroup.Value.ShouldBeNull();
		sut.SelectedGroupFiles.Value.ShouldBeNull();
		sut.ShowNoResult.Value.ShouldBeTrue();
	}

	/// <summary>
	/// ごみ箱へ送れなかったときに、一覧と登録がそのまま残ることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBin_WhenFailed_KeepsList() {
		await this.SeedAsync();
		this._recycleBin.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns([]);
		using var sut = this.CreateSut();
		await this.DetectAsync(sut);

		await sut.MoveToRecycleBinAsync(sut.SelectedGroupFiles.Value![0]);

		GetFileIds(sut).ShouldBe([1L, 2L, 3L]);
		(await this.GetRegisteredIdsAsync()).Length.ShouldBe(5);
	}

	/// <summary>
	/// 選ぶグループを変えたときと画面を閉じたときに、使い終わったファイルのモデルが破棄されることを検証します。
	/// </summary>
	[Fact]
	public async Task SelectionChangeAndDispose_ReleaseFileModels() {
		await this.SeedAsync();
		using var sut = this.CreateSut();
		await this.DetectAsync(sut);
		var firstGroupModels = this._createdModels.ToArray();

		sut.SelectedGroup.Value = sut.DuplicateGroups.Last();
		foreach (var model in firstGroupModels) {
			model.Verify(x => x.Dispose(), Times.Once);
		}
		var secondGroupModels = this._createdModels.Except(firstGroupModels).ToArray();
		secondGroupModels.Length.ShouldBe(2);

		sut.Dispose();
		foreach (var model in secondGroupModels) {
			model.Verify(x => x.Dispose(), Times.Once);
		}
	}

	private DuplicateDetectorViewModel CreateSut() {
		var filePathService = new Mock<IFilePathService>();
		return new DuplicateDetectorViewModel(this._detector, this._mediaItemTypeService.Object, new StubStringProvider(), filePathService.Object, this._recycler);
	}

	private static long[] GetFileIds(DuplicateDetectorViewModel sut) {
		return sut.SelectedGroupFiles.Value.ShouldNotBeNull().Select(x => x.Item.FileModel.Id).ToArray();
	}

	/// <summary>
	/// 検出を実行し、結果が選択されるまで待機します。
	/// </summary>
	/// <param name="sut">テスト対象</param>
	/// <returns>完了を表すタスク</returns>
	private async Task DetectAsync(DuplicateDetectorViewModel sut) {
		sut.DetectCommand.Execute(Unit.Default);
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (sut.SelectedGroupFiles.Value == null) {
			(DateTime.UtcNow < timeout).ShouldBeTrue("時間内に検出が終わりませんでした");
			await Task.Delay(10);
		}
	}

	/// <summary>
	/// 3 件が同じ内容のグループと、2 件が同じ内容のグループを登録します。
	/// </summary>
	/// <returns>完了を表すタスク</returns>
	private async Task SeedAsync() {
		MediaItem Create(long id, string name, string hash) {
			var path = Path.Combine(this._tempDir, name);
			File.WriteAllText(path, hash);
			return TestMediaItems.Create(id, path, configure: x => x.FullHash = hash);
		}

		await TestMediaItems.SeedAsync(
			this._dbFactory,
			Create(1, "a1.jpg", "hash-a"),
			Create(2, "a2.jpg", "hash-a"),
			Create(3, "a3.jpg", "hash-a"),
			Create(4, "b1.jpg", "hash-b"),
			Create(5, "b2.jpg", "hash-b"));
	}

	private async Task<long[]> GetRegisteredIdsAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.Select(x => x.MediaItemId).Order().ToArrayAsync();
	}
}