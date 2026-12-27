using System.Data.Common;
using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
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
			TestFiles.DeleteDirectory(this._tempDir);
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
	/// 以前のバージョンで作った JPEG のサムネイルを作り直すと、名前の末尾が新しい中身に合ったものに変わり、
	/// 古いファイルが大小とも削除されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_ReplacesSuffixAndDeletesOldFiles() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 11,
				MediaType = MediaType.Video,
				DirectoryPath = @"C:\videos",
				FilePath = @"C:\videos\legacy.mp4",
				ThumbnailFileName = @"11\legacy.jpg",
				ThumbnailSize = 300,
				LargeThumbnailSize = 1920,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 11,
			MediaType = MediaType.Video,
			DirectoryPath = @"C:\videos",
			FilePath = @"C:\videos\legacy.mp4",
			ThumbnailSize = 300,
			ThumbnailFilePath = Path.Combine(this._tempDir, "300", @"11\legacy.jpg"),
			LargeThumbnailSize = 1920,
			LargeThumbnailFilePath = Path.Combine(this._tempDir, "large", "1920", @"11\legacy.jpg")
		};
		foreach (var path in new[] { fileModel.ThumbnailFilePath!, fileModel.LargeThumbnailFilePath! }) {
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			await File.WriteAllBytesAsync(path, [1]);
		}

		foreach (var (color, expected) in new[] {
			(MagickColors.Teal, @"11\legacy.webp"),
			(MagickColors.Transparent, @"11\legacy-alpha.webp")
		}) {
			var oldPaths = new[] { fileModel.ThumbnailFilePath!, fileModel.LargeThumbnailFilePath! };
			using var image = new MagickImage(color, 16, 16) { Format = MagickFormat.WebP };

			await this._sut.UpdateThumbnailAsync(fileModel, image.ToByteArray(), 300, image.ToByteArray(), 1920);

			fileModel.ThumbnailFilePath.ShouldBe(Path.Combine(this._tempDir, "300", expected));
			fileModel.LargeThumbnailFilePath.ShouldBe(Path.Combine(this._tempDir, "large", "1920", expected));
			File.Exists(fileModel.ThumbnailFilePath).ShouldBeTrue();
			File.Exists(fileModel.LargeThumbnailFilePath).ShouldBeTrue();
			oldPaths.ShouldAllBe(x => !File.Exists(x));
			await using var db = new MediaDeckDbContext(this._dbOptions);
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 11)).ThumbnailFileName.ShouldBe(expected);
		}
	}

	/// <summary>
	/// 動画のサムネイルを再生位置付きで更新すると DB とモデルに再生位置が記録され、
	/// 再生位置なし（外部の画像など）で更新し直すと記録が消えることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_Video_RecordsAndClearsThumbnailTime() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 20,
				MediaType = MediaType.Video,
				DirectoryPath = @"C:\videos",
				FilePath = @"C:\videos\clip.mp4",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false,
				VideoFile = new VideoFile { Duration = 120, Rotation = 0, ThumbnailTime = 24 }
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 20,
			MediaType = MediaType.Video,
			DirectoryPath = @"C:\videos",
			FilePath = @"C:\videos\clip.mp4",
			ThumbnailSize = 300,
			ThumbnailTime = 24
		};

		await this._sut.UpdateThumbnailAsync(fileModel, [1, 2, 3], 300, thumbnailTime: 83.5);

		fileModel.ThumbnailTime.ShouldBe(83.5);
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var videoFile = await db.VideoFiles.SingleAsync(x => x.MediaItemId == 20);
			videoFile.ThumbnailTime.ShouldBe(83.5);
			// 再生位置以外の動画情報は変わらないこと
			videoFile.Duration.ShouldBe(120);
		}

		await this._sut.UpdateThumbnailAsync(fileModel, [4, 5, 6], 300);

		fileModel.ThumbnailTime.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.VideoFiles.SingleAsync(x => x.MediaItemId == 20)).ThumbnailTime.ShouldBeNull();
		}
	}

	/// <summary>
	/// 動画情報の行がない動画を再生位置付きで更新すると行が作られ、再生位置なしの場合は行を作らないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_VideoWithoutVideoFileRow_CreatesRowOnlyWhenTimeIsGiven() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 21,
				MediaType = MediaType.Video,
				DirectoryPath = @"C:\videos",
				FilePath = @"C:\videos\norow.mp4",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 21,
			MediaType = MediaType.Video,
			DirectoryPath = @"C:\videos",
			FilePath = @"C:\videos\norow.mp4",
			ThumbnailSize = 300
		};

		await this._sut.UpdateThumbnailAsync(fileModel, [1], 300);
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.VideoFiles.AnyAsync(x => x.MediaItemId == 21)).ShouldBeFalse();
		}

		await this._sut.UpdateThumbnailAsync(fileModel, [2], 300, thumbnailTime: 5);
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.VideoFiles.SingleAsync(x => x.MediaItemId == 21)).ThumbnailTime.ShouldBe(5);
		}
	}

	/// <summary>
	/// 動画以外のメディアでは、再生位置を渡しても記録せず、モデルの値も変えないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_NonVideo_IgnoresThumbnailTime() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 22,
				MediaType = MediaType.Image,
				DirectoryPath = @"C:\images",
				FilePath = @"C:\images\photo.jpg",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 22,
			MediaType = MediaType.Image,
			DirectoryPath = @"C:\images",
			FilePath = @"C:\images\photo.jpg",
			ThumbnailSize = 300
		};

		await this._sut.UpdateThumbnailAsync(fileModel, [1], 300, thumbnailTime: 10);

		fileModel.ThumbnailTime.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.VideoFiles.AnyAsync()).ShouldBeFalse();
		}
	}

	/// <summary>
	/// PDF のサムネイルをページ付きで更新すると、行がない PDF にも行が作られてページが記録され、
	/// ページなし（外部の画像など）で更新し直すと記録が消えることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_Pdf_RecordsAndClearsThumbnailPage() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 30,
				MediaType = MediaType.Pdf,
				DirectoryPath = @"C:\docs",
				FilePath = @"C:\docs\manual.pdf",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 30,
			MediaType = MediaType.Pdf,
			DirectoryPath = @"C:\docs",
			FilePath = @"C:\docs\manual.pdf",
			ThumbnailSize = 300
		};

		await this._sut.UpdateThumbnailAsync(fileModel, [1], 300, thumbnailPage: 4, thumbnailEntry: "ignored.jpg");

		fileModel.ThumbnailPage.ShouldBe(4);
		// PDF ではエントリ名を記録しない
		fileModel.ThumbnailEntry.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.PdfFiles.SingleAsync(x => x.MediaItemId == 30)).ThumbnailPage.ShouldBe(4);
			(await db.ArchiveFiles.AnyAsync()).ShouldBeFalse();
		}

		await this._sut.UpdateThumbnailAsync(fileModel, [2], 300);

		fileModel.ThumbnailPage.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.PdfFiles.SingleAsync(x => x.MediaItemId == 30)).ThumbnailPage.ShouldBeNull();
		}
	}

	/// <summary>
	/// アーカイブのサムネイルをエントリ付きで更新すると、行がないアーカイブにも行が作られてエントリが記録され、
	/// エントリなし（外部の画像など）で更新し直すと記録が消えることを検証します。エントリなしで行がない場合は行を作りません。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_Archive_RecordsAndClearsThumbnailEntry() {
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 31,
				MediaType = MediaType.Archive,
				DirectoryPath = @"C:\books",
				FilePath = @"C:\books\comic.zip",
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}
		var fileModel = new TestFileModel {
			Id = 31,
			MediaType = MediaType.Archive,
			DirectoryPath = @"C:\books",
			FilePath = @"C:\books\comic.zip",
			ThumbnailSize = 300
		};

		await this._sut.UpdateThumbnailAsync(fileModel, [1], 300);
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.ArchiveFiles.AnyAsync(x => x.MediaItemId == 31)).ShouldBeFalse();
		}

		await this._sut.UpdateThumbnailAsync(fileModel, [2], 300, thumbnailPage: 9, thumbnailEntry: "ch1/Page 003.png");

		fileModel.ThumbnailEntry.ShouldBe("ch1/Page 003.png");
		// アーカイブではページ番号を記録しない
		fileModel.ThumbnailPage.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.ArchiveFiles.SingleAsync(x => x.MediaItemId == 31)).ThumbnailEntry.ShouldBe("ch1/Page 003.png");
			(await db.PdfFiles.AnyAsync()).ShouldBeFalse();
		}

		await this._sut.UpdateThumbnailAsync(fileModel, [3], 300);

		fileModel.ThumbnailEntry.ShouldBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.ArchiveFiles.SingleAsync(x => x.MediaItemId == 31)).ThumbnailEntry.ShouldBeNull();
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

	/// <summary>
	/// <see cref="BaseThumbnailPickerModel.UpdateThumbnailAsync"/> が変更されたサムネイル列のみを更新し、
	/// <c>Metadata</c> などの関係ない列を UPDATE 文に含めず値を保持することを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateThumbnailAsync_UpdatesOnlyChangedThumbnailColumns() {
		var recorder = new UpdateCommandRecorder();
		var interceptOptions = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.AddInterceptors(recorder)
			.Options;
		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 40,
				MediaType = MediaType.Image,
				DirectoryPath = Path.Combine("photos"),
				FilePath = Path.Combine("photos", "sample.jpg"),
				ThumbnailFileName = Path.Combine("11", "old.jpg"),
				ThumbnailSize = 300,
				Description = "keep description",
				Metadata = new MediaMetadata {
					Entries = [new MediaMetadataEntry { Key = "Artist", Value = "Alice" }]
				},
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(interceptOptions)));
		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, size.ToString(), rel));
		var sut = new BaseThumbnailPickerModel(dbFactory.Object, Mock.Of<ILogger<BaseThumbnailPickerModel>>(), filePathService.Object, new DatabaseWriteCoordinator());
		var fileModel = new TestFileModel {
			Id = 40,
			MediaType = MediaType.Image,
			DirectoryPath = Path.Combine("photos"),
			FilePath = Path.Combine("photos", "sample.jpg"),
			ThumbnailSize = 300,
			ThumbnailFilePath = Path.Combine(this._tempDir, "300", "11", "old.jpg")
		};

		await sut.UpdateThumbnailAsync(fileModel, [1, 2, 3], 400, isAutoGenerated: true);

		var mediaItemUpdate = recorder.Commands.Where(x => x.StartsWith("UPDATE \"MediaItems\"", StringComparison.Ordinal)).ShouldHaveSingleItem();
		mediaItemUpdate.ShouldContain("\"ThumbnailSize\"");
		mediaItemUpdate.ShouldNotContain("\"Metadata\"");
		mediaItemUpdate.ShouldNotContain("\"Description\"");
		await using var db = new MediaDeckDbContext(this._dbOptions);
		var saved = await db.MediaItems.SingleAsync(x => x.MediaItemId == 40);
		saved.ThumbnailSize.ShouldBe(400);
		saved.Description.ShouldBe("keep description");
		saved.Metadata!.Entries.ShouldHaveSingleItem().Value.ShouldBe("Alice");
	}

	/// <summary>
	/// 実行された UPDATE コマンド文字列を記録するテスト用インターセプター。
	/// </summary>
	private sealed class UpdateCommandRecorder : DbCommandInterceptor {
		/// <summary>記録されたコマンド一覧。</summary>
		public List<string> Commands { get; } = [];

		/// <inheritdoc />
		public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
			DbCommand command,
			CommandEventData eventData,
			InterceptionResult<DbDataReader> result,
			CancellationToken cancellationToken = default) {
			if (command.CommandText.StartsWith("UPDATE ", StringComparison.Ordinal)) {
				this.Commands.Add(command.CommandText);
			}
			return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
		}

		/// <inheritdoc />
		public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
			DbCommand command,
			CommandEventData eventData,
			InterceptionResult<int> result,
			CancellationToken cancellationToken = default) {
			if (command.CommandText.StartsWith("UPDATE ", StringComparison.Ordinal)) {
				this.Commands.Add(command.CommandText);
			}
			return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
		}
	}
}