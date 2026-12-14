using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.DuplicateFileDetector;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.DuplicateFileDetector;

/// <summary>
/// <see cref="DuplicateFileDetectorService"/> のユニットテスト。
/// </summary>
public sealed class DuplicateFileDetectorServiceTests : IDisposable {
	private readonly List<SqliteTestDbFactory> _dbFactories = [];

	/// <summary>
	/// テストで使用したデータベースファクトリを解放します。
	/// </summary>
	public void Dispose() {
		foreach (var factory in this._dbFactories) {
			factory.Dispose();
		}
	}

	/// <summary>
	/// テスト用の SQLite インメモリデータベースファクトリを生成します。
	/// </summary>
	/// <returns>テスト用データベースファクトリ</returns>
	private SqliteTestDbFactory CreateSqliteDbFactory() {
		var factory = new SqliteTestDbFactory();
		this._dbFactories.Add(factory);
		return factory;
	}

	/// <summary>
	/// 「類似」で、知覚ハッシュの違いがしきい値以下の画像がまとまり、計算した知覚ハッシュが保存され、
	/// 計算済みで更新されていない画像は計算し直さないことを検証します。
	/// </summary>
	[Fact]
	public async Task DetectAsync_Similar_GroupsCloseHashesAndSavesThem() {
		var dbFactory = this.CreateSqliteDbFactory();
		var modified = new DateTime(2024, 1, 1);
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "a.jpg", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false, ModifiedTime = modified });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "b.jpg", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false, ModifiedTime = modified });
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Image, IsExists = true, FilePath = "c.jpg", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false, ModifiedTime = modified });
			// 計算済み（ファイル更新より後）なので計算し直さない
			db.MediaItems.Add(new MediaItem { MediaItemId = 4, MediaType = MediaType.Image, IsExists = true, FilePath = "d.jpg", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false, ModifiedTime = modified, PerceptualHash = 0b0011, PerceptualHashUpdatedTime = modified.AddDays(1) });
			// 動画は対象外
			db.MediaItems.Add(new MediaItem { MediaItemId = 5, MediaType = MediaType.Video, IsExists = true, FilePath = "e.mp4", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false, ModifiedTime = modified });
			await db.SaveChangesAsync();
		}
		var calculator = new Mock<IPerceptualHashCalculator>();
		calculator.Setup(x => x.Calculate("a.jpg")).Returns(0b0000);
		calculator.Setup(x => x.Calculate("b.jpg")).Returns(0b0001);
		calculator.Setup(x => x.Calculate("c.jpg")).Returns(-1L);

		var service = new DuplicateFileDetectorService(dbFactory, perceptualHashCalculator: calculator.Object);
		await service.DetectAsync(DuplicateDetectionMode.Similar, similarityThreshold: 2);

		service.HasError.Value.ShouldBeFalse();
		var group = service.DuplicateGroups.ShouldHaveSingleItem();
		group.Files.Select(x => x.MediaItemId).ShouldBe([1L, 2L, 4L], ignoreOrder: true);
		service.HashTargetCount.Value.ShouldBe(3);
		service.HashedCount.Value.ShouldBe(3);
		calculator.Verify(x => x.Calculate("d.jpg"), Times.Never);
		calculator.Verify(x => x.Calculate("e.mp4"), Times.Never);

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 2)).PerceptualHash.ShouldBe(0b0001);
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 3)).PerceptualHashUpdatedTime.ShouldNotBeNull();
		}

		// 2 回目は保存済みの値を使い、計算し直さない
		await service.DetectAsync(DuplicateDetectionMode.Similar, similarityThreshold: 2);
		service.HashTargetCount.Value.ShouldBe(0);
		calculator.Verify(x => x.Calculate("a.jpg"), Times.Once);
		service.DuplicateGroups.ShouldHaveSingleItem();
	}

	/// <summary>
	/// FullHashを使用して重複ファイルが正しく検出されることを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WithFullHash_ShouldFindDuplicates() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "a.jpg", FullHash = "hash1", FileSize = 500, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "b.jpg", FullHash = "hash1", FileSize = 500, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Image, IsExists = true, FilePath = "c.jpg", FullHash = "hash2", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: true);

		service.DuplicateGroups.Count.ShouldBe(1);
		service.DuplicateGroups[0].Hash.ShouldBe("hash1");
		service.DuplicateGroups[0].Files.Count.ShouldBe(2);
		service.DuplicateGroups[0].Files.ShouldContain(x => x.MediaItemId == 1);
		service.DuplicateGroups[0].Files.ShouldContain(x => x.MediaItemId == 2);

		service.DuplicateGroupCount.Value.ShouldBe(1);
		service.DuplicateFileCount.Value.ShouldBe(2);
		service.ReclaimableSize.Value.ShouldBe(500);
		service.IsCompleted.Value.ShouldBeTrue();
		service.IsDetecting.Value.ShouldBeFalse();
	}

	/// <summary>
	/// PreHashを使用して重複ファイルが正しく検出されることを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WithPreHash_ShouldFindDuplicates() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "a.jpg", PreHash = "pre1", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "b.jpg", PreHash = "pre1", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Image, IsExists = true, FilePath = "c.jpg", PreHash = "pre2", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: false);

		service.DuplicateGroups.Count.ShouldBe(1);
		service.DuplicateGroups[0].Hash.ShouldBe("pre1");
		service.DuplicateGroupCount.Value.ShouldBe(1);
		service.DuplicateFileCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// 重複グループとグループ内のファイルが正しくソートされることを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_ShouldSortGroupsAndFiles() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			// グループB
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "z.jpg", FullHash = "hashB", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "y.jpg", FullHash = "hashB", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			// グループA
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Image, IsExists = true, FilePath = "b.jpg", FullHash = "hashA", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 4, MediaType = MediaType.Image, IsExists = true, FilePath = "a.jpg", FullHash = "hashA", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: true);

		service.DuplicateGroups.Count.ShouldBe(2);

		// グループは代表ファイル名（グループ内の最初のファイルパス）でソートされる
		// グループAの代表: "a.jpg" (ファイルソート後)
		// グループBの代表: "y.jpg" (ファイルソート後)
		// したがって、グループAが先に来るはず

		service.DuplicateGroups[0].Hash.ShouldBe("hashA");
		service.DuplicateGroups[0].Files[0].FilePath.ShouldBe("a.jpg");
		service.DuplicateGroups[0].Files[1].FilePath.ShouldBe("b.jpg");

		service.DuplicateGroups[1].Hash.ShouldBe("hashB");
		service.DuplicateGroups[1].Files[0].FilePath.ShouldBe("y.jpg");
		service.DuplicateGroups[1].Files[1].FilePath.ShouldBe("z.jpg");
	}

	/// <summary>
	/// 再実行時に前回の結果がクリアされることを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_ShouldClearPreviousResults() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "a.jpg", FullHash = "hash1", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "b.jpg", FullHash = "hash1", DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: true);
		service.DuplicateGroups.Count.ShouldBe(1);

		// データベースを更新して重複を解消
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var item2 = await db.MediaItems.FindAsync(2L);
			item2!.FullHash = "hash2";
			await db.SaveChangesAsync();
		}

		await service.DetectDuplicatesAsync(useFullHash: true);
		service.DuplicateGroups.Count.ShouldBe(0);
		service.DuplicateGroupCount.Value.ShouldBe(0);
		service.DuplicateFileCount.Value.ShouldBe(0);
	}
	/// <summary>
	/// PreHash（先頭 1MB）が同じでもサイズが違うファイルや、存在しないファイルは重複として扱わないことを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WithPreHash_IgnoresDifferentSizeAndMissingFiles() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Video, IsExists = true, FilePath = "a.mp4", PreHash = "pre1", FileSize = 2_000_000, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Video, IsExists = true, FilePath = "b.mp4", PreHash = "pre1", FileSize = 3_000_000, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Video, IsExists = false, FilePath = "c.mp4", PreHash = "pre1", FileSize = 2_000_000, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: false);

		service.DuplicateGroups.ShouldBeEmpty();
		service.IsCompleted.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 検出に失敗した場合は例外を外に出さず、完了ではなくエラーとして扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WhenDatabaseFails_SetsHasErrorInsteadOfCompleted() {
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("DB error"));
		var service = new DuplicateFileDetectorService(dbFactory.Object);

		await service.DetectDuplicatesAsync(useFullHash: true);

		service.HasError.Value.ShouldBeTrue();
		service.IsCompleted.Value.ShouldBeFalse();
		service.IsDetecting.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ファイルを外すと、3 件以上のグループは残りのファイルで差し替えられ、1 件になったグループは一覧から外れて集計も更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task RemoveFiles_ShrinksOrDropsGroupsAndUpdatesSummary() {
		var dbFactory = this.CreateSqliteDbFactory();

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, IsExists = true, FilePath = "a1.jpg", FullHash = "hashA", FileSize = 100, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 2, MediaType = MediaType.Image, IsExists = true, FilePath = "a2.jpg", FullHash = "hashA", FileSize = 100, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 3, MediaType = MediaType.Image, IsExists = true, FilePath = "a3.jpg", FullHash = "hashA", FileSize = 100, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 4, MediaType = MediaType.Image, IsExists = true, FilePath = "b1.jpg", FullHash = "hashB", FileSize = 50, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			db.MediaItems.Add(new MediaItem { MediaItemId = 5, MediaType = MediaType.Image, IsExists = true, FilePath = "b2.jpg", FullHash = "hashB", FileSize = 50, DirectoryPath = "dir", Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}

		var service = new DuplicateFileDetectorService(dbFactory);
		await service.DetectDuplicatesAsync(useFullHash: true);
		service.DuplicateGroups.Count.ShouldBe(2);

		service.RemoveFiles([2, 5]);

		var group = service.DuplicateGroups.ShouldHaveSingleItem();
		group.Hash.ShouldBe("hashA");
		group.Files.Select(x => x.MediaItemId).ShouldBe([1L, 3L]);
		service.DuplicateGroupCount.Value.ShouldBe(1);
		service.DuplicateFileCount.Value.ShouldBe(2);
		service.ReclaimableSize.Value.ShouldBe(100);
	}
}