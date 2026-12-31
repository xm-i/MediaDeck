using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FileRecycler"/> の単体テスト。
/// </summary>
public sealed class FileRecyclerTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly AppNotificationDispatcher _notificationDispatcher = new();
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;
	private readonly FileChangeTracker _tracker;
	private readonly Mock<IRecycleBinService> _recycleBinMock = new();
	private readonly Mock<IOpenFileReleaseService> _openFileReleaseService = new();
	private readonly FileRecycler _recycler;

	/// <summary>
	/// <see cref="FileRecyclerTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FileRecyclerTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), "MediaDeckFileRecyclerTests_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(this._tempDir);
		this._subscription = this._notificationDispatcher.Notify.Subscribe(this._notifications.Add);
		this._tracker = new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, TestConfigModelFactory.Create());
		var filesManager = new FilesManager(this._dbFactory, this._notificationDispatcher, new DatabaseWriteCoordinator(), new StubStringProvider(), new Mock<IFilePathService>().Object, TestTagUsageCountUpdater.Create());
		this._recycler = new FileRecycler(filesManager, this._recycleBinMock.Object, this._openFileReleaseService.Object, this._tracker, this._notificationDispatcher, new StubStringProvider(), NullLogger<FileRecycler>.Instance);
	}

	/// <summary>
	/// テストで作ったファイルとリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._subscription.Dispose();
		this._tracker.Dispose();
		this._dbFactory.Dispose();
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	/// <summary>
	/// ごみ箱へ移動する前に、アプリ自身が開いているファイルを閉じさせることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBinAsync_ReleasesOpenFilesBeforeMoving() {
		var path = this.CreateFile("video.mp4");
		var calls = new List<string>();
		this._openFileReleaseService
			.Setup(x => x.ReleaseAsync(It.IsAny<IEnumerable<string>>()))
			.Callback<IEnumerable<string>>(x => calls.Add($"release:{string.Join(',', x)}"))
			.Returns(Task.CompletedTask);
		this._recycleBinMock
			.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>()))
			.Callback(() => calls.Add("recycle"))
			.Returns([]);

		await this._recycler.MoveToRecycleBinAsync([CreateModel(1, path, MediaType.Video)]);

		calls.ShouldBe([$"release:{path}", "recycle"]);
	}

	/// <summary>
	/// ごみ箱へ移動できたファイルと、もともと無かったファイルは DB から削除され、移動できなかったファイルは DB に残って失敗が通知されることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBinAsync_RemovesRecycledAndMissingFiles_KeepsFailedOnes() {
		var recycled = this.CreateFile("recycled.jpg");
		var locked = this.CreateFile("locked.jpg");
		var missing = Path.Combine(this._tempDir, "missing.jpg");
		await this.AddMediaItemsAsync((1, recycled, MediaType.Image), (2, locked, MediaType.Image), (3, missing, MediaType.Image));
		this._recycleBinMock
			.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>()))
			.Returns<IReadOnlyList<string>>(_ => {
				TestFiles.Delete(recycled);
				return (IReadOnlyList<string>)[recycled];
			});

		var removedCount = await this._recycler.MoveToRecycleBinAsync([
			CreateModel(1, recycled, MediaType.Image),
			CreateModel(2, locked, MediaType.Image),
			CreateModel(3, missing, MediaType.Image),
		]);

		removedCount.ShouldBe(2);
		this._recycleBinMock.Verify(x => x.MoveToRecycleBin(It.Is<IReadOnlyList<string>>(p => p.Count == 2 && p.Contains(recycled) && p.Contains(locked))), Times.Once);
		(await this.GetRemainingIdsAsync()).ShouldBe([2L]);
		this._notifications.Select(x => x.Message).ShouldBe(["FileRecycler_MovedToRecycleBin", "FileRecycler_MoveFailed_Message"]);
	}

	/// <summary>
	/// フォルダグループはごみ箱へ送らず、DB からも削除しないことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBinAsync_SkipsFolderGroups() {
		var folder = Path.Combine(this._tempDir, "group");
		Directory.CreateDirectory(folder);
		await this.AddMediaItemsAsync((1, folder, MediaType.FolderGroup));

		var removedCount = await this._recycler.MoveToRecycleBinAsync([CreateModel(1, folder, MediaType.FolderGroup)]);

		removedCount.ShouldBe(0);
		this._recycleBinMock.Verify(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>()), Times.Never);
		(await this.GetRemainingIdsAsync()).ShouldBe([1L]);
		this._notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// ごみ箱への移動がすべて取り消されたとき、登録がそのまま残ることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBinAsync_WhenNothingIsRecycled_KeepsAllRecords() {
		var first = this.CreateFile("first.jpg");
		var second = this.CreateFile("second.jpg");
		await this.AddMediaItemsAsync((1, first, MediaType.Image), (2, second, MediaType.Image));
		this._recycleBinMock.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns([]);

		var removedCount = await this._recycler.MoveToRecycleBinAsync([CreateModel(1, first, MediaType.Image), CreateModel(2, second, MediaType.Image)]);

		removedCount.ShouldBe(0);
		(await this.GetRemainingIdsAsync()).ShouldBe([1L, 2L]);
		this._notifications.Select(x => x.Message).ShouldBe(["FileRecycler_MoveFailed_Message"]);
	}

	/// <summary>
	/// ドライブや共有フォルダが切断されているとき、ファイルが見えなくても登録を残し、接続の確認を促す通知を出すことを検証します（#380）。
	/// </summary>
	[Fact]
	public async Task MoveToRecycleBinAsync_WhenStorageIsUnavailable_KeepsRecords() {
		var first = Path.Combine(this._tempDir, "first.jpg");
		var second = Path.Combine(this._tempDir, "second.jpg");
		await this.AddMediaItemsAsync((1, first, MediaType.Image), (2, second, MediaType.Image));
		this._recycleBinMock.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns([]);
		var checkedRoots = new List<string>();
		this._recycler.RootExists = root => {
			checkedRoots.Add(root);
			return false;
		};

		var removedCount = await this._recycler.MoveToRecycleBinAsync([CreateModel(1, first, MediaType.Image), CreateModel(2, second, MediaType.Image)]);

		removedCount.ShouldBe(0);
		(await this.GetRemainingIdsAsync()).ShouldBe([1L, 2L]);
		this._notifications.Select(x => x.Message).ShouldBe(["FileRecycler_StorageUnavailable_Message"]);
		// 切断された共有フォルダの確認には時間がかかるため、同じルートは 1 回だけ確かめる
		checkedRoots.ShouldBe([Path.GetPathRoot(first)!]);
	}

	private string CreateFile(string name) {
		var path = Path.Combine(this._tempDir, name);
		File.WriteAllBytes(path, [1, 2, 3]);
		return path;
	}

	private async Task AddMediaItemsAsync(params (long Id, string Path, MediaType Type)[] items) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		foreach (var (id, path, type) in items) {
			db.MediaItems.Add(new MediaItem { MediaItemId = id, MediaType = type, FilePath = path, DirectoryPath = this._tempDir, Description = "", IsUnderFolderGroup = false });
		}
		await db.SaveChangesAsync();
	}

	private async Task<long[]> GetRemainingIdsAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.OrderBy(x => x.MediaItemId).Select(x => x.MediaItemId).ToArrayAsync();
	}

	private static IMediaItemModel CreateModel(long id, string path, MediaType type) {
		var mock = new Mock<IMediaItemModel>();
		mock.SetupGet(x => x.Id).Returns(id);
		mock.SetupGet(x => x.FilePath).Returns(path);
		mock.SetupGet(x => x.MediaType).Returns(type);
		return mock.Object;
	}
}