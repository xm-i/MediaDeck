using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.FileChangeMonitor;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileChangeMonitor;

/// <summary>
/// <see cref="FileChangeMonitorService"/> の単体テストクラスです。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileChangeMonitorServiceTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;
	private readonly Mock<IDbContextFactory<MediaDeckDbContext>> _dbFactoryMock;
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;
	private readonly IStringProvider _stringProvider;
	private readonly AppNotificationDispatcher _appNotifDispatcher;
	private readonly FileRegistrar _fileRegistrar;
	private readonly FileChangeTracker _tracker;
	private readonly Mock<IFilePathService> _filePathServiceMock = new();
	private readonly FileChangeMonitorService _sut;
	private readonly List<string> _registeredPaths = [];
	private readonly string _tempRoot;

	/// <summary>
	/// <see cref="FileChangeMonitorServiceTests"/> の新しいインスタンスを初期化します。
	/// </summary>
	public FileChangeMonitorServiceTests() {
		this._tempRoot = Path.Combine(Path.GetTempPath(), $"MediaDeck_FCMS_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempRoot);

		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
		this._options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.Options;
		using (var initDb = new MediaDeckDbContext(this._options)) {
			initDb.Database.EnsureCreated();
		}

		this._dbFactoryMock = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		this._dbFactoryMock.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(() => new MediaDeckDbContext(this._options));

		var services = new ServiceCollection();
		services.AddSingleton<PathConfigModel>();
		services.AddSingleton<ExecutionConfigModel>();
		services.AddTransient<ExtensionObjectModel>();
		services.AddSingleton<ScanConfigModel>();
		services.AddSingleton<ThumbnailConfigModel>();
		services.AddSingleton<SearchConfigModel>();
		services.AddSingleton<EnvironmentConfigModel>();
		services.AddSingleton<UiConfigModel>();
		services.AddSingleton<WebViewerConfigModel>();
		services.AddSingleton<DisplayItemsConfigModel>();
		services.AddSingleton<FolderManagerConfigModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton<ConfigModel>();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		this._serviceProvider = services.BuildServiceProvider();
		this._config = this._serviceProvider.GetRequiredService<ConfigModel>();

		var trackerLogger = new Mock<ILogger<FileChangeTracker>>();
		this._tracker = new FileChangeTracker(this._dbFactoryMock.Object, trackerLogger.Object, this._config);

		var logger = new Mock<ILogger<FileChangeMonitorService>>();
		this._appNotifDispatcher = new AppNotificationDispatcher();
		var dbWriteCoord = new Mock<IDatabaseWriteCoordinator>();
		dbWriteCoord.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>(async (op, ct) => await op(ct));

		var unknownFactoryMock = new Mock<IMediaItemFactory>();
		unknownFactoryMock.Setup(x => x.MediaType).Returns(MediaType.Unknown);

		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>()))
			.Callback<string>(path => {
				lock (this._registeredPaths) {
					this._registeredPaths.Add(path);
				}
			})
			.Returns(unknownFactoryMock.Object);

		this._fileRegistrar = new FileRegistrar(this._config, new Mock<ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		this._stringProvider = this._serviceProvider.GetRequiredService<IStringProvider>();
		this._sut = new FileChangeMonitorService(this._dbFactoryMock.Object, this._tracker, logger.Object, this._appNotifDispatcher, this._fileRegistrar, dbWriteCoord.Object, this._stringProvider, this._filePathServiceMock.Object, TestTagUsageCountUpdater.Create());
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._fileRegistrar.Dispose();
		this._serviceProvider.Dispose();
		this._connection.Dispose();
		if (Directory.Exists(this._tempRoot)) {
			try {
				Directory.Delete(this._tempRoot, recursive: true);
			} catch {
				// クリーンアップ失敗は無視
			}
		}
	}

	private async Task WaitForRegisteredCountAsync(int expectedCount) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (DateTime.UtcNow < deadline) {
			lock (this._registeredPaths) {
				if (this._registeredPaths.Count >= expectedCount) {
					return;
				}
			}
			await Task.Delay(25);
		}
	}

	[Fact]
	public void Tracker_IsNotNull() {
		this._sut.Tracker.ShouldNotBeNull();
	}

	[Fact]
	public void DiscardChanges_RemovesItemsFromTracker() {
		var item = new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = "test.jpg" };
		this._tracker.UnprocessedChanges.Add(item);

		this._sut.DiscardChanges([item]);

		this._tracker.UnprocessedChanges.ShouldNotContain(item);
	}

	[Fact]
	public async Task ApplyChangesAsync_AddedItem_EnqueuesInRegistrar() {
		var item = new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = "new.jpg" };
		this._tracker.UnprocessedChanges.Add(item);

		await this._sut.ApplyChangesAsync([item], false);
		await this.WaitForRegisteredCountAsync(1);

		this._tracker.UnprocessedChanges.ShouldNotContain(item);
		lock (this._registeredPaths) {
			this._registeredPaths.ShouldBe(["new.jpg"]);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_MovedItem_UpdatesFilePathAndDirectoryPath() {
		var oldDir = Path.GetFullPath("OldFolder");
		var newDir = Path.GetFullPath("NewFolder");
		var oldPath = Path.Combine(oldDir, "image.png");
		var newPath = Path.Combine(newDir, "image.png");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 100,
				MediaType = MediaType.Image,
				FilePath = oldPath,
				DirectoryPath = oldDir,
				Description = string.Empty,
				IsUnderFolderGroup = false,
			});
			await db.SaveChangesAsync();
		}

		var item = new FileChangeItem {
			ChangeType = FileChangeType.Moved,
			MediaItemId = 100,
			OldPath = oldPath,
			NewPath = newPath,
		};
		this._tracker.UnprocessedChanges.Add(item);

		await this._sut.ApplyChangesAsync([item], false);

		await using (var db = new MediaDeckDbContext(this._options)) {
			var updated = await db.MediaItems.FindAsync(100L);
			updated.ShouldNotBeNull();
			updated.FilePath.ShouldBe(newPath);
			updated.DirectoryPath.ShouldBe(newDir);
		}
	}

	/// <summary>
	/// 移動前に「見つからない」状態だったファイルの移動・リネームを反映すると、存在する状態に戻ることを検証します（#374）。
	/// </summary>
	/// <param name="changeType">変更の種類</param>
	[Theory]
	[InlineData(FileChangeType.Moved)]
	[InlineData(FileChangeType.Renamed)]
	public async Task ApplyChangesAsync_MovedMissingItem_RestoresIsExists(FileChangeType changeType) {
		var oldPath = Path.Combine(this._tempRoot, "old.png");
		var newPath = Path.Combine(this._tempRoot, "new.png");
		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(TestMediaItems.Create(100, oldPath, configure: x => x.IsExists = false));
			await db.SaveChangesAsync();
		}
		var item = new FileChangeItem { ChangeType = changeType, MediaItemId = 100, OldPath = oldPath, NewPath = newPath };
		this._tracker.UnprocessedChanges.Add(item);

		await this._sut.ApplyChangesAsync([item], false);

		await using var verifyDb = new MediaDeckDbContext(this._options);
		var updated = (await verifyDb.MediaItems.FindAsync(100L)).ShouldNotBeNull();
		updated.FilePath.ShouldBe(newPath);
		updated.IsExists.ShouldBeTrue();
	}

	[Fact]
	public async Task ApplyChangesAsync_CreatedThenRenamed_EnqueuesFinalRenamedPathInRegistrar() {
		var initialPath = Path.Combine(this._tempRoot, "initial.jpg");
		var renamedPath = Path.Combine(this._tempRoot, "final_name.jpg");
		File.WriteAllText(renamedPath, "image-bytes");

		this._tracker.OnCreated(initialPath);
		this._tracker.OnRenamed(initialPath, renamedPath);
		await this._tracker.ProcessPendingChangesAsync();

		this._tracker.UnprocessedChanges.Count.ShouldBe(1);
		await this._sut.ApplyChangesAsync(this._tracker.UnprocessedChanges.ToArray(), false);
		await this.WaitForRegisteredCountAsync(1);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		lock (this._registeredPaths) {
			this._registeredPaths.ShouldBe([renamedPath]);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_MovingFilesIntoAndOutOfFolderGroup_UpdatesIsUnderFolderGroup() {
		var groupDir = Path.Combine(this._tempRoot, "AlbumGroup");
		var outsideDir = Path.Combine(this._tempRoot, "Loose");
		var fileEnteringGroupOld = Path.Combine(outsideDir, "enter.jpg");
		var fileEnteringGroupNew = Path.Combine(groupDir, "enter.jpg");
		var fileLeavingGroupOld = Path.Combine(groupDir, "leave.jpg");
		var fileLeavingGroupNew = Path.Combine(outsideDir, "leave.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.FolderGroup,
					FilePath = groupDir,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = fileEnteringGroupOld,
					DirectoryPath = outsideDir,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 3,
					MediaType = MediaType.Image,
					FilePath = fileLeavingGroupOld,
					DirectoryPath = groupDir,
					Description = string.Empty,
					IsUnderFolderGroup = true,
				});
			await db.SaveChangesAsync();
		}

		var changes = new[] {
			new FileChangeItem { MediaItemId = 2, ChangeType = FileChangeType.Moved, OldPath = fileEnteringGroupOld, NewPath = fileEnteringGroupNew },
			new FileChangeItem { MediaItemId = 3, ChangeType = FileChangeType.Moved, OldPath = fileLeavingGroupOld, NewPath = fileLeavingGroupNew }
		};
		this._tracker.UnprocessedChanges.AddRange(changes);

		await this._sut.ApplyChangesAsync(changes, false);

		await using (var db = new MediaDeckDbContext(this._options)) {
			var entered = await db.MediaItems.FindAsync(2L);
			var left = await db.MediaItems.FindAsync(3L);
			entered!.IsUnderFolderGroup.ShouldBeTrue();
			entered.FilePath.ShouldBe(fileEnteringGroupNew);
			left!.IsUnderFolderGroup.ShouldBeFalse();
			left.FilePath.ShouldBe(fileLeavingGroupNew);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_DeletedFolderGroup_UpdatesChildItemsIsUnderFolderGroupToFalse() {
		var groupDir = Path.Combine(this._tempRoot, "RemovedGroup");
		var childFile = Path.Combine(groupDir, "Sub", "pic.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 10,
					MediaType = MediaType.FolderGroup,
					FilePath = groupDir,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 11,
					MediaType = MediaType.Image,
					FilePath = childFile,
					DirectoryPath = Path.Combine(groupDir, "Sub"),
					Description = string.Empty,
					IsUnderFolderGroup = true,
				});
			await db.SaveChangesAsync();
		}

		var deleteGroup = new FileChangeItem {
			MediaItemId = 10,
			ChangeType = FileChangeType.Deleted,
			OldPath = groupDir,
		};
		this._tracker.UnprocessedChanges.Add(deleteGroup);

		await this._sut.ApplyChangesAsync([deleteGroup], false);

		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(10L)).ShouldBeNull();
			var child = await db.MediaItems.FindAsync(11L);
			child.ShouldNotBeNull();
			child.IsUnderFolderGroup.ShouldBeFalse();
		}
	}

	/// <summary>
	/// 削除の反映で DB から削除したアイテムのサムネイルファイルを削除し、移動したアイテムのサムネイルは残すことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_Deleted_DeletesThumbnailFilesOfRemovedItemsOnly() {
		var deletedFile = Path.Combine(this._tempRoot, "deleted.jpg");
		var movedOld = Path.Combine(this._tempRoot, "old.jpg");
		var movedNew = Path.Combine(this._tempRoot, "new.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 20,
					MediaType = MediaType.Image,
					FilePath = deletedFile,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
					ThumbnailFileName = "deleted-thumb.jpg",
					ThumbnailSourceFileName = "deleted-source.png",
					ThumbnailSize = 300,
					LargeThumbnailSize = 1920,
				},
				new MediaItem {
					MediaItemId = 21,
					MediaType = MediaType.Image,
					FilePath = movedOld,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
					ThumbnailFileName = "moved-thumb.jpg",
					ThumbnailSize = 300,
				});
			await db.SaveChangesAsync();
		}

		var delete = new FileChangeItem { MediaItemId = 20, ChangeType = FileChangeType.Deleted, OldPath = deletedFile };
		var move = new FileChangeItem { MediaItemId = 21, ChangeType = FileChangeType.Renamed, OldPath = movedOld, NewPath = movedNew };
		this._tracker.UnprocessedChanges.Add(delete);
		this._tracker.UnprocessedChanges.Add(move);

		await this._sut.ApplyChangesAsync([delete, move], false);

		this._filePathServiceMock.Verify(x => x.DeleteThumbnailFiles("deleted-thumb.jpg", 300, 1920), Times.Once);
		this._filePathServiceMock.Verify(x => x.DeleteThumbnailSourceFile("deleted-source.png"), Times.Once);
		this._filePathServiceMock.Verify(x => x.DeleteThumbnailFiles("moved-thumb.jpg", It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
	}

	[Fact]
	public async Task ApplyChangesAsync_AddedFilesAndFolderGroup_EnqueuesFilesBeforeDirectory() {
		var albumDir = Path.Combine(this._tempRoot, "NewAlbum");
		var fileInAlbum = Path.Combine(albumDir, "01.jpg");
		Directory.CreateDirectory(albumDir);
		File.WriteAllText(fileInAlbum, "photo");

		var items = new[] {
			new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = albumDir },
			new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = fileInAlbum }
		};
		this._tracker.UnprocessedChanges.AddRange(items);

		await this._sut.ApplyChangesAsync(items, false);
		await this.WaitForRegisteredCountAsync(2);

		lock (this._registeredPaths) {
			this._registeredPaths.ShouldBe([fileInAlbum, albumDir]);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_RenamedFollowedByAddedAtOldPath_UpdatesDbBeforeRegistration() {
		var oldPath = Path.Combine(this._tempRoot, "reuse.jpg");
		var movedPath = Path.Combine(this._tempRoot, "moved.jpg");
		File.WriteAllText(oldPath, "brand-new");
		File.WriteAllText(movedPath, "existing");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 20,
				MediaType = MediaType.Image,
				FilePath = oldPath,
				DirectoryPath = this._tempRoot,
				Description = string.Empty,
				IsUnderFolderGroup = false,
			});
			await db.SaveChangesAsync();
		}

		var items = new[] {
			new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = oldPath },
			new FileChangeItem { MediaItemId = 20, ChangeType = FileChangeType.Renamed, OldPath = oldPath, NewPath = movedPath }
		};
		this._tracker.UnprocessedChanges.AddRange(items);

		var filesChangedNotified = false;
		using var sub = FileNotifications.FilesChanged.Subscribe(_ => filesChangedNotified = true);

		await this._sut.ApplyChangesAsync(items, false);
		await this.WaitForRegisteredCountAsync(1);

		filesChangedNotified.ShouldBeTrue();
		await using (var db = new MediaDeckDbContext(this._options)) {
			var moved = await db.MediaItems.FindAsync(20L);
			moved!.FilePath.ShouldBe(movedPath);
		}
		lock (this._registeredPaths) {
			this._registeredPaths.ShouldBe([oldPath]);
		}
	}

	[Fact]
	public async Task RealFileSystemWatcher_FolderMoveAndCreateThenRename_DetectsAccurately() {
		var folderA = Path.Combine(this._tempRoot, "FolderA");
		var folderB = Path.Combine(this._tempRoot, "FolderB");
		var subA = Path.Combine(folderA, "Sub");
		Directory.CreateDirectory(subA);
		var oldImg = Path.Combine(subA, "img1.jpg");
		File.WriteAllText(oldImg, "existing-image-data");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 50,
				MediaType = MediaType.Image,
				FilePath = oldImg,
				DirectoryPath = subA,
				Description = string.Empty,
				IsExists = true,
				IsUnderFolderGroup = false,
			});
			await db.SaveChangesAsync();
		}

		this._tracker.StabilityDelay = TimeSpan.FromMilliseconds(100);
		this._sut.StartMonitoring();
		this._config.FolderManagerConfig.Folders.Add(new FolderModel {
			FolderPath = this._tempRoot,
			IsGroupingRoot = false
		});

		// 実OS上でフォルダ移動と新規作成→即リネームを実行
		TestFiles.MoveDirectory(folderA, folderB);
		var createdTmp = Path.Combine(this._tempRoot, "temp_created.jpg");
		var renamedNew = Path.Combine(this._tempRoot, "final_created.jpg");
		File.WriteAllText(createdTmp, "brand-new-image-data");
		TestFiles.Move(createdTmp, renamedNew);

		var expectedMovedImg = Path.Combine(folderB, "Sub", "img1.jpg");
		// OS の通知が届くまでの時間は決まっておらず、途中の状態が見えることもあるため、件数もそろうまで長めに待ち、そろった時点の内容を確かめる
		var changes = GetChanges();
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (!IsDetected() && DateTime.UtcNow < deadline) {
			await Task.Delay(50);
			changes = GetChanges();
		}

		changes.Count.ShouldBe(2);
		changes.ShouldContain(x =>
			x.MediaItemId == 50
			&& x.ChangeType == FileChangeType.Renamed
			&& x.OldPath == oldImg
			&& x.NewPath == expectedMovedImg);
		changes.ShouldContain(x =>
			x.MediaItemId == null
			&& x.ChangeType == FileChangeType.Added
			&& x.NewPath == renamedNew);

		// 別のスレッドが追加している途中で写さないよう、ロックを取得する
		List<FileChangeItem> GetChanges() {
			lock (this._tracker.UnprocessedChanges.SyncRoot) {
				return this._tracker.UnprocessedChanges.ToList();
			}
		}

		bool IsDetected() {
			return changes.Count == 2
				&& changes.Any(x => x.MediaItemId == 50 && x.NewPath == expectedMovedImg)
				&& changes.Any(x => x.ChangeType == FileChangeType.Added && x.NewPath == renamedNew);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_SwapRename_UpdatesBothItemsWithoutUniqueConstraintError() {
		var pathA = Path.Combine(this._tempRoot, "SwapA.jpg");
		var pathB = Path.Combine(this._tempRoot, "SwapB.jpg");
		var pathTmp = Path.Combine(this._tempRoot, "SwapTmp.jpg");
		File.WriteAllText(pathA, "was-b");
		File.WriteAllText(pathB, "was-a");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = pathA,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = pathB,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		this._tracker.OnRenamed(pathA, pathTmp);
		this._tracker.OnRenamed(pathB, pathA);
		this._tracker.OnRenamed(pathTmp, pathB);
		await this._tracker.ProcessPendingChangesAsync();

		this._tracker.UnprocessedChanges.Count.ShouldBe(2);

		await this._sut.ApplyChangesAsync(this._tracker.UnprocessedChanges.ToArray(), false);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(pathB);
			(await db.MediaItems.FindAsync(2L))!.FilePath.ShouldBe(pathA);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_ChainedRename_UpdatesAllItemsWithoutUniqueConstraintError() {
		var pathA = Path.Combine(this._tempRoot, "ChainA.jpg");
		var pathB = Path.Combine(this._tempRoot, "ChainB.jpg");
		var pathC = Path.Combine(this._tempRoot, "ChainC.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = pathA,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = pathB,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		var changes = new[] {
			new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Renamed, OldPath = pathA, NewPath = pathB },
			new FileChangeItem { MediaItemId = 2, ChangeType = FileChangeType.Renamed, OldPath = pathB, NewPath = pathC }
		};
		this._tracker.UnprocessedChanges.AddRange(changes);

		await this._sut.ApplyChangesAsync(changes, false);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(pathB);
			(await db.MediaItems.FindAsync(2L))!.FilePath.ShouldBe(pathC);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_OverwriteMove_DeletedAndRenamedTogether_Succeeds() {
		var srcPath = Path.Combine(this._tempRoot, "OverSrc.jpg");
		var dstPath = Path.Combine(this._tempRoot, "OverDst.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = srcPath,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = dstPath,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		var changes = new[] {
			new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Renamed, OldPath = srcPath, NewPath = dstPath },
			new FileChangeItem { MediaItemId = 2, ChangeType = FileChangeType.Deleted, OldPath = dstPath }
		};
		this._tracker.UnprocessedChanges.AddRange(changes);

		await this._sut.ApplyChangesAsync(changes, false);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(dstPath);
			(await db.MediaItems.FindAsync(2L)).ShouldBeNull();
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_OverwriteMove_RenamedOnlyWithoutDelete_RollsBackAndNotifiesError() {
		var srcPath = Path.Combine(this._tempRoot, "ConflictSrc.jpg");
		var dstPath = Path.Combine(this._tempRoot, "ConflictDst.jpg");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = srcPath,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = dstPath,
					DirectoryPath = this._tempRoot,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		var notifications = new List<AppNotification>();
		using var sub = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		var renamedOnly = new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Renamed, OldPath = srcPath, NewPath = dstPath };
		this._tracker.UnprocessedChanges.Add(renamedOnly);

		await this._sut.ApplyChangesAsync([renamedOnly], false);

		notifications.ShouldContain(n => n.Severity == NotificationSeverity.Error && n.Title == "FileChangeMonitor_ApplyError_Title");
		this._tracker.UnprocessedChanges.ShouldContain(renamedOnly);
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(srcPath);
		}
	}

	[Fact]
	public async Task ApplyChangesAsync_RechangedDuringApply_DoesNotLoseSubsequentMoveToC() {
		var pathA = Path.Combine(this._tempRoot, "ApplyA.jpg");
		var pathB = Path.Combine(this._tempRoot, "ApplyB.jpg");
		var pathC = Path.Combine(this._tempRoot, "ApplyC.jpg");
		File.WriteAllText(pathB, "apply-content");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				MediaType = MediaType.Image,
				FilePath = pathA,
				DirectoryPath = this._tempRoot,
				Description = string.Empty,
				IsUnderFolderGroup = false,
			});
			await db.SaveChangesAsync();
		}

		var pausedBeforeDbCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var resumeDbCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var delayedCoord = new Mock<IDatabaseWriteCoordinator>();
		delayedCoord.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>(async (op, ct) => {
				pausedBeforeDbCommit.TrySetResult();
				await resumeDbCommit.Task;
				await op(ct);
			});

		using var service = new FileChangeMonitorService(
			this._dbFactoryMock.Object,
			this._tracker,
			new Mock<ILogger<FileChangeMonitorService>>().Object,
			this._appNotifDispatcher,
			this._fileRegistrar,
			delayedCoord.Object,
			this._stringProvider,
			this._filePathServiceMock.Object,
			TestTagUsageCountUpdater.Create());

		this._tracker.OnRenamed(pathA, pathB);
		await this._tracker.ProcessPendingChangesAsync();
		var itemAtoB = this._tracker.UnprocessedChanges.Single();

		// A -> B の反映を開始し、DB更新の前に一時停止させる
		var applyTask = service.ApplyChangesAsync([itemAtoB], false);
		await pausedBeforeDbCommit.Task.WaitAsync(TestTimeouts.Wait);

		// 反映中に実体が B -> C へ変更され、Reconcile が UnprocessedChanges を A -> C へ更新
		TestFiles.Move(pathB, pathC);
		this._tracker.OnRenamed(pathB, pathC);
		await this._tracker.ProcessPendingChangesAsync();
		this._tracker.UnprocessedChanges.Single().NewPath.ShouldBe(pathC);

		// A -> B の反映を完了させても、C への変更は消えずに B -> C として残る
		resumeDbCommit.SetResult();
		await applyTask;

		this._tracker.UnprocessedChanges.Count.ShouldBe(1);
		var remaining = this._tracker.UnprocessedChanges[0];
		remaining.MediaItemId.ShouldBe(1L);
		remaining.ChangeType.ShouldBe(FileChangeType.Renamed);
		remaining.OldPath.ShouldBe(pathB);
		remaining.NewPath.ShouldBe(pathC);

		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(pathB);
		}
	}

	/// <summary>
	/// 複数の新規ファイルと複数フォルダグループを一括適用した場合に、
	/// 取りこぼしなく全ファイルがフォルダグループより先へキュー投入されることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_MultipleAddedFilesAndFolderGroups_EnqueuesAllViaBatchInExpectedOrder() {
		var dir1 = Path.Combine(this._tempRoot, "BatchAlbum1");
		var dir2 = Path.Combine(this._tempRoot, "BatchAlbum2");
		Directory.CreateDirectory(dir1);
		Directory.CreateDirectory(dir2);

		var files = Enumerable.Range(1, 6)
			.Select(i => {
				var p = Path.Combine(i <= 3 ? dir1 : dir2, $"img_{i:D2}.jpg");
				File.WriteAllText(p, $"content-{i}");
				return p;
			})
			.ToList();

		var items = new List<FileChangeItem> {
			new() { ChangeType = FileChangeType.Added, NewPath = dir1 },
			new() { ChangeType = FileChangeType.Added, NewPath = dir2 },
		};
		items.AddRange(files.Select(p => new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = p }));
		this._tracker.UnprocessedChanges.AddRange(items);

		await this._sut.ApplyChangesAsync(items, false);
		await this.WaitForRegisteredCountAsync(files.Count + 2);

		lock (this._registeredPaths) {
			this._registeredPaths.Count.ShouldBe(files.Count + 2);
			var firstDirIndex = Math.Min(this._registeredPaths.IndexOf(dir1), this._registeredPaths.IndexOf(dir2));
			firstDirIndex.ShouldBe(files.Count);
			foreach (var f in files) {
				this._registeredPaths.IndexOf(f).ShouldBeLessThan(firstDirIndex);
			}
		}
	}

	/// <summary>
	/// A -&gt; B の反映処理中に実体が B -&gt; A へ戻って Reconcile で相殺消去された場合でも、
	/// 反映完了後に自動再評価が走り、最新 DB (B) と実体 (A) の差分（B -&gt; A）が再検出されることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_RoundTripBackToADuringApply_ReschedulesAndDetectsBToA() {
		var pathA = Path.Combine(this._tempRoot, "RoundApplyA.jpg");
		var pathB = Path.Combine(this._tempRoot, "RoundApplyB.jpg");
		File.WriteAllText(pathB, "roundtrip-apply-content");
		var contentHash = FileHashUtility.ComputeFileHash(pathB);
		var contentSize = new FileInfo(pathB).Length;

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				MediaType = MediaType.Image,
				FilePath = pathA,
				DirectoryPath = this._tempRoot,
				PreHash = contentHash,
				FileSize = contentSize,
				Description = string.Empty,
				IsUnderFolderGroup = false,
			});
			await db.SaveChangesAsync();
		}

		var pausedBeforeDbCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var resumeDbCommit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var delayedCoord = new Mock<IDatabaseWriteCoordinator>();
		delayedCoord.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>(async (op, ct) => {
				pausedBeforeDbCommit.TrySetResult();
				await resumeDbCommit.Task;
				await op(ct);
			});

		this._tracker.StabilityDelay = TimeSpan.FromMilliseconds(50);
		using var service = new FileChangeMonitorService(
			this._dbFactoryMock.Object,
			this._tracker,
			new Mock<ILogger<FileChangeMonitorService>>().Object,
			this._appNotifDispatcher,
			this._fileRegistrar,
			delayedCoord.Object,
			this._stringProvider,
			this._filePathServiceMock.Object,
			TestTagUsageCountUpdater.Create());

		this._tracker.OnRenamed(pathA, pathB);
		await this._tracker.ProcessPendingChangesAsync();
		var itemAtoB = this._tracker.UnprocessedChanges.Single();

		// A -> B の反映を開始し、DB更新の前に一時停止させる
		var applyTask = service.ApplyChangesAsync([itemAtoB], false);
		await pausedBeforeDbCommit.Task.WaitAsync(TestTimeouts.Wait);

		// 反映完了前に実体が B -> A へ戻り、Reconcile で UnprocessedChanges が空へ相殺される
		TestFiles.Move(pathB, pathA);
		this._tracker.OnRenamed(pathB, pathA);
		await this._tracker.ProcessPendingChangesAsync();
		this._tracker.UnprocessedChanges.ShouldBeEmpty();

		// 遅延していた A -> B の DB 更新が完了すると、自動で再評価がスケジュールされ B -> A が再検出される
		resumeDbCommit.SetResult();
		await applyTask;

		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (this._tracker.UnprocessedChanges.Count == 0 && DateTime.UtcNow < deadline) {
			await Task.Delay(25);
		}

		this._tracker.UnprocessedChanges.Count.ShouldBe(1);
		var redetected = this._tracker.UnprocessedChanges[0];
		redetected.MediaItemId.ShouldBe(1L);
		redetected.ChangeType.ShouldBe(FileChangeType.Moved);
		redetected.OldPath.ShouldBe(pathB);
		redetected.NewPath.ShouldBe(pathA);
	}

	/// <summary>
	/// 上書き移動の連鎖（B 削除 -&gt; A -&gt; B -&gt; C）を検知してそのまま DB へ一括反映しても、
	/// UNIQUE 制約エラーなく正しく更新・削除されることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_OverwriteMoveChain_AppliesCleanlyWithoutUniqueConstraintError() {
		var pathA = Path.Combine(this._tempRoot, "ApplyChainOverA.jpg");
		var pathB = Path.Combine(this._tempRoot, "ApplyChainOverB.jpg");
		var pathC = Path.Combine(this._tempRoot, "ApplyChainOverC.jpg");
		File.WriteAllText(pathC, "chain-a-bytes");

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = pathA,
					DirectoryPath = this._tempRoot,
					PreHash = FileHashUtility.ComputeFileHash(pathC),
					FileSize = new FileInfo(pathC).Length,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = pathB,
					DirectoryPath = this._tempRoot,
					PreHash = "chain-b-hash",
					FileSize = 123,
					Description = string.Empty,
					IsUnderFolderGroup = false,
				});
			await db.SaveChangesAsync();
		}

		this._tracker.OnDeleted(pathB);
		this._tracker.OnRenamed(pathA, pathB);
		this._tracker.OnRenamed(pathB, pathC);
		await this._tracker.ProcessPendingChangesAsync();

		this._tracker.UnprocessedChanges.Count.ShouldBe(2);
		await this._sut.ApplyChangesAsync(this._tracker.UnprocessedChanges.ToArray(), false);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.FindAsync(1L))!.FilePath.ShouldBe(pathC);
			(await db.MediaItems.FindAsync(2L)).ShouldBeNull();
		}
	}

	[Fact]
	public void Dispose_DoesNotThrow() {
		Should.NotThrow(() => this._sut.Dispose());
	}

	/// <summary>
	/// 移動先がほかのアイテムとして登録されている変更（検出したあとにスキャンで登録された場合など）と、そこへの玉突きだけを残して、ほかの変更は反映することを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_WhenSomeDestinationsAreRegistered_AppliesOthers() {
		string Resolve(string name) {
			return Path.Combine(this._tempRoot, name);
		}
		MediaItem CreateItem(long id, string name) {
			return new MediaItem { MediaItemId = id, MediaType = MediaType.Image, FilePath = Resolve(name), DirectoryPath = this._tempRoot, Description = string.Empty, IsUnderFolderGroup = false };
		}
		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.AddRange(CreateItem(1, "a.jpg"), CreateItem(2, "registered.jpg"), CreateItem(3, "c.jpg"), CreateItem(4, "d.jpg"));
			await db.SaveChangesAsync();
		}
		var conflicted = new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Moved, OldPath = Resolve("a.jpg"), NewPath = Resolve("registered.jpg") };
		var blocked = new FileChangeItem { MediaItemId = 3, ChangeType = FileChangeType.Renamed, OldPath = Resolve("c.jpg"), NewPath = Resolve("a.jpg") };
		var applicable = new FileChangeItem { MediaItemId = 4, ChangeType = FileChangeType.Renamed, OldPath = Resolve("d.jpg"), NewPath = Resolve("e.jpg") };
		foreach (var item in new[] { conflicted, blocked, applicable }) {
			this._tracker.UnprocessedChanges.Add(item);
		}
		var notifications = new List<AppNotification>();
		using var subscription = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		(await this._sut.ApplyChangesAsync([conflicted, blocked, applicable], false)).ShouldBeTrue();

		this._tracker.UnprocessedChanges.ShouldBe([conflicted, blocked]);
		notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Error);
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.OrderBy(x => x.MediaItemId).Select(x => x.FilePath).ToListAsync())
				.ShouldBe([Resolve("a.jpg"), Resolve("registered.jpg"), Resolve("c.jpg"), Resolve("e.jpg")]);
		}
	}

	/// <summary>
	/// 検出した移動・名前変更・削除を反映すると、開いている一覧で検索し直すボタンの付いた通知が、自動では閉じない形で 1 件出ることを検証します（#589）。
	/// </summary>
	/// <param name="changeType">変更の種類</param>
	[Theory]
	[InlineData(FileChangeType.Moved)]
	[InlineData(FileChangeType.Renamed)]
	[InlineData(FileChangeType.Deleted)]
	public async Task ApplyDetectedChangesAsync_WhenLibraryChanged_NotifiesWithSearchAgain(FileChangeType changeType) {
		var item = await this.AddRegisteredChangeAsync(changeType);
		var notifications = new List<AppNotification>();
		using var subscription = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		await this._sut.ApplyDetectedChangesAsync([item]);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		var notification = notifications.ShouldHaveSingleItem();
		notification.Action.ShouldBe(NotificationAction.SearchAgain);
		notification.Message.ShouldBe("FileChangeMonitor_AppliedSearchAgain_Message");
		notification.Severity.ShouldBe(NotificationSeverity.Informational);
		notification.AutoCloseMilliseconds.ShouldBe(0);
	}

	/// <summary>
	/// 追加されたファイルだけを反映したときと、DB に残っていないアイテムの削除を反映したときは、登録済みのアイテムが変わらないため、検索し直す通知を出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyDetectedChangesAsync_WhenLibraryNotChanged_DoesNotNotify() {
		var added = new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = "new.jpg" };
		var alreadyRemoved = new FileChangeItem { MediaItemId = 999, ChangeType = FileChangeType.Deleted, OldPath = "removed.jpg" };
		this._tracker.UnprocessedChanges.Add(added);
		this._tracker.UnprocessedChanges.Add(alreadyRemoved);
		var notifications = new List<AppNotification>();
		using var subscription = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		await this._sut.ApplyDetectedChangesAsync([added, alreadyRemoved]);
		await this.WaitForRegisteredCountAsync(1);

		this._tracker.UnprocessedChanges.ShouldBeEmpty();
		notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 移動先がほかのアイテムとして登録されていて 1 件も反映できなかったときは、エラーだけを通知することを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyDetectedChangesAsync_WhenNothingCouldBeApplied_NotifiesOnlyError() {
		var item = await this.AddRegisteredChangeAsync(FileChangeType.Moved);
		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(TestMediaItems.Create(101, item.NewPath));
			await db.SaveChangesAsync();
		}
		var notifications = new List<AppNotification>();
		using var subscription = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		await this._sut.ApplyDetectedChangesAsync([item]);

		this._tracker.UnprocessedChanges.ShouldBe([item]);
		var notification = notifications.ShouldHaveSingleItem();
		notification.Severity.ShouldBe(NotificationSeverity.Error);
		notification.Action.ShouldBe(NotificationAction.None);
	}

	/// <summary>
	/// アプリの中での移動・名前変更（<see cref="FileChangeMonitorService.ApplyChangesAsync"/>）では、自動で検索し直すため、検索し直す通知を出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyChangesAsync_DoesNotNotifySearchAgain() {
		var item = await this.AddRegisteredChangeAsync(FileChangeType.Moved);
		var notifications = new List<AppNotification>();
		using var subscription = this._appNotifDispatcher.Notify.Subscribe(notifications.Add);

		(await this._sut.ApplyChangesAsync([item], false, isAtomic: true)).ShouldBeTrue();

		notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// <see cref="FileChangeMonitorService.StartMonitoring"/> を呼ぶ前は監視を始めず、呼んだあとに登録済みフォルダーの変更を検知すること、
	/// および複数回呼んでも重複せず動作することを検証します。
	/// </summary>
	[Fact]
	public async Task StartMonitoring_WatchesExistingFolderOnlyAfterStartAndIsIdempotent() {
		this._tracker.StabilityDelay = TimeSpan.FromMilliseconds(100);
		this._config.FolderManagerConfig.Folders.Add(new FolderModel {
			FolderPath = this._tempRoot,
			IsGroupingRoot = false
		});

		var beforeStartFile = Path.Combine(this._tempRoot, "before_start.jpg");
		File.WriteAllText(beforeStartFile, "before-start");

		// 複数回呼んでも 1 回だけ開始される
		this._sut.StartMonitoring();
		this._sut.StartMonitoring();

		var afterStartFile = Path.Combine(this._tempRoot, "after_start.jpg");
		File.WriteAllText(afterStartFile, "after-start");

		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		List<FileChangeItem> changes = [];
		while (DateTime.UtcNow < deadline) {
			lock (this._tracker.UnprocessedChanges.SyncRoot) {
				changes = [.. this._tracker.UnprocessedChanges];
			}
			if (changes.Any(x => x.NewPath == afterStartFile)) {
				break;
			}
			await Task.Delay(50);
		}

		changes.ShouldContain(x => x.ChangeType == FileChangeType.Added && x.NewPath == afterStartFile);
		changes.ShouldNotContain(x => x.NewPath == beforeStartFile);
	}

	/// <summary>
	/// クラウドのみだったファイルがダウンロードされたことを検知すると、確認を求めずに DB へ保存し、一覧へ知らせることを検証します。
	/// </summary>
	[Fact]
	public async Task CloudOnlyChanged_UpdatesDatabaseAndNotifies() {
		const long id = 9_200_001;
		var path = Path.Combine(this._tempRoot, "downloaded.jpg");
		File.WriteAllText(path, "downloaded");
		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(TestMediaItems.Create(id, path, configure: x => x.IsCloudOnly = true));
			await db.SaveChangesAsync();
		}
		var notified = new TaskCompletionSource<IReadOnlyDictionary<long, bool>>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = FileNotifications.CloudOnlyStatesChanged.Where(x => x.ContainsKey(id)).Subscribe(x => notified.TrySetResult(x));

		this._tracker.OnChanged(path);
		await this._tracker.ProcessPendingChangesAsync();

		(await notified.Task.WaitAsync(TestTimeouts.Wait)).ShouldBe(new Dictionary<long, bool> { [id] = false });
		await using (var db = new MediaDeckDbContext(this._options)) {
			(await db.MediaItems.SingleAsync()).IsCloudOnly.ShouldBeFalse();
		}
		this._tracker.UnprocessedChanges.ShouldBeEmpty();
	}

	/// <summary>
	/// 登録済みのアイテムを 1 件加え、そのアイテムの変更を未処理の変更に加えます。
	/// </summary>
	/// <param name="changeType">変更の種類</param>
	/// <returns>加えた変更</returns>
	private async Task<FileChangeItem> AddRegisteredChangeAsync(FileChangeType changeType) {
		var oldPath = Path.Combine(this._tempRoot, "before.jpg");
		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(TestMediaItems.Create(100, oldPath));
			await db.SaveChangesAsync();
		}
		var item = new FileChangeItem { MediaItemId = 100, ChangeType = changeType, OldPath = oldPath, NewPath = Path.Combine(this._tempRoot, "after.jpg") };
		this._tracker.UnprocessedChanges.Add(item);
		return item;
	}
}