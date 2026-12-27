using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.BackgroundWorkers;
using MediaDeck.Core.Services.FileStatusUpdater;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileStatusUpdater;

/// <summary>
/// <see cref="FileStatusUpdaterService"/> のユニットテスト。
/// 責務: データベース上のメディアアイテム情報を物理ファイルの状態（存在有無、ファイルサイズ、更新日時など）と同期させ、
/// 変更が検知された場合はハッシュ値（PreHash/FullHash）の再計算をキューに登録すること。
/// </summary>
public sealed class FileStatusUpdaterServiceTests : IDisposable {
	private SqliteConnection? _connection;

	private IDbContextFactory<MediaDeckDbContext> CreateInMemoryDbFactory() {
		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();

		var options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.Options;

		using (var context = new MediaDeckDbContext(options)) {
			context.Database.EnsureCreated();
		}

		var factoryMock = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		factoryMock.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(() => new MediaDeckDbContext(options));

		return factoryMock.Object;
	}

	public void Dispose() {
		this._connection?.Dispose();
	}

	/// <summary>
	/// テスト用のデータベース書き込み直列化サービスのモックを生成します。
	/// </summary>
	/// <returns>即時実行するモックオブジェクト</returns>
	private static Mock<IDatabaseWriteCoordinator> CreateDatabaseWriteCoordinatorMock() {
		var databaseWriteCoordinatorMock = new Mock<IDatabaseWriteCoordinator>();
		databaseWriteCoordinatorMock
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>((operation, ct) => operation(ct));

		return databaseWriteCoordinatorMock;
	}

	/// <summary>
	/// テスト用のデータベース書き込み直列化サービスを生成します。
	/// </summary>
	/// <returns>即時実行するモックサービス</returns>
	private static IDatabaseWriteCoordinator CreateDatabaseWriteCoordinator() {
		return CreateDatabaseWriteCoordinatorMock().Object;
	}

	[Fact]
	public async Task UpdateFileInfo_FileNotModified_ShouldNotQueueHashUpdate() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var now = DateTime.Now;
		var filePath = "C:\\test\\test.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = now,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 1000,
			creationTime: now,
			modifiedTime: now,
			lastAccessTime: now
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);
		hashUpdaterMock.Verify(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()), Times.Once);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(1L);
			item!.FileSize.ShouldBe(1000);
			item.IsExists.ShouldBeTrue();
		}
	}

	[Fact]
	public async Task UpdateFileInfo_FileModified_ShouldQueueHashUpdateAndUpdateDb() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var oldTime = DateTime.Now.AddDays(-1);
		var newTime = DateTime.Now;
		var filePath = "C:\\test\\modified.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 2,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = oldTime,
				ModifiedTime = oldTime,
				LastAccessTime = oldTime,
				PreHashUpdatedTime = oldTime,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 2000,
			creationTime: oldTime,
			modifiedTime: newTime,
			lastAccessTime: newTime
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(2L), Times.Once);
		hashUpdaterMock.Verify(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()), Times.Once);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(2L);
			item!.FileSize.ShouldBe(2000);
			item.ModifiedTime.ShouldBe(newTime);
			item.IsExists.ShouldBeTrue();
		}
	}

	[Fact]
	public async Task UpdateFileInfo_FileDeleted_ShouldUpdateIsExistsToFalse() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var now = DateTime.Now;
		var filePath = "C:\\test\\deleted.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 3,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = now,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: false,
			fileSize: 0,
			creationTime: default,
			modifiedTime: default,
			lastAccessTime: default
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);
		hashUpdaterMock.Verify(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()), Times.Once);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(3L);
			item!.IsExists.ShouldBeFalse();
		}
	}

	/// <summary>
	/// 属性未変更かつPreHashUpdatedTimeがnullのFolderGroupに対してDB更新もハッシュ更新も行われないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_FolderGroupUnchangedWithNullPreHash_ShouldNotUpdateDbOrQueueHash() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();
		var databaseWriteCoordinatorMock = CreateDatabaseWriteCoordinatorMock();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var folderPath = "C:\\test\\group";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 4,
				MediaType = MediaType.FolderGroup,
				FilePath = folderPath,
				IsExists = true,
				FileSize = 0,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = null,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(folderPath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 0,
			creationTime: now,
			modifiedTime: now,
			lastAccessTime: now
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.FolderGroup)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, databaseWriteCoordinatorMock.Object);

		// Act
		await service.UpdateFileInfo();

		// Assert
		databaseWriteCoordinatorMock.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Never);
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);
	}

	/// <summary>
	/// 属性未変更かつPreHashUpdatedTimeがnullの画像アイテムに対してDB更新を行わずハッシュ更新のみキューへ追加することを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_PreHashNullWithUnchangedAttributes_ShouldQueueHashWithoutDbUpdate() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();
		var databaseWriteCoordinatorMock = CreateDatabaseWriteCoordinatorMock();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var filePath = "C:\\test\\no_prehash.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 5,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = null,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 1000,
			creationTime: now,
			modifiedTime: now,
			lastAccessTime: now
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, databaseWriteCoordinatorMock.Object);

		// Act
		await service.UpdateFileInfo();

		// Assert
		databaseWriteCoordinatorMock.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Never);
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(5L), Times.Once);
	}

	/// <summary>
	/// LastAccessTimeのみが変化した場合にDBのみ更新し、ハッシュ更新を行わないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_LastAccessTimeOnlyChanged_ShouldUpdateDbWithoutHashUpdate() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var newLastAccessTime = now.AddHours(2);
		var filePath = "C:\\test\\accessed.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 6,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = now,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 1000,
			creationTime: now,
			modifiedTime: now,
			lastAccessTime: newLastAccessTime
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(6L);
			item!.LastAccessTime.ShouldBe(newLastAccessTime);
		}
	}

	/// <summary>
	/// スキャン中に別処理でリネームされたアイテムについて、旧パスの非存在検知で誤ってIsExists=falseへ上書きされないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_FileRenamedDuringScan_ShouldNotOverwriteRenamedItemToMissing() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var oldPath = "C:\\test\\old_name.jpg";
		var newPath = "C:\\test\\new_name.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 7,
				MediaType = MediaType.Image,
				FilePath = oldPath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = now,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(oldPath)).Returns(() => {
			using var concurrentDb = dbFactory.CreateDbContextAsync().GetAwaiter().GetResult();
			var target = concurrentDb.MediaItems.Find(7L);
			target!.FilePath = newPath;
			concurrentDb.SaveChanges();

			return new MediaItemPathStatus(
				exists: false,
				fileSize: 0,
				creationTime: default,
				modifiedTime: default,
				lastAccessTime: default
			);
		});
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(7L);
			item!.FilePath.ShouldBe(newPath);
			item.IsExists.ShouldBeTrue();
		}
	}

	/// <summary>
	/// スキャン中に別処理でリネーム・更新されたアイテムについて、旧パスの情報でメタデータが誤上書きされないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_FileRenamedDuringScan_ShouldNotOverwriteRenamedItemMetadata() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var oldTime = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Local);
		var newTime = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var oldPath = "C:\\test\\old_meta.jpg";
		var newPath = "C:\\test\\new_meta.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 8,
				MediaType = MediaType.Image,
				FilePath = oldPath,
				IsExists = true,
				FileSize = 1000,
				CreationTime = oldTime,
				ModifiedTime = oldTime,
				LastAccessTime = oldTime,
				PreHashUpdatedTime = oldTime,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(oldPath)).Returns(() => {
			using var concurrentDb = dbFactory.CreateDbContextAsync().GetAwaiter().GetResult();
			var target = concurrentDb.MediaItems.Find(8L);
			target!.FilePath = newPath;
			target.FileSize = 9999;
			concurrentDb.SaveChanges();

			return new MediaItemPathStatus(
				exists: true,
				fileSize: 2000,
				creationTime: oldTime,
				modifiedTime: newTime,
				lastAccessTime: newTime
			);
		});
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = await db.MediaItems.FindAsync(8L);
			item!.FilePath.ShouldBe(newPath);
			item.FileSize.ShouldBe(9999);
		}
	}

	/// <summary>
	/// 複数の削除ファイルとリネーム済みファイルが混在する場合、パス未変更の削除アイテムのみがチャンク内で一括更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_MultipleFilesDeletedWithConcurrentRename_ShouldBulkUpdateOnlyUnchangedMissingItems() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();
		var databaseWriteCoordinatorMock = CreateDatabaseWriteCoordinatorMock();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var deletedPath1 = "C:\\test\\missing1.jpg";
		var deletedPath2 = "C:\\test\\missing2.jpg";
		var renamedOldPath = "C:\\test\\renamed_old.jpg";
		var renamedNewPath = "C:\\test\\renamed_new.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 10,
					MediaType = MediaType.Image,
					FilePath = deletedPath1,
					IsExists = true,
					FileSize = 1000,
					CreationTime = now,
					ModifiedTime = now,
					LastAccessTime = now,
					PreHashUpdatedTime = now,
					DirectoryPath = "C:\\test",
					Description = "",
					IsUnderFolderGroup = false
				},
				new MediaItem {
					MediaItemId = 11,
					MediaType = MediaType.Image,
					FilePath = deletedPath2,
					IsExists = true,
					FileSize = 1000,
					CreationTime = now,
					ModifiedTime = now,
					LastAccessTime = now,
					PreHashUpdatedTime = now,
					DirectoryPath = "C:\\test",
					Description = "",
					IsUnderFolderGroup = false
				},
				new MediaItem {
					MediaItemId = 12,
					MediaType = MediaType.Image,
					FilePath = renamedOldPath,
					IsExists = true,
					FileSize = 1000,
					CreationTime = now,
					ModifiedTime = now,
					LastAccessTime = now,
					PreHashUpdatedTime = now,
					DirectoryPath = "C:\\test",
					Description = "",
					IsUnderFolderGroup = false
				});
			await db.SaveChangesAsync();
		}

		var missingStatus = new MediaItemPathStatus(
			exists: false,
			fileSize: 0,
			creationTime: default,
			modifiedTime: default,
			lastAccessTime: default
		);
		providerMock.Setup(x => x.GetPathStatus(deletedPath1)).Returns(missingStatus);
		providerMock.Setup(x => x.GetPathStatus(deletedPath2)).Returns(missingStatus);
		providerMock.Setup(x => x.GetPathStatus(renamedOldPath)).Returns(() => {
			using var concurrentDb = dbFactory.CreateDbContextAsync().GetAwaiter().GetResult();
			var target = concurrentDb.MediaItems.Find(12L);
			target!.FilePath = renamedNewPath;
			concurrentDb.SaveChanges();

			return missingStatus;
		});
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, databaseWriteCoordinatorMock.Object);

		// Act
		await service.UpdateFileInfo();

		// Assert
		databaseWriteCoordinatorMock.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Once);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item10 = await db.MediaItems.FindAsync(10L);
			var item11 = await db.MediaItems.FindAsync(11L);
			var item12 = await db.MediaItems.FindAsync(12L);

			item10!.IsExists.ShouldBeFalse();
			item11!.IsExists.ShouldBeFalse();
			item12!.IsExists.ShouldBeTrue();
			item12.FilePath.ShouldBe(renamedNewPath);
		}
	}

	/// <summary>
	/// 非存在だったファイルが再出現した場合、ハッシュ更新キューへ投入される前にDBのIsExists=trueが反映済みであることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_MissingFileReappears_ShouldUpdateDbBeforeEnqueuingHashUpdate() {
		// Arrange
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var now = new DateTime(2026, 11, 21, 10, 0, 0, DateTimeKind.Local);
		var filePath = "C:\\test\\reappeared.jpg";

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 13,
				MediaType = MediaType.Image,
				FilePath = filePath,
				IsExists = false,
				FileSize = 1000,
				CreationTime = now,
				ModifiedTime = now,
				LastAccessTime = now,
				PreHashUpdatedTime = null,
				DirectoryPath = "C:\\test",
				Description = "",
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(
			exists: true,
			fileSize: 1000,
			creationTime: now,
			modifiedTime: now,
			lastAccessTime: now
		));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var isExistsWhenEnqueued = false;
		hashUpdaterMock
			.Setup(x => x.EnqueueHashUpdate(13L))
			.Callback(() => {
				using var checkDb = dbFactory.CreateDbContextAsync().GetAwaiter().GetResult();
				var item = checkDb.MediaItems.Find(13L);
				isExistsWhenEnqueued = item?.IsExists == true;
			});

		var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		// Act
		await service.UpdateFileInfo();

		// Assert
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(13L), Times.Once);
		isExistsWhenEnqueued.ShouldBeTrue();
	}

	/// <summary>
	/// 条件が満たされるまで待機します。
	/// </summary>
	/// <param name="condition">待機条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition() && DateTime.UtcNow < timeout) {
			await Task.Delay(10);
		}
		condition().ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="FileStatusUpdaterService.Start"/> でバックグラウンドのジョブが実行されることを確認します。
	/// </summary>
	[Fact]
	public async Task Start_RunsUpdateInBackground() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var callCount = 0;
		hashUpdaterMock.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()))
			.Returns(() => {
				Interlocked.Increment(ref callCount);
				return Task.CompletedTask;
			});
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, new Mock<IMediaItemTypeService>().Object, CreateDatabaseWriteCoordinator());

		service.Start();

		await WaitUntilAsync(() => Volatile.Read(ref callCount) == 1 && service.IsIdle);
	}

	/// <summary>
	/// 実行中に何度開始しても、実行待ちのジョブは 1 件にまとまることを確認します。
	/// </summary>
	[Fact]
	public async Task Start_WhileRunning_CoalescesPendingRuns() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var firstRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var callCount = 0;
		hashUpdaterMock.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()))
			.Returns(() => {
				if (Interlocked.Increment(ref callCount) == 1) {
					firstRunning.TrySetResult();
					return release.Task;
				}
				return Task.CompletedTask;
			});
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, new Mock<IMediaItemTypeService>().Object, CreateDatabaseWriteCoordinator());

		service.Start();
		await firstRunning.Task.WaitAsync(TestTimeouts.Wait);
		service.Start();
		service.Start();
		service.Start();
		service.OutstandingCount.ShouldBe(2);

		release.SetResult();
		await WaitUntilAsync(() => service.IsIdle);

		Volatile.Read(ref callCount).ShouldBe(2);
	}

	/// <summary>
	/// <see cref="FileStatusUpdaterService.Restart"/> で実行中のジョブがキャンセルされ、改めて実行されることを確認します。
	/// </summary>
	[Fact]
	public async Task Restart_CancelsRunningJobAndRunsAgain() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var firstRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var firstCancelled = false;
		var callCount = 0;
		hashUpdaterMock.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()))
			.Returns(async (CancellationToken ct) => {
				if (Interlocked.Increment(ref callCount) == 1) {
					firstRunning.TrySetResult();
					try {
						await Task.Delay(Timeout.Infinite, ct);
					} catch (OperationCanceledException) {
						firstCancelled = true;
						throw;
					}
				}
			});
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, new Mock<IMediaItemTypeService>().Object, CreateDatabaseWriteCoordinator());

		service.Start();
		await firstRunning.Task.WaitAsync(TestTimeouts.Wait);

		service.Restart();

		await WaitUntilAsync(() => Volatile.Read(ref callCount) == 2 && service.IsIdle);
		firstCancelled.ShouldBeTrue();
		service.TargetCount.Value.ShouldBe(0);
		service.CompletedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// <see cref="FileStatusUpdaterService.Cancel"/> で件数表示が 0 に戻ることを確認します。
	/// </summary>
	[Fact]
	public void Cancel_ResetsCounts() {
		var dbFactory = this.CreateInMemoryDbFactory();
		using var service = new FileStatusUpdaterService(dbFactory, new Mock<IFileHashUpdaterService>().Object, new Mock<IMediaItemTypeService>().Object, CreateDatabaseWriteCoordinator());
		service.TargetCount.Value = 5;
		service.CompletedCount.Value = 2;

		service.Cancel();

		service.TargetCount.Value.ShouldBe(0);
		service.CompletedCount.Value.ShouldBe(0);
		service.IsIdle.ShouldBeTrue();
	}

	/// <summary>
	/// 高優先度の処理が動いている間はファイル状態更新が進まず、終わると再開することを確認します。
	/// </summary>
	[Fact]
	public async Task Start_WhileHighPriorityBusy_WaitsUntilIdle() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var callCount = 0;
		hashUpdaterMock.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>()))
			.Returns(() => {
				Interlocked.Increment(ref callCount);
				return Task.CompletedTask;
			});
		using var gate = new BackgroundWorkPriorityGate();
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, new Mock<IMediaItemTypeService>().Object, CreateDatabaseWriteCoordinator(), priorityGate: gate);
		gate.EnterHighPriority();

		service.Start();
		await Task.Delay(200);
		Volatile.Read(ref callCount).ShouldBe(0);
		service.IsIdle.ShouldBeFalse();

		gate.ExitHighPriority();

		await WaitUntilAsync(() => Volatile.Read(ref callCount) == 1 && service.IsIdle);
	}

	/// <summary>
	/// 状態を読めないファイルがあっても、そのファイルの記録は変えずに、残りのファイルの確認を続けることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_GetPathStatusThrows_SkipsItemAndContinues() {
		var dbFactory = this.CreateInMemoryDbFactory();
		await AddImageAsync(dbFactory, 1, "broken.jpg");
		await AddImageAsync(dbFactory, 2, "deleted.jpg");
		var providerMock = new Mock<IMediaItemTypeProvider>();
		providerMock.Setup(x => x.GetPathStatus("broken.jpg")).Throws(new IOException("broken timestamp"));
		providerMock.Setup(x => x.GetPathStatus("deleted.jpg")).Returns(new MediaItemPathStatus(false, 0, default, default, default));
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);
		using var service = new FileStatusUpdaterService(dbFactory, new Mock<IFileHashUpdaterService>().Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		await service.UpdateFileInfo();

		service.CompletedCount.Value.ShouldBe(2);
		service.TargetCount.Value.ShouldBe(2);
		await using var db = await dbFactory.CreateDbContextAsync();
		(await db.MediaItems.FindAsync(1L))!.IsExists.ShouldBeTrue();
		(await db.MediaItems.FindAsync(2L))!.IsExists.ShouldBeFalse();
	}

	/// <summary>
	/// 更新が例外で途中で終わったときに、件数が残って「実行中」や「完了」の表示にならないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_Throws_ResetsCounts() {
		var dbFactory = this.CreateInMemoryDbFactory();
		await AddImageAsync(dbFactory, 1, "deleted.jpg");
		var providerMock = new Mock<IMediaItemTypeProvider>();
		providerMock.Setup(x => x.GetPathStatus("deleted.jpg")).Returns(new MediaItemPathStatus(false, 0, default, default, default));
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		hashUpdaterMock.Setup(x => x.CheckAndEnqueueFullHashUpdatesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("db locked"));
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		await Should.ThrowAsync<InvalidOperationException>(() => service.UpdateFileInfo());

		service.TargetCount.Value.ShouldBe(0);
		service.CompletedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 存在するものとして記録された画像を 1 件追加します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリ。</param>
	/// <param name="id">メディアアイテム ID。</param>
	/// <param name="filePath">ファイルパス。</param>
	private static async Task AddImageAsync(IDbContextFactory<MediaDeckDbContext> dbFactory, long id, string filePath) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.MediaItems.Add(new MediaItem {
			MediaItemId = id,
			MediaType = MediaType.Image,
			FilePath = filePath,
			IsExists = true,
			DirectoryPath = string.Empty,
			Description = string.Empty,
			IsUnderFolderGroup = false
		});
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// ReadError 状態のファイルについて、サイズまたは更新日時が変化した場合のみ再解析キューへ投入され、
	/// 変化がない場合やハッシュ更新判定ではスキップされることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_ReadErrorFile_EnqueuesReanalyzeOnlyWhenMetadataChangedAndSkipsHash() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();

		var baseTime = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Local);
		var updatedTime = baseTime.AddMinutes(5);
		var changedPath = Path.Combine(Path.GetTempPath(), $"changed_{Guid.NewGuid():N}.jpg");
		var unchangedPath = Path.Combine(Path.GetTempPath(), $"unchanged_{Guid.NewGuid():N}.jpg");

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 1,
					MediaType = MediaType.Image,
					FilePath = changedPath,
					IsExists = true,
					FileSize = 100,
					CreationTime = baseTime,
					ModifiedTime = baseTime,
					LastAccessTime = baseTime,
					DirectoryPath = Path.GetTempPath(),
					Description = "",
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.ReadError,
					ErrorMessage = "broken"
				},
				new MediaItem {
					MediaItemId = 2,
					MediaType = MediaType.Image,
					FilePath = unchangedPath,
					IsExists = true,
					FileSize = 200,
					CreationTime = baseTime,
					ModifiedTime = baseTime,
					LastAccessTime = baseTime,
					DirectoryPath = Path.GetTempPath(),
					Description = "",
					IsUnderFolderGroup = false,
					HealthStatus = FileHealthStatus.ReadError,
					ErrorMessage = "broken"
				});
			await db.SaveChangesAsync();
		}

		providerMock.Setup(x => x.GetPathStatus(changedPath))
			.Returns(new MediaItemPathStatus(true, 150, baseTime, updatedTime, updatedTime));
		providerMock.Setup(x => x.GetPathStatus(unchangedPath))
			.Returns(new MediaItemPathStatus(true, 200, baseTime, baseTime, baseTime));
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);

		var reanalyzedIds = new List<long>();
		var reanalyzeDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var operatorMock = new Mock<IMediaItemOperator>();
		operatorMock.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		operatorMock.Setup(x => x.ReanalyzeMediaItemAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
			.Returns<long, CancellationToken>((id, _) => {
				lock (reanalyzedIds) {
					reanalyzedIds.Add(id);
				}
				reanalyzeDone.TrySetResult();
				return Task.FromResult<MediaItem?>(null);
			});

		var factoryMock = new Mock<IMediaItemFactory>();
		factoryMock.Setup(x => x.MediaType).Returns(MediaType.Image);
		var registrarTypeServiceMock = new Mock<IMediaItemTypeService>();
		registrarTypeServiceMock.Setup(x => x.CreateMediaItemOperators()).Returns([operatorMock.Object]);
		registrarTypeServiceMock.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(factoryMock.Object);

		using var registrar = new MediaDeck.Core.Models.Files.FileRegistrar(
			TestConfigModelFactory.Create(),
			new Mock<ILogger<MediaDeck.Core.Models.Files.FileRegistrar>>().Object,
			registrarTypeServiceMock.Object);
		using var service = new FileStatusUpdaterService(
			dbFactory,
			hashUpdaterMock.Object,
			mediaTypeServiceMock.Object,
			CreateDatabaseWriteCoordinator(),
			fileRegistrar: registrar);

		await service.UpdateFileInfo();
		await reanalyzeDone.Task.WaitAsync(TestTimeouts.Wait);

		reanalyzedIds.ShouldBe([1L]);
		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);
	}

	/// <summary>
	/// 更新日時の古いファイルに差し替えられた場合でも、計算済みのハッシュを消して計算し直すことを検証します。
	/// 残っていると、内容の違うファイルが重複として検出されます。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_ReplacedWithOlderFile_ClearsHashAndQueuesUpdate() {
		var dbFactory = this.CreateInMemoryDbFactory();
		var hashedTime = DateTime.Now.AddDays(-1);
		var olderTime = hashedTime.AddDays(-30);
		var filePath = "C:\\test\\replaced.jpg";
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				MediaType = MediaType.Image,
				FilePath = filePath,
				DirectoryPath = "C:\\test",
				Description = string.Empty,
				IsExists = true,
				FileSize = 1000,
				ModifiedTime = hashedTime,
				PreHash = "pre",
				PreHashUpdatedTime = hashedTime,
				FullHash = "full",
				FullHashUpdatedTime = hashedTime,
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}
		var hashUpdaterMock = new Mock<IFileHashUpdaterService>();
		var providerMock = new Mock<IMediaItemTypeProvider>();
		providerMock.Setup(x => x.GetPathStatus(filePath)).Returns(new MediaItemPathStatus(true, 1000, olderTime, olderTime, olderTime));
		var mediaTypeServiceMock = new Mock<IMediaItemTypeService>();
		mediaTypeServiceMock.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(providerMock.Object);
		using var service = new FileStatusUpdaterService(dbFactory, hashUpdaterMock.Object, mediaTypeServiceMock.Object, CreateDatabaseWriteCoordinator());

		await service.UpdateFileInfo();

		hashUpdaterMock.Verify(x => x.EnqueueHashUpdate(1), Times.Once);
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item = (await db.MediaItems.FindAsync(1L))!;
			item.PreHashUpdatedTime.ShouldBeNull();
			item.FullHash.ShouldBeNull();
			item.FullHashUpdatedTime.ShouldBeNull();
		}
	}
}