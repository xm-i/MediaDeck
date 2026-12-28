using System.IO.Compression;
using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchiveMediaItemOperator"/> の単体テスト。
/// </summary>
public sealed class ArchiveMediaItemOperatorTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;
	private readonly ArchiveMediaItemOperator _sut;

	/// <summary>
	/// テスト用の一時ディレクトリ・インメモリSQLite・モック依存関係を初期化します。
	/// </summary>
	public ArchiveMediaItemOperatorTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ArchiveTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);

		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
		this._dbOptions = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.Options;
		using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.Database.EnsureCreated();
		}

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

		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", rel));
		filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", "large", rel));

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		var hashService = new Mock<IFileHashUpdaterService>();

		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));

		var mediaTypeService = new Mock<IMediaItemTypeService>();
		mediaTypeService
			.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => new[] { ".jpg", ".png", ".tga", ".ico" }.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase));

		var mockServiceProvider = new Mock<IServiceProvider>();
		mockServiceProvider
			.Setup(x => x.GetService(typeof(IMediaItemTypeService)))
			.Returns(mediaTypeService.Object);

		var logger = new Mock<ILogger<ArchiveMediaItemOperator>>();

		this._sut = new ArchiveMediaItemOperator(
			filePathService.Object,
			logger.Object,
			dbFactory.Object,
			hashService.Object,
			coordinator.Object,
			mockServiceProvider.Object,
			this._config);
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._serviceProvider.Dispose();
		this._connection.Dispose();
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	private string CreateSampleZip(string fileName, uint width = 1, uint height = 1) {
		var zipPath = Path.Combine(this._tempDir, fileName);
		using var image = new MagickImage(MagickColors.Red, width, height) { Format = MagickFormat.Jpg };
		var imageBytes = image.ToByteArray();

		using var fs = TestFiles.OpenExclusive(zipPath, FileMode.Create);
		using var archive = new ZipArchive(fs, ZipArchiveMode.Create);
		var entry = archive.CreateEntry("page1.jpg");
		using var entryStream = entry.Open();
		entryStream.Write(imageBytes, 0, imageBytes.Length);
		return zipPath;
	}

	/// <summary>
	/// 有効な ZIP アーカイブを登録した際、画像寸法・ページ数・サムネイル情報が設定されてDBに保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WithValidZipArchive_ShouldRegisterItemWithDimensionsAndPageCount() {
		var zipPath = this.CreateSampleZip("sample.zip");

		var registered = await this._sut.RegisterMediaItemAsync(zipPath);

		registered.ShouldNotBeNull();
		registered.MediaType.ShouldBe(MediaType.Archive);
		registered.Width.ShouldBe(1);
		registered.Height.ShouldBe(1);
		registered.Metadata.ShouldNotBeNull();
		registered.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "1");

		await using var db = new MediaDeckDbContext(this._dbOptions);
		(await db.MediaItems.CountAsync()).ShouldBe(1);
	}

	/// <summary>
	/// ZIP アーカイブ内に非自然順で画像が格納されている場合でも、自然順先頭の画像から寸法とサムネイルが作成されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WithUnorderedZipArchive_ShouldUseNaturalFirstImage() {
		var zipPath = Path.Combine(this._tempDir, "unordered.zip");
		using (var fs = File.Create(zipPath))
		using (var archive = new ZipArchive(fs, ZipArchiveMode.Create)) {
			foreach (var (name, width, height) in new (string Name, uint Width, uint Height)[] {
				("m10.jpg", 10, 10),
				("m2.jpg", 20, 20),
				("m1.jpg", 30, 40)
			}) {
				using var image = new MagickImage(MagickColors.Blue, width, height) { Format = MagickFormat.Jpg };
				var bytes = image.ToByteArray();
				using var entryStream = archive.CreateEntry(name).Open();
				entryStream.Write(bytes, 0, bytes.Length);
			}
		}

		var registered = await this._sut.RegisterMediaItemAsync(zipPath);

		registered.ShouldNotBeNull();
		registered.Width.ShouldBe(30);
		registered.Height.ShouldBe(40);
		registered.ThumbnailFileName.ShouldNotBeNullOrWhiteSpace();
		File.Exists(Path.Combine(this._tempDir, "thumbs", registered.ThumbnailFileName!)).ShouldBeTrue();
		registered.Metadata.ShouldNotBeNull();
		registered.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "3");
		// サムネイルにした自然順先頭のエントリ名が記録されること
		registered.ArchiveFile.ShouldNotBeNull();
		registered.ArchiveFile.ThumbnailEntry.ShouldBe("m1.jpg");
		await using var db = new MediaDeckDbContext(this._dbOptions);
		(await db.ArchiveFiles.SingleAsync(x => x.MediaItemId == registered.MediaItemId)).ThumbnailEntry.ShouldBe("m1.jpg");
	}

	/// <summary>
	/// 7z アーカイブも ZIP と同じく、先頭の画像から寸法とサムネイルを作り、画像数をページ数として登録することを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WithSevenZipArchive_ShouldRegisterFromFirstImage() {
		var path = Path.Combine(this._tempDir, "sample.7z");
		await File.WriteAllBytesAsync(path, ArchiveTestFixtures.SevenZip);

		var registered = await this._sut.RegisterMediaItemAsync(path);

		registered.ShouldNotBeNull();
		registered.Width.ShouldBe(3);
		registered.Height.ShouldBe(2);
		registered.ThumbnailFileName.ShouldNotBeNull();
		File.Exists(Path.Combine(this._tempDir, "thumbs", registered.ThumbnailFileName)).ShouldBeTrue();
		registered.Metadata.ShouldNotBeNull();
		registered.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "2");
	}

	/// <summary>
	/// 中身を読み込めない（壊れている・未対応の）アーカイブでは例外が送出され、
	/// フォールバック登録でエラー状態として DB 登録できることを検証します。
	/// </summary>
	/// <param name="fileName">アーカイブのファイル名。</param>
	[Theory]
	[InlineData("broken.rar")]
	[InlineData("broken.zip")]
	public async Task RegisterMediaItemAsync_WithUnreadableArchive_ShouldThrowAndAllowFallbackRegistration(string fileName) {
		var path = Path.Combine(this._tempDir, fileName);
		await File.WriteAllBytesAsync(path, [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x01, 0x02, 0x03]);

		var error = await Should.ThrowAsync<Exception>(() => this._sut.RegisterMediaItemAsync(path));

		var registered = await this._sut.RegisterFallbackErrorItemAsync(path, error);
		registered.ShouldNotBeNull();
		registered.MediaType.ShouldBe(MediaType.Archive);
		registered.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		registered.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
		registered.ThumbnailFileName.ShouldBeNull();

		await using var db = new MediaDeckDbContext(this._dbOptions);
		var saved = await db.MediaItems.SingleAsync();
		saved.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		saved.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
	}

	/// <summary>
	/// エラー状態で登録されたアーカイブを修復済みの ZIP に差し替えて再解析した際、
	/// 既存の評価・説明文・タグを保持したまま正常状態へ復帰することを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeMediaItemAsync_AfterRepairingArchive_ShouldRestoreNormalStatusAndPreserveUserMetadata() {
		var zipPath = Path.Combine(this._tempDir, "repairable.zip");
		await File.WriteAllBytesAsync(zipPath, [0x50, 0x4B, 0x03, 0x04, 0xFF, 0xFF]);

		var error = await Should.ThrowAsync<Exception>(() => this._sut.RegisterMediaItemAsync(zipPath));
		var fallback = await this._sut.RegisterFallbackErrorItemAsync(zipPath, error);
		fallback.ShouldNotBeNull();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var entity = await db.MediaItems.SingleAsync(x => x.MediaItemId == fallback.MediaItemId);
			entity.Rate = 5;
			entity.Description = "大事な書庫";
			var tag = new Tag { TagName = "KeepTag", Detail = string.Empty };
			db.Tags.Add(tag);
			await db.SaveChangesAsync();
			db.MediaItemTags.Add(new MediaItemTag { MediaItemId = entity.MediaItemId, TagId = tag.TagId });
			await db.SaveChangesAsync();
		}

		// 有効な ZIP ファイルへ差し替える
		this.CreateSampleZip("repairable.zip", width: 20, height: 10);

		var reanalyzed = await this._sut.ReanalyzeMediaItemAsync(fallback.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.ErrorMessage.ShouldBeNull();
		reanalyzed.Width.ShouldBe(20);
		reanalyzed.Height.ShouldBe(10);
		reanalyzed.ThumbnailFileName.ShouldNotBeNull();
		reanalyzed.ArchiveFile.ShouldNotBeNull().ThumbnailEntry.ShouldNotBeNull();
		reanalyzed.Rate.ShouldBe(5);
		reanalyzed.Description.ShouldBe("大事な書庫");
		reanalyzed.Metadata.ShouldNotBeNull();
		reanalyzed.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "1");

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.MediaItemTags.CountAsync(x => x.MediaItemId == fallback.MediaItemId)).ShouldBe(1);
		}
	}

	/// <summary>
	/// 既にサムネイルと <see cref="ArchiveFile.ThumbnailEntry"/> を持つアーカイブを差し替えて再解析した際、
	/// ページ数と解像度が更新される一方で、既存のサムネイル情報・エントリ名・実ファイルが保持されることを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeMediaItemAsync_WithExistingThumbnail_UpdatesMetadataAndPreservesThumbnailAndEntry() {
		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", rel));
		filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", "large", rel));

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));
		var mediaTypeService = new Mock<IMediaItemTypeService>();
		mediaTypeService
			.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
		var serviceProvider = new Mock<IServiceProvider>();
		serviceProvider
			.Setup(x => x.GetService(typeof(IMediaItemTypeService)))
			.Returns(mediaTypeService.Object);
		var sut = new ArchiveMediaItemOperator(
			filePathService.Object,
			new Mock<ILogger<ArchiveMediaItemOperator>>().Object,
			dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			coordinator.Object,
			serviceProvider.Object,
			this._config);

		var zipPath = this.CreateSampleZip("existing_thumb.zip", width: 10, height: 10);
		var registered = await sut.RegisterMediaItemAsync(zipPath);
		registered.ShouldNotBeNull();
		var originalThumb = registered.ThumbnailFileName.ShouldNotBeNull();
		var originalThumbPath = Path.Combine(this._tempDir, "thumbs", originalThumb);
		var originalThumbBytes = await File.ReadAllBytesAsync(originalThumbPath);

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var entity = await db.MediaItems.Include(x => x.ArchiveFile).SingleAsync(x => x.MediaItemId == registered.MediaItemId);
			entity.ThumbnailSize = 240;
			entity.LargeThumbnailSize = 1024;
			entity.IsAutoGeneratedThumbnail = false;
			entity.ArchiveFile!.ThumbnailEntry = "page2.jpg";
			await db.SaveChangesAsync();
		}

		// ページ数・解像度の異なる ZIP に差し替える
		using (var image1 = new MagickImage(MagickColors.Blue, 32, 16) { Format = MagickFormat.Jpg })
		using (var image2 = new MagickImage(MagickColors.Green, 32, 16) { Format = MagickFormat.Jpg })
		using (var fs = TestFiles.OpenExclusive(zipPath, FileMode.Create))
		using (var archive = new ZipArchive(fs, ZipArchiveMode.Create)) {
			var bytes1 = image1.ToByteArray();
			using (var entry1 = archive.CreateEntry("page1.jpg").Open()) {
				entry1.Write(bytes1, 0, bytes1.Length);
			}
			var bytes2 = image2.ToByteArray();
			using (var entry2 = archive.CreateEntry("page2.jpg").Open()) {
				entry2.Write(bytes2, 0, bytes2.Length);
			}
		}

		filePathService.Invocations.Clear();

		var reanalyzed = await sut.ReanalyzeMediaItemAsync(registered.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.Width.ShouldBe(32);
		reanalyzed.Height.ShouldBe(16);
		reanalyzed.Metadata.ShouldNotBeNull();
		reanalyzed.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "2");
		reanalyzed.ThumbnailFileName.ShouldBe(originalThumb);
		reanalyzed.ThumbnailSize.ShouldBe(240);
		reanalyzed.LargeThumbnailSize.ShouldBe(1024);
		reanalyzed.IsAutoGeneratedThumbnail.ShouldBeFalse();
		reanalyzed.ArchiveFile.ShouldNotBeNull();
		reanalyzed.ArchiveFile.ThumbnailEntry.ShouldBe("page2.jpg");
		File.Exists(originalThumbPath).ShouldBeTrue();
		(await File.ReadAllBytesAsync(originalThumbPath)).ShouldBe(originalThumbBytes);
		filePathService.Verify(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()), Times.Never);
		filePathService.Verify(x => x.DeleteThumbnailFiles(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
	}

	/// <summary>
	/// 有効な ZIP アーカイブに対して <see cref="ArchiveMediaItemOperator.UpdateMetadata(MediaItem)"/> を実行した際、
	/// PageCount メタデータが最新値で更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateMetadata_WithValidZipArchive_ShouldUpdatePageCount() {
		var zipPath = this.CreateSampleZip("update.zip");
		var mediaItem = new MediaItem {
			MediaType = MediaType.Archive,
			FilePath = zipPath,
			DirectoryPath = this._tempDir,
			Description = string.Empty,
			IsUnderFolderGroup = false
		};

		await this._sut.UpdateMetadata(mediaItem);

		mediaItem.Metadata.ShouldNotBeNull();
		mediaItem.Metadata.Entries.ShouldContain(x => x.Key == "PageCount" && x.Value == "1");
	}

	/// <summary>
	/// 存在しないファイルに対して <see cref="ArchiveMediaItemOperator.UpdateMetadata(MediaItem)"/> を実行しても
	/// 例外を送出せず終了することを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateMetadata_WhenFileNotFound_ShouldNotThrow() {
		var missingPath = Path.Combine(this._tempDir, "missing.zip");
		var mediaItem = new MediaItem {
			MediaType = MediaType.Archive,
			FilePath = missingPath,
			DirectoryPath = this._tempDir,
			Description = string.Empty,
			IsUnderFolderGroup = false
		};

		await Should.NotThrowAsync(() => this._sut.UpdateMetadata(mediaItem));
	}

	/// <summary>
	/// <c>CreateLargeThumbnail = true</c> の場合、小さいサムネイルと上限サイズの大きいサムネイルが両方生成・保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenCreateLargeThumbnailEnabled_CreatesSmallAndLargeThumbnails() {
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1000;
		var zipPath = this.CreateSampleZip("large_enabled.zip", 1600, 800);

		var registered = await this._sut.RegisterMediaItemAsync(zipPath);

		registered.ShouldNotBeNull();
		registered.ThumbnailFileName.ShouldNotBeNullOrWhiteSpace();
		registered.LargeThumbnailSize.ShouldBe(1000);

		var smallPath = Path.Combine(this._tempDir, "thumbs", registered.ThumbnailFileName!);
		var largePath = Path.Combine(this._tempDir, "thumbs", "large", registered.ThumbnailFileName!);
		File.Exists(smallPath).ShouldBeTrue();
		File.Exists(largePath).ShouldBeTrue();

		using var largeInfo = new MagickImage(largePath);
		largeInfo.Width.ShouldBe(1000u);
		largeInfo.Height.ShouldBe(500u);
	}

	/// <summary>
	/// <c>CreateLargeThumbnail = false</c> の場合、大きいサムネイルは生成されず <c>LargeThumbnailSize</c> が <c>null</c> のままであることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenCreateLargeThumbnailDisabled_DoesNotCreateLargeThumbnail() {
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var zipPath = this.CreateSampleZip("large_disabled.zip", 1600, 800);

		var registered = await this._sut.RegisterMediaItemAsync(zipPath);

		registered.ShouldNotBeNull();
		registered.ThumbnailFileName.ShouldNotBeNullOrWhiteSpace();
		registered.LargeThumbnailSize.ShouldBeNull();

		var smallPath = Path.Combine(this._tempDir, "thumbs", registered.ThumbnailFileName!);
		var largePath = Path.Combine(this._tempDir, "thumbs", "large", registered.ThumbnailFileName!);
		File.Exists(smallPath).ShouldBeTrue();
		File.Exists(largePath).ShouldBeFalse();
	}

	/// <summary>
	/// 元画像が <c>LargeThumbnailSize</c> より小さい場合、大きいサムネイルがアップスケールされず元サイズ以下で保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenSourceSmallerThanLargeSize_DoesNotUpscaleLargeThumbnail() {
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;
		var zipPath = this.CreateSampleZip("small_source.zip", 500, 400);

		var registered = await this._sut.RegisterMediaItemAsync(zipPath);

		registered.ShouldNotBeNull();
		registered.LargeThumbnailSize.ShouldBe(1920);
		var largePath = Path.Combine(this._tempDir, "thumbs", "large", registered.ThumbnailFileName!);
		File.Exists(largePath).ShouldBeTrue();

		using var largeInfo = new MagickImage(largePath);
		largeInfo.Width.ShouldBe(500u);
		largeInfo.Height.ShouldBe(400u);
	}

	/// <summary>
	/// シーク不可なストリーム（<c>ZipArchiveEntry.Open()</c> 相当）を渡しても <see cref="NotSupportedException"/> を送出せず
	/// 小さいサムネイルと大きいサムネイルを生成できることを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnailsFromStream_WithNonSeekableStream_ShouldNotThrowNotSupportedException() {
		using var sourceImage = new MagickImage(MagickColors.Green, 800, 600) { Format = MagickFormat.Jpg };
		using var nonSeekable = new NonSeekableMemoryStream(sourceImage.ToByteArray());

		var result = ThumbnailImageUtility.CreateThumbnailsFromStream(nonSeekable, "page.jpg", 300, 600);

		result.Small.ShouldNotBeEmpty();
		result.Large.ShouldNotBeNull();
		result.Large!.ShouldNotBeEmpty();
	}

	/// <summary>
	/// 中身だけでは形式を判定できない TGA や ICO の画像でも、拡張子で判定して、サムネイルを作り、大きさを読み取れることを検証します。
	/// </summary>
	/// <param name="entryName">アーカイブの中の画像の名前。</param>
	/// <param name="format">画像の形式。</param>
	[Theory]
	[InlineData("表紙/page1.tga", MagickFormat.Tga)]
	[InlineData("表紙/page1.ICO", MagickFormat.Ico)]
	public async Task RegisterMediaItemAsync_WithFormatWithoutSignature_CreatesThumbnailsAndReadsSize(string entryName, MagickFormat format) {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 100;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		var zipPath = Path.Combine(this._tempDir, "no_signature.zip");
		using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
		using (var stream = archive.CreateEntry(entryName).Open())
		using (var image = new MagickImage(MagickColors.Coral, 200, 100)) {
			stream.Write(image.ToByteArray(format));
		}

		var registered = (await this._sut.RegisterMediaItemAsync(zipPath)).ShouldNotBeNull();

		(registered.Width, registered.Height).ShouldBe((200, 100));
		var relativePath = registered.ThumbnailFileName.ShouldNotBeNull();
		var small = new MagickImageInfo(Path.Combine(this._tempDir, "thumbs", relativePath));
		(small.Width, small.Height).ShouldBe((100u, 50u));
		var large = new MagickImageInfo(Path.Combine(this._tempDir, "thumbs", "large", relativePath));
		(large.Width, large.Height).ShouldBe((200u, 100u));
	}

	private sealed class NonSeekableMemoryStream(byte[] data) : Stream {
		private readonly MemoryStream _inner = new(data);

		public override bool CanRead {
			get {
				return true;
			}
		}

		public override bool CanSeek {
			get {
				return false;
			}
		}

		public override bool CanWrite {
			get {
				return false;
			}
		}

		public override long Length {
			get {
				throw new NotSupportedException();
			}
		}

		public override long Position {
			get {
				throw new NotSupportedException();
			}

			set {
				throw new NotSupportedException();
			}
		}

		public override void Flush() {
			throw new NotSupportedException();
		}

		public override int Read(byte[] buffer, int offset, int count) {
			return this._inner.Read(buffer, offset, count);
		}

		public override long Seek(long offset, SeekOrigin origin) {
			throw new NotSupportedException();
		}

		public override void SetLength(long value) {
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count) {
			throw new NotSupportedException();
		}

		protected override void Dispose(bool disposing) {
			if (disposing) {
				this._inner.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}