using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="BaseThumbnailPickerModel"/> の単体テスト。
/// </summary>
public sealed class BaseThumbnailPickerModelTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly BaseThumbnailPickerModel _sut;

	/// <summary>
	/// テスト用の一時ディレクトリとインメモリ SQLite を初期化します。
	/// </summary>
	public BaseThumbnailPickerModelTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_PickerModelTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);

		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
		this._dbOptions = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.Options;
		using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.Database.EnsureCreated();
		}

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath())
			.Returns(@"ab\generated.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, size.ToString(), rel));
		filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, "large", size.ToString(), rel));

		var logger = new Mock<ILogger<BaseThumbnailPickerModel>>();
		this._sut = new BaseThumbnailPickerModel(dbFactory.Object, logger.Object, filePathService.Object, new DatabaseWriteCoordinator());
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._connection.Dispose();
		if (Directory.Exists(this._tempDir)) {
			Directory.Delete(this._tempDir, recursive: true);
		}
	}

	/// <summary>
	/// 大きいサムネイル付きで更新した後に大きいサムネイルなし（null）で再更新すると、
	/// DB とモデル上の大きいサムネイル情報が両方正しく更新・クリアされることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_UpdatesAndClearsLargeThumbnailState() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 10,
				MediaType = MediaType.Video,
				DirectoryPath = @"C:\videos",
				FilePath = @"C:\videos\sample.mp4",
				ThumbnailFileName = @"11\initial.jpg",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}

		var fileModel = new TestFileModel {
			Id = 10,
			MediaType = MediaType.Video,
			DirectoryPath = @"C:\videos",
			FilePath = @"C:\videos\sample.mp4",
			ThumbnailSize = 300,
			ThumbnailFilePath = Path.Combine(this._tempDir, "300", @"11\initial.jpg")
		};

		var smallBytes = new byte[] { 1, 2, 3 };
		var largeBytes = new byte[] { 4, 5, 6, 7 };

		await this._sut.UpdateThumbnailAsync(fileModel, smallBytes, 300, largeBytes, 1920);

		fileModel.ThumbnailSize.ShouldBe(300);
		fileModel.LargeThumbnailSize.ShouldBe(1920);
		fileModel.LargeThumbnailFilePath.ShouldBe(Path.Combine(this._tempDir, "large", "1920", @"11\initial.jpg"));
		File.Exists(fileModel.ThumbnailFilePath!).ShouldBeTrue();
		File.Exists(fileModel.LargeThumbnailFilePath!).ShouldBeTrue();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var record = await db.MediaItems.SingleAsync(x => x.MediaItemId == 10);
			record.ThumbnailSize.ShouldBe(300);
			record.LargeThumbnailSize.ShouldBe(1920);
		}

		// 大きいサムネイルなしで再更新するとクリアされること
		var oldSmallPath = fileModel.ThumbnailFilePath!;
		var oldLargePath = fileModel.LargeThumbnailFilePath!;
		await this._sut.UpdateThumbnailAsync(fileModel, new byte[] { 8, 9 }, 400);

		fileModel.ThumbnailSize.ShouldBe(400);
		fileModel.LargeThumbnailSize.ShouldBeNull();
		fileModel.LargeThumbnailFilePath.ShouldBeNull();

		// サイズ変更と大きいサムネイルの無効化で参照されなくなった古いファイルは削除されること
		File.Exists(fileModel.ThumbnailFilePath!).ShouldBeTrue();
		File.Exists(oldSmallPath).ShouldBeFalse();
		File.Exists(oldLargePath).ShouldBeFalse();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var record = await db.MediaItems.SingleAsync(x => x.MediaItemId == 10);
			record.ThumbnailSize.ShouldBe(400);
			record.LargeThumbnailSize.ShouldBeNull();
		}
	}

	/// <summary>
	/// <see cref="BaseThumbnailPickerModel.LoadThumbnailAsync"/> が大きいサムネイルを優先して読み込み、
	/// 未設定または存在しない場合は小さいサムネイルへフォールバックし、両方存在しない場合は <c>null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadThumbnailAsync_PrefersLargeThumbnailAndFallsBackToSmall() {
		var smallPath = Path.Combine(this._tempDir, "small.jpg");
		var largePath = Path.Combine(this._tempDir, "large.jpg");
		var smallBytes = new byte[] { 10, 20, 30 };
		var largeBytes = new byte[] { 40, 50, 60, 70 };
		await File.WriteAllBytesAsync(smallPath, smallBytes);
		await File.WriteAllBytesAsync(largePath, largeBytes);

		// 大小両方存在する場合は大きいサムネイルを返すこと
		var bothModel = new TestFileModel {
			Id = 1,
			ThumbnailFilePath = smallPath,
			LargeThumbnailFilePath = largePath
		};
		(await this._sut.LoadThumbnailAsync(bothModel)).ShouldBe(largeBytes);

		// 大きいサムネイルが未設定の場合は小さいサムネイルを返すこと
		var smallOnlyModel = new TestFileModel {
			Id = 2,
			ThumbnailFilePath = smallPath,
			LargeThumbnailFilePath = null
		};
		(await this._sut.LoadThumbnailAsync(smallOnlyModel)).ShouldBe(smallBytes);

		// 大きいサムネイルのファイルが存在しない場合は小さいサムネイルへフォールバックすること
		var missingLargeModel = new TestFileModel {
			Id = 3,
			ThumbnailFilePath = smallPath,
			LargeThumbnailFilePath = Path.Combine(this._tempDir, "missing_large.jpg")
		};
		(await this._sut.LoadThumbnailAsync(missingLargeModel)).ShouldBe(smallBytes);

		// 両方存在しない場合は null を返すこと
		var noneModel = new TestFileModel {
			Id = 4,
			ThumbnailFilePath = Path.Combine(this._tempDir, "missing_small.jpg"),
			LargeThumbnailFilePath = Path.Combine(this._tempDir, "missing_large.jpg")
		};
		(await this._sut.LoadThumbnailAsync(noneModel)).ShouldBeNull();
	}
}