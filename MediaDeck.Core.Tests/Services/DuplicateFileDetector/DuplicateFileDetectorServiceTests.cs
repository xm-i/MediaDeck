using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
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

	/// <summary>
	/// キャンセルトークンで中断された場合は例外を外に出さず、エラー状態や完了状態にせず終了することを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WhenCanceled_DoesNotSetHasErrorOrCompleted() {
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns((CancellationToken ct) => Task.FromCanceled<MediaDeckDbContext>(ct));
		using var service = new DuplicateFileDetectorService(dbFactory.Object);

		await service.DetectDuplicatesAsync(useFullHash: true, cts.Token);

		service.DuplicateGroups.ShouldBeEmpty();
		service.HasError.Value.ShouldBeFalse();
		service.IsCompleted.Value.ShouldBeFalse();
		service.IsDetecting.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 呼び出し元のキャンセルトークンがキャンセルされていない状態で OperationCanceledException が発生した場合はエラーとして扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task DetectDuplicatesAsync_WhenOperationCanceledWithoutToken_SetsHasError() {
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.ThrowsAsync(new OperationCanceledException("Timeout"));
		using var service = new DuplicateFileDetectorService(dbFactory.Object);

		await service.DetectDuplicatesAsync(useFullHash: true, CancellationToken.None);

		service.DuplicateGroups.ShouldBeEmpty();
		service.HasError.Value.ShouldBeTrue();
		service.IsCompleted.Value.ShouldBeFalse();
		service.IsDetecting.Value.ShouldBeFalse();
	}
}