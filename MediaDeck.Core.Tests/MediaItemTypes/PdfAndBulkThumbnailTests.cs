using System.IO.Compression;
using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Archive.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Image.Models;
using MediaDeck.MediaItemTypes.Image.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.MediaItemTypes.Pdf.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="PdfMediaItemOperator"/>、<see cref="PdfThumbnailPickerViewModel"/>、<see cref="ArchiveThumbnailPickerViewModel"/>、
/// および各種 <c>*BulkThumbnailConfigViewModel</c> の単体テスト。
/// </summary>
public sealed class PdfAndBulkThumbnailTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;
	private readonly Mock<IFilePathService> _filePathService;
	private readonly Mock<IDbContextFactory<MediaDeckDbContext>> _dbFactory;
	private readonly Mock<IDatabaseWriteCoordinator> _coordinator;
	private readonly BaseThumbnailPickerModel _basePickerModel;
	private readonly SynchronizationContext? _previousSyncContext;

	/// <summary>
	/// テスト用の一時ディレクトリ・インメモリ SQLite・同期コンテキスト・依存モックを初期化します。
	/// </summary>
	public PdfAndBulkThumbnailTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());

		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_PdfBulkTests_{Guid.NewGuid():N}");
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
		services.AddSingleton<FolderManagerConfigModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton<ConfigModel>();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		this._serviceProvider = services.BuildServiceProvider();
		this._config = this._serviceProvider.GetRequiredService<ConfigModel>();

		this._dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		this._dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		this._filePathService = new Mock<IFilePathService>();
		this._filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath())
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		this._filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, this._config.ThumbnailConfig.ThumbnailSize.Value.ToString(), rel));
		this._filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, size.ToString(), rel));
		this._filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "large", this._config.ThumbnailConfig.LargeThumbnailSize.Value.ToString(), rel));
		this._filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, "large", size.ToString(), rel));

		this._coordinator = new Mock<IDatabaseWriteCoordinator>();
		this._coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));

		this._basePickerModel = new BaseThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<BaseThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			new DatabaseWriteCoordinator());
	}

	/// <summary>
	/// テストで使用したリソースと同期コンテキストを復元・解放します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
		this._serviceProvider.Dispose();
		this._connection.Dispose();
		if (Directory.Exists(this._tempDir)) {
			Directory.Delete(this._tempDir, recursive: true);
		}
	}

	private static byte[] CreateJpegBytes(uint width, uint height) {
		using var img = new MagickImage(MagickColors.Navy, width, height);
		img.Format = MagickFormat.Jpeg;
		return img.ToByteArray();
	}

	private static string CreateTestZip(string zipPath, params (string EntryName, byte[] Content)[] entries) {
		using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
		foreach (var (name, content) in entries) {
			var entry = archive.CreateEntry(name);
			using var s = entry.Open();
			s.Write(content);
		}
		return zipPath;
	}

	/// <summary>
	/// <see cref="PdfMediaItemOperator.RegisterMediaItemAsync"/> と <see cref="PdfMediaItemOperator.UpdateMetadata"/> が
	/// 大小サムネイル保存・無効化・重複・生成例外・メタデータ更新（FileNotFound 含む）を正しく処理することを検証します。
	/// </summary>
	[Fact]
	public async Task PdfMediaItemOperator_RegisterAndUpdateMetadata_HandlesAllBranches() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		var pdf1 = Path.Combine(this._tempDir, "doc1.pdf");
		var pdf2 = Path.Combine(this._tempDir, "doc2.pdf");
		var pdf3 = Path.Combine(this._tempDir, "doc3.pdf");
		await File.WriteAllBytesAsync(pdf1, [1, 2, 3]);
		await File.WriteAllBytesAsync(pdf2, [4, 5, 6]);
		await File.WriteAllBytesAsync(pdf3, [7, 8, 9]);

		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdf1, 300, 1920, 1))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2], [3, 4]));
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdf2, 300, null, 1))
			.ReturnsAsync(new ThumbnailGenerationResult([5, 6], null));
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdf3, 300, null, 1))
			.ThrowsAsync(new InvalidOperationException("broken pdf"));
		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync(It.IsAny<string>()))
			.ReturnsAsync(new PdfProperties { PageCount = 12, Width = 800, Height = 1200 });

		var hashMock = new Mock<IFileHashUpdaterService>();
		var op = new PdfMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<PdfMediaItemOperator>>().Object,
			this._dbFactory.Object,
			hashMock.Object,
			this._coordinator.Object,
			pdfDocMock.Object,
			this._config);

		// 1. Large ON
		var reg1 = await op.RegisterMediaItemAsync(pdf1);
		reg1.ShouldNotBeNull();
		reg1.LargeThumbnailSize.ShouldBe(1920);
		reg1.ThumbnailFileName.ShouldNotBeNull();
		// 登録時は 1 ページ目をサムネイルにしたことが記録されること
		reg1.PdfFile.ShouldNotBeNull();
		reg1.PdfFile.ThumbnailPage.ShouldBe(1);
		File.Exists(this._filePathService.Object.GetThumbnailAbsoluteFilePath(reg1.ThumbnailFileName!)).ShouldBeTrue();
		File.Exists(this._filePathService.Object.GetLargeThumbnailAbsoluteFilePath(reg1.ThumbnailFileName!)).ShouldBeTrue();
		hashMock.Verify(x => x.EnqueueHashUpdate(reg1.MediaItemId), Times.Once);

		// 重複登録は null
		(await op.RegisterMediaItemAsync(pdf1)).ShouldBeNull();

		// 2. Large OFF
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var reg2 = await op.RegisterMediaItemAsync(pdf2);
		reg2.ShouldNotBeNull();
		reg2.LargeThumbnailSize.ShouldBeNull();
		reg2.ThumbnailFileName.ShouldNotBeNull();

		// 3. CreateThumbnailsAsync 例外時は ThumbnailFileName == null で登録継続
		var reg3 = await op.RegisterMediaItemAsync(pdf3);
		reg3.ShouldNotBeNull();
		reg3.ThumbnailFileName.ShouldBeNull();
		reg3.LargeThumbnailSize.ShouldBeNull();
		// サムネイルを作れなかった場合はページを記録しないこと
		reg3.PdfFile.ShouldNotBeNull();
		reg3.PdfFile.ThumbnailPage.ShouldBeNull();

		// 4. UpdateMetadata（正常・FileNotFoundException）
		await op.UpdateMetadata(reg1);
		reg1.Metadata.ShouldNotBeNull();
		reg1.Metadata.Entries.Single(e => e.Key == "PageCount").Value.ShouldBe("12");

		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync("missing.pdf")).ThrowsAsync(new FileNotFoundException());
		var missingItem = new MediaItem { MediaType = MediaType.Pdf, FilePath = "missing.pdf", DirectoryPath = this._tempDir, Description = "", IsUnderFolderGroup = false };
		await Should.NotThrowAsync(() => op.UpdateMetadata(missingItem));
	}

	/// <summary>
	/// パスワード付きや破損でサムネイル生成とプロパティ取得の両方に失敗する PDF では例外を送出し、
	/// フォールバック登録後はエラー状態となり、修復後の再解析で正常状態へ復帰することを検証します。
	/// </summary>
	[Fact]
	public async Task PdfMediaItemOperator_UnreadableProperties_ThrowsAndRecoversOnReanalyze() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		var pdf = Path.Combine(this._tempDir, "locked.pdf");
		await File.WriteAllBytesAsync(pdf, [1, 2, 3]);

		var canRead = false;
		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdf, 300, null, 1))
			.Returns(() => canRead
				? Task.FromResult(new ThumbnailGenerationResult([1, 2, 3], null))
				: Task.FromException<ThumbnailGenerationResult>(new UnauthorizedAccessException("password protected")));
		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync(pdf))
			.Returns(() => canRead
				? Task.FromResult(new PdfProperties { PageCount = 5, Width = 600, Height = 800 })
				: Task.FromException<PdfProperties>(new UnauthorizedAccessException("password protected")));

		var op = new PdfMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<PdfMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			pdfDocMock.Object,
			this._config);

		var ex = await Should.ThrowAsync<UnauthorizedAccessException>(() => op.RegisterMediaItemAsync(pdf));
		var fallback = await op.RegisterFallbackErrorItemAsync(pdf, ex);
		fallback.ShouldNotBeNull();
		fallback.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		fallback.ErrorMessage.ShouldBe("password protected");

		canRead = true;
		var reanalyzed = await op.ReanalyzeMediaItemAsync(fallback.MediaItemId);
		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.ErrorMessage.ShouldBeNull();
		reanalyzed.Width.ShouldBe(600);
		reanalyzed.Height.ShouldBe(800);
		reanalyzed.ThumbnailFileName.ShouldBeNull();
		reanalyzed.Metadata.ShouldNotBeNull();
		reanalyzed.Metadata.Entries.ShouldContain(e => e.Key == "PageCount" && e.Value == "5");
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(pdf, 300, null, 1), Times.Once);
	}

	/// <summary>
	/// 既にサムネイルと <see cref="PdfFile.ThumbnailPage"/> を持つ PDF を再解析した際、
	/// サムネイル生成を呼ばずにメタデータ・解像度のみを更新し、既存のサムネイル情報とページ番号を保持することを検証します。
	/// </summary>
	[Fact]
	public async Task PdfMediaItemOperator_ReanalyzeWithExistingThumbnail_PreservesThumbnailAndPage() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		var pdf = Path.Combine(this._tempDir, "picked_page.pdf");
		await File.WriteAllBytesAsync(pdf, [1, 2, 3]);

		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdf, 300, null, 1))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2, 3], null));
		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync(pdf))
			.ReturnsAsync(new PdfProperties { PageCount = 12, Width = 720, Height = 1080 });

		var op = new PdfMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<PdfMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			pdfDocMock.Object,
			this._config);

		var registered = await op.RegisterMediaItemAsync(pdf);
		registered.ShouldNotBeNull();
		var originalThumb = registered.ThumbnailFileName.ShouldNotBeNull();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var entity = await db.MediaItems.Include(x => x.PdfFile).SingleAsync(x => x.MediaItemId == registered.MediaItemId);
			entity.ThumbnailSize = 240;
			entity.LargeThumbnailSize = 960;
			entity.IsAutoGeneratedThumbnail = false;
			entity.PdfFile!.ThumbnailPage = 3;
			await db.SaveChangesAsync();
		}

		pdfDocMock.Invocations.Clear();
		this._filePathService.Invocations.Clear();

		var reanalyzed = await op.ReanalyzeMediaItemAsync(registered.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.Width.ShouldBe(720);
		reanalyzed.Height.ShouldBe(1080);
		reanalyzed.Metadata.ShouldNotBeNull();
		reanalyzed.Metadata.Entries.ShouldContain(e => e.Key == "PageCount" && e.Value == "12");
		reanalyzed.ThumbnailFileName.ShouldBe(originalThumb);
		reanalyzed.ThumbnailSize.ShouldBe(240);
		reanalyzed.LargeThumbnailSize.ShouldBe(960);
		reanalyzed.IsAutoGeneratedThumbnail.ShouldBeFalse();
		reanalyzed.PdfFile.ShouldNotBeNull();
		reanalyzed.PdfFile.ThumbnailPage.ShouldBe(3);
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<int>()), Times.Never);
		this._filePathService.Verify(x => x.DeleteThumbnailFiles(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
	}

	/// <summary>
	/// <see cref="PdfBulkThumbnailConfigViewModel"/>、<see cref="ArchiveBulkThumbnailConfigViewModel"/>、
	/// <see cref="ImageBulkThumbnailConfigViewModel"/> および <see cref="BulkThumbnailConfigViewModelBase"/> の一括生成動作を検証します。
	/// </summary>
	[Fact]
	public async Task BulkThumbnailConfigViewModels_ApplyToAsync_GeneratesAndPersistsExpectedThumbnails() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		var pdfPath = Path.Combine(this._tempDir, "bulk.pdf");
		var imgPath = Path.Combine(this._tempDir, "bulk.jpg");
		var zipWithImages = CreateTestZip(
			Path.Combine(this._tempDir, "imgs.zip"),
			("readme.txt", [1, 2, 3]),
			("01.jpg", CreateJpegBytes(1000, 500)),
			("02.jpg", CreateJpegBytes(1600, 900)));
		var emptyZip = CreateTestZip(Path.Combine(this._tempDir, "empty.zip"), ("note.txt", [1]));
		await File.WriteAllBytesAsync(imgPath, CreateJpegBytes(1200, 800));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 101, MediaType = MediaType.Pdf, DirectoryPath = this._tempDir, FilePath = pdfPath, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 102, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = zipWithImages, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 103, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = emptyZip, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 104, MediaType = MediaType.Image, DirectoryPath = this._tempDir, FilePath = imgPath, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		// 1. PdfBulkThumbnailConfigViewModel
		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 300, 1920, 1))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2], [3, 4]));
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 300, null, 2))
			.ReturnsAsync(new ThumbnailGenerationResult([5, 6], null));

		var pdfModel = new TestFileModel { Id = 101, MediaType = MediaType.Pdf, DirectoryPath = this._tempDir, FilePath = pdfPath, ThumbnailSize = 300 };
		var pdfTarget = new Mock<IMediaItemViewModel>();
		pdfTarget.SetupGet(x => x.FileModel).Returns(pdfModel);
		pdfTarget.SetupGet(x => x.FilePath).Returns(pdfPath);

		using var pdfBulkVm = new PdfBulkThumbnailConfigViewModel(pdfDocMock.Object, this._basePickerModel, this._config);
		pdfBulkVm.MediaType.ShouldBe(MediaType.Pdf);
		pdfBulkVm.PageNumber.Value = 0; // 1 にクランプされること
		await pdfBulkVm.ApplyToAsync(pdfTarget.Object, CancellationToken.None);
		pdfModel.LargeThumbnailSize.ShouldBe(1920);
		// サムネイルにしたページ（クランプ後の 1）が記録されること
		pdfModel.ThumbnailPage.ShouldBe(1);
		pdfTarget.Verify(x => x.RefreshThumbnail(), Times.Once);

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		pdfBulkVm.PageNumber.Value = 2;
		await pdfBulkVm.ApplyToAsync(pdfTarget.Object, CancellationToken.None);
		pdfModel.LargeThumbnailSize.ShouldBeNull();
		pdfModel.ThumbnailPage.ShouldBe(2);

		using (var cts = new CancellationTokenSource()) {
			await cts.CancelAsync();
			await Should.ThrowAsync<OperationCanceledException>(() => pdfBulkVm.ApplyToAsync(pdfTarget.Object, cts.Token));
		}

		// 2. ArchiveBulkThumbnailConfigViewModel
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));

		var archiveOp = new ArchiveMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<ArchiveMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			this._serviceProvider,
			this._config);

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		var archiveModel = new TestFileModel { Id = 102, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = zipWithImages, ThumbnailSize = 300 };
		var archiveTarget = new Mock<IMediaItemViewModel>();
		archiveTarget.SetupGet(x => x.FileModel).Returns(archiveModel);
		archiveTarget.SetupGet(x => x.FilePath).Returns(zipWithImages);

		using var archiveBulkVm = new ArchiveBulkThumbnailConfigViewModel(archiveOp, typeService.Object, this._basePickerModel, this._config);
		archiveBulkVm.MediaType.ShouldBe(MediaType.Archive);
		archiveBulkVm.EntryIndex.Value = 2;
		await archiveBulkVm.ApplyToAsync(archiveTarget.Object, CancellationToken.None);
		archiveModel.LargeThumbnailSize.ShouldBe(1920);
		// 画像の 2 番目（自然順）のエントリ名が記録されること
		archiveModel.ThumbnailEntry.ShouldBe("02.jpg");
		archiveTarget.Verify(x => x.RefreshThumbnail(), Times.Once);

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		await archiveBulkVm.ApplyToAsync(archiveTarget.Object, CancellationToken.None);
		archiveModel.LargeThumbnailSize.ShouldBeNull();

		// 画像なし ZIP は result == null でスキップ
		var emptyModel = new TestFileModel { Id = 103, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = emptyZip, ThumbnailSize = 300 };
		var emptyTarget = new Mock<IMediaItemViewModel>();
		emptyTarget.SetupGet(x => x.FileModel).Returns(emptyModel);
		emptyTarget.SetupGet(x => x.FilePath).Returns(emptyZip);
		await archiveBulkVm.ApplyToAsync(emptyTarget.Object, CancellationToken.None);
		emptyTarget.Verify(x => x.RefreshThumbnail(), Times.Never);
		emptyModel.ThumbnailEntry.ShouldBeNull();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.PdfFiles.SingleAsync(x => x.MediaItemId == 101)).ThumbnailPage.ShouldBe(2);
			(await db.ArchiveFiles.SingleAsync(x => x.MediaItemId == 102)).ThumbnailEntry.ShouldBe("02.jpg");
			(await db.ArchiveFiles.AnyAsync(x => x.MediaItemId == 103)).ShouldBeFalse();
		}

		// 3. ImageBulkThumbnailConfigViewModel
		var imageOp = new ImageMediaItemOperator(
			this._filePathService.Object,
			this._config,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			new Mock<ILogger<ImageMediaItemOperator>>().Object);

		var imgModel = new TestFileModel { Id = 104, MediaType = MediaType.Image, DirectoryPath = this._tempDir, FilePath = imgPath, ThumbnailSize = 300 };
		var imgTarget = new Mock<IMediaItemViewModel>();
		imgTarget.SetupGet(x => x.FileModel).Returns(imgModel);
		imgTarget.SetupGet(x => x.FilePath).Returns(imgPath);

		using var imageBulkVm = new ImageBulkThumbnailConfigViewModel(imageOp, this._basePickerModel, this._config);
		imageBulkVm.MediaType.ShouldBe(MediaType.Image);
		await imageBulkVm.ApplyToAsync(imgTarget.Object, CancellationToken.None);
		imgModel.LargeThumbnailSize.ShouldBeNull();
		imgTarget.Verify(x => x.RefreshThumbnail(), Times.Once);
	}

	/// <summary>
	/// 今と同じ方法での作り直し（<see cref="BulkThumbnailConfigViewModelBase.ApplyCurrentMethodAsync"/>）が、
	/// 記録したページ・エントリで作り直し、記録がない場合は既定の方法で作るか（別の画像ファイルを指定したものは）スキップすることを検証します。
	/// </summary>
	[Fact]
	public async Task BulkThumbnailConfigViewModels_ApplyCurrentMethodAsync_UsesRecordedSourceAndSkipsExternalImages() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 200;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		var pdfPath = Path.Combine(this._tempDir, "current.pdf");
		var zipPath = CreateTestZip(
			Path.Combine(this._tempDir, "current.zip"),
			("01.jpg", CreateJpegBytes(400, 300)),
			("02.jpg", CreateJpegBytes(300, 400)));
		var imgPath = Path.Combine(this._tempDir, "current.jpg");
		await File.WriteAllBytesAsync(imgPath, CreateJpegBytes(640, 480));
		var existingThumb = Path.Combine(this._tempDir, "existing.jpg");

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			for (var id = 201; id <= 210; id++) {
				var mediaType = id switch {
					<= 204 => MediaType.Pdf,
					<= 208 => MediaType.Archive,
					_ => MediaType.Image
				};
				var filePath = mediaType switch {
					MediaType.Pdf => pdfPath,
					MediaType.Archive => zipPath,
					_ => imgPath
				};
				// DB の FilePath は一意制約があるため ID ごとに変える（処理はモデル側のパスで行う）
				db.MediaItems.Add(new MediaItem { MediaItemId = id, MediaType = mediaType, DirectoryPath = this._tempDir, FilePath = $"{filePath}#{id}", ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false, IsAutoGeneratedThumbnail = true });
			}
			await db.SaveChangesAsync();
		}

		(TestFileModel Model, Mock<IMediaItemViewModel> Target) CreateTarget(long id, MediaType mediaType, string filePath, bool isAuto, string? thumbnailPath, int? page = null, string? entry = null) {
			var model = new TestFileModel { Id = id, MediaType = mediaType, DirectoryPath = this._tempDir, FilePath = filePath, ThumbnailSize = 300, ThumbnailFilePath = thumbnailPath, ThumbnailPage = page, ThumbnailEntry = entry };
			model.IsAutoGeneratedThumbnail = isAuto;
			var target = new Mock<IMediaItemViewModel>();
			target.SetupGet(x => x.FileModel).Returns(model);
			target.SetupGet(x => x.FilePath).Returns(filePath);
			return (model, target);
		}

		// 1. PDF
		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 200, null, It.IsAny<int>()))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2], null));
		using var pdfBulkVm = new PdfBulkThumbnailConfigViewModel(pdfDocMock.Object, this._basePickerModel, this._config);
		pdfBulkVm.PageNumber.Value = 5; // 今と同じ方法では設定の値を使わないこと

		// 選んだページの記録がある → そのページで作り直し、既定の方法でないことを引き継ぐ
		var pickedPdf = CreateTarget(201, MediaType.Pdf, pdfPath, false, existingThumb, page: 3);
		(await pdfBulkVm.ApplyCurrentMethodAsync(pickedPdf.Target.Object, CancellationToken.None)).ShouldBeTrue();
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(pdfPath, 200, null, 3), Times.Once);
		pickedPdf.Model.ThumbnailPage.ShouldBe(3);
		pickedPdf.Model.ThumbnailSize.ShouldBe(200);
		pickedPdf.Model.IsAutoGeneratedThumbnail.ShouldBeFalse();
		pickedPdf.Target.Verify(x => x.RefreshThumbnail(), Times.Once);

		// 別の画像ファイルを指定したサムネイル → 作り直さない
		var externalPdf = CreateTarget(202, MediaType.Pdf, pdfPath, false, existingThumb);
		(await pdfBulkVm.ApplyCurrentMethodAsync(externalPdf.Target.Object, CancellationToken.None)).ShouldBeFalse();
		externalPdf.Model.ThumbnailSize.ShouldBe(300);
		externalPdf.Target.Verify(x => x.RefreshThumbnail(), Times.Never);

		// 記録はないが既定の方法で作ったサムネイル → 登録時と同じ 1 ページ目
		var autoPdf = CreateTarget(203, MediaType.Pdf, pdfPath, true, existingThumb);
		(await pdfBulkVm.ApplyCurrentMethodAsync(autoPdf.Target.Object, CancellationToken.None)).ShouldBeTrue();
		autoPdf.Model.ThumbnailPage.ShouldBe(PdfMediaItemOperator.DefaultThumbnailPage);
		autoPdf.Model.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// サムネイルがまだない → 既定の方法で作る
		var noThumbPdf = CreateTarget(204, MediaType.Pdf, pdfPath, false, null);
		(await pdfBulkVm.ApplyCurrentMethodAsync(noThumbPdf.Target.Object, CancellationToken.None)).ShouldBeTrue();
		noThumbPdf.Model.ThumbnailPage.ShouldBe(PdfMediaItemOperator.DefaultThumbnailPage);
		noThumbPdf.Model.IsAutoGeneratedThumbnail.ShouldBeTrue();
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(pdfPath, 200, null, 5), Times.Never);

		// 2. アーカイブ
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
		var archiveOp = new ArchiveMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<ArchiveMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			this._serviceProvider,
			this._config);
		using var archiveBulkVm = new ArchiveBulkThumbnailConfigViewModel(archiveOp, typeService.Object, this._basePickerModel, this._config);
		archiveBulkVm.EntryIndex.Value = 1;

		var pickedArchive = CreateTarget(205, MediaType.Archive, zipPath, false, existingThumb, entry: "02.jpg");
		(await archiveBulkVm.ApplyCurrentMethodAsync(pickedArchive.Target.Object, CancellationToken.None)).ShouldBeTrue();
		pickedArchive.Model.ThumbnailEntry.ShouldBe("02.jpg");
		pickedArchive.Model.IsAutoGeneratedThumbnail.ShouldBeFalse();

		// 記録したエントリがなくなっている → 別の画像に変えず作り直さない
		var missingArchive = CreateTarget(206, MediaType.Archive, zipPath, false, existingThumb, entry: "missing.jpg");
		(await archiveBulkVm.ApplyCurrentMethodAsync(missingArchive.Target.Object, CancellationToken.None)).ShouldBeFalse();
		missingArchive.Model.ThumbnailEntry.ShouldBe("missing.jpg");
		missingArchive.Target.Verify(x => x.RefreshThumbnail(), Times.Never);

		var externalArchive = CreateTarget(207, MediaType.Archive, zipPath, false, existingThumb);
		(await archiveBulkVm.ApplyCurrentMethodAsync(externalArchive.Target.Object, CancellationToken.None)).ShouldBeFalse();
		externalArchive.Model.ThumbnailEntry.ShouldBeNull();

		var autoArchive = CreateTarget(208, MediaType.Archive, zipPath, true, existingThumb);
		(await archiveBulkVm.ApplyCurrentMethodAsync(autoArchive.Target.Object, CancellationToken.None)).ShouldBeTrue();
		autoArchive.Model.ThumbnailEntry.ShouldBe("01.jpg");
		autoArchive.Model.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// 3. 画像は常に元ファイルから作り、既定の方法として記録する
		var imageOp = new ImageMediaItemOperator(
			this._filePathService.Object,
			this._config,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			new Mock<ILogger<ImageMediaItemOperator>>().Object);
		using var imageBulkVm = new ImageBulkThumbnailConfigViewModel(imageOp, this._basePickerModel, this._config);
		var image = CreateTarget(209, MediaType.Image, imgPath, false, existingThumb);
		(await imageBulkVm.ApplyCurrentMethodAsync(image.Target.Object, CancellationToken.None)).ShouldBeTrue();
		image.Model.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// 設定の値で作り直した場合は、ユーザーが選んだ方法として記録する
		var configPdf = CreateTarget(210, MediaType.Pdf, pdfPath, true, existingThumb);
		pdfBulkVm.PageNumber.Value = 2;
		await pdfBulkVm.ApplyToAsync(configPdf.Target.Object, CancellationToken.None);
		configPdf.Model.IsAutoGeneratedThumbnail.ShouldBeFalse();

		using (var cts = new CancellationTokenSource()) {
			await cts.CancelAsync();
			await Should.ThrowAsync<OperationCanceledException>(() => pdfBulkVm.ApplyCurrentMethodAsync(pickedPdf.Target.Object, cts.Token));
		}

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var flags = await db.MediaItems.Where(x => x.MediaItemId >= 201).ToDictionaryAsync(x => x.MediaItemId, x => x.IsAutoGeneratedThumbnail);
			flags[201].ShouldBeFalse();
			flags[203].ShouldBeTrue();
			flags[205].ShouldBeFalse();
			flags[209].ShouldBeTrue();
			flags[210].ShouldBeFalse();
			// スキップしたアイテムは変更しない
			flags[202].ShouldBeTrue();
			(await db.PdfFiles.SingleAsync(x => x.MediaItemId == 201)).ThumbnailPage.ShouldBe(3);
			(await db.ArchiveFiles.SingleAsync(x => x.MediaItemId == 208)).ThumbnailEntry.ShouldBe("01.jpg");
		}
	}

	/// <summary>
	/// <see cref="PdfThumbnailPickerViewModel"/> と <see cref="ArchiveThumbnailPickerViewModel"/> の
	/// 再生成・例外ハンドリング・エントリ一覧ロードを検証します。
	/// </summary>
	[Fact]
	public async Task PdfAndArchiveThumbnailPickerViewModels_RecreateAndHandleErrors() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		var pdfPath = Path.Combine(this._tempDir, "pick.pdf");
		var zipPath = CreateTestZip(
			Path.Combine(this._tempDir, "pick.zip"),
			("skip.txt", [1]),
			("cover.jpg", CreateJpegBytes(1200, 800)));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 201, MediaType = MediaType.Pdf, DirectoryPath = this._tempDir, FilePath = pdfPath, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 202, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = zipPath, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		// 1. PdfThumbnailPickerViewModel
		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 300, 1920, 1))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2], [3, 4]));
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 300, null, 3))
			.ReturnsAsync(new ThumbnailGenerationResult([5, 6], null));
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 300, null, 99))
			.ThrowsAsync(new InvalidOperationException("bad page"));

		var pdfFileModel = new TestFileModel { Id = 201, MediaType = MediaType.Pdf, DirectoryPath = this._tempDir, FilePath = pdfPath, ThumbnailSize = 300 };
		var pdfItemVm = new Mock<IMediaItemViewModel>();
		pdfItemVm.SetupGet(x => x.FileModel).Returns(pdfFileModel);
		pdfItemVm.SetupGet(x => x.FilePath).Returns(pdfPath);
		pdfItemVm.SetupGet(x => x.MediaType).Returns(MediaType.Pdf);

		using var pdfPicker = new PdfThumbnailPickerViewModel(
			this._basePickerModel,
			pdfDocMock.Object,
			new Mock<ILogger<PdfThumbnailPickerViewModel>>().Object,
			new Mock<IFilePickerService>().Object,
			this._config);

		// Load 前は何もしない
		await pdfPicker.RecreateThumbnailAsync();
		pdfPicker.CandidateThumbnail.Value.ShouldBeNull();

		// GetPdfPropertiesAsync が null の場合は安全にフォールバックされること
		await pdfPicker.LoadAsync(pdfItemVm.Object);
		pdfPicker.HasPageCount.Value.ShouldBeFalse();
		pdfPicker.PageCount.Value.ShouldBe(0);
		pdfPicker.MaxPageNumber.Value.ShouldBe(int.MaxValue);

		// GetPdfPropertiesAsync が有効なページ数を返す場合は設定されること
		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync(pdfPath))
			.ReturnsAsync(new PdfProperties { PageCount = 15, Width = 800, Height = 1200 });
		await pdfPicker.LoadAsync(pdfItemVm.Object);
		pdfPicker.HasPageCount.Value.ShouldBeTrue();
		pdfPicker.PageCount.Value.ShouldBe(15);
		pdfPicker.MaxPageNumber.Value.ShouldBe(15);

		// GetPdfPropertiesAsync が例外を投げた場合は安全にフォールバックされること
		pdfDocMock.Setup(x => x.GetPdfPropertiesAsync(pdfPath))
			.ThrowsAsync(new InvalidOperationException("failed to read props"));
		await pdfPicker.LoadAsync(pdfItemVm.Object);
		pdfPicker.HasPageCount.Value.ShouldBeFalse();
		pdfPicker.PageCount.Value.ShouldBe(0);
		pdfPicker.MaxPageNumber.Value.ShouldBe(int.MaxValue);

		await pdfPicker.RecreateThumbnailAsync();
		pdfPicker.CandidateThumbnail.Value.ShouldBe([3, 4]);
		await pdfPicker.SaveAsync();
		pdfFileModel.LargeThumbnailSize.ShouldBe(1920);
		File.ReadAllBytes(pdfFileModel.ThumbnailFilePath!).ShouldBe([1, 2]);
		File.ReadAllBytes(pdfFileModel.LargeThumbnailFilePath!).ShouldBe([3, 4]);
		pdfPicker.OriginalThumbnail.Value.ShouldBe([3, 4]);

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		pdfPicker.PageNumber.Value = 3;
		await pdfPicker.RecreateThumbnailAsync();
		pdfPicker.CandidateThumbnail.Value.ShouldBe([5, 6]);

		// 例外時は CandidateThumbnail がクリアされること
		pdfPicker.HasError.Value.ShouldBeFalse();
		pdfPicker.PageNumber.Value = 99;
		await pdfPicker.RecreateThumbnailAsync();
		pdfPicker.CandidateThumbnail.Value.ShouldBeNull();
		pdfPicker.HasError.Value.ShouldBeTrue();

		// 2. ArchiveThumbnailPickerViewModel
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));

		var archiveOp = new ArchiveMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<ArchiveMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			this._serviceProvider,
			this._config);

		var archiveFileModel = new TestFileModel { Id = 202, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = zipPath, ThumbnailSize = 300 };
		var archiveItemVm = new Mock<IMediaItemViewModel>();
		archiveItemVm.SetupGet(x => x.FileModel).Returns(archiveFileModel);
		archiveItemVm.SetupGet(x => x.FilePath).Returns(zipPath);
		archiveItemVm.SetupGet(x => x.MediaType).Returns(MediaType.Archive);

		using var archivePicker = new ArchiveThumbnailPickerViewModel(
			this._basePickerModel,
			archiveOp,
			typeService.Object,
			new Mock<ILogger<ArchiveThumbnailPickerViewModel>>().Object,
			new Mock<IFilePickerService>().Object,
			this._config);

		// Load 前は何もしない
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldBeNull();

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		await archivePicker.LoadAsync(archiveItemVm.Object);
		archivePicker.EntryCount.Value.ShouldBe(1);
		archivePicker.HasEntries.Value.ShouldBeTrue();
		var entries = (IList<string>)archivePicker.Entries;
		entries.Count.ShouldBe(1);
		entries[0].ShouldBe("cover.jpg");

		// SelectedEntry 変更で自動生成
		var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var seenBusy = false;
		using var sub = archivePicker.IsBusy.Skip(1).Subscribe(busy => {
			if (busy) {
				seenBusy = true;
			} else if (seenBusy) {
				tcs.TrySetResult();
			}
		});
		archivePicker.SelectedEntry.Value = "cover.jpg";
		await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
		archivePicker.CandidateThumbnail.Value.ShouldNotBeNull();
		await archivePicker.SaveAsync();
		archiveFileModel.LargeThumbnailSize.ShouldBe(1920);

		// CreateLargeThumbnail OFF + 存在しないエントリ + FileName null + 破損ファイル
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldNotBeNull();

		archivePicker.FileName.Value = "missing.jpg";
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldBeNull();

		archivePicker.SelectedEntry.Value = null;
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldBeNull();

		// 破損 ZIP 例外時はログ出力してクリア
		var brokenZip = Path.Combine(this._tempDir, "broken.zip");
		await File.WriteAllBytesAsync(brokenZip, [1, 2, 3]);
		archiveFileModel.FilePath = brokenZip;
		archivePicker.FileName.Value = "cover.jpg";
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldBeNull();
		archivePicker.HasError.Value.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="ArchiveThumbnailPickerViewModel.LoadAsync"/> が ZIP 内の画像エントリを自然順で読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task ArchiveThumbnailPickerViewModel_LoadAsync_LoadsEntriesInNaturalOrder() {
		var zipPath = CreateTestZip(
			Path.Combine(this._tempDir, "natural_picker.zip"),
			("m1.jpg", CreateJpegBytes(100, 100)),
			("m10.jpg", CreateJpegBytes(100, 100)),
			("m2.jpg", CreateJpegBytes(100, 100)));

		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));

		var archiveOp = new ArchiveMediaItemOperator(
			this._filePathService.Object,
			new Mock<ILogger<ArchiveMediaItemOperator>>().Object,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			this._serviceProvider,
			this._config);

		var archiveFileModel = new TestFileModel { Id = 203, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = zipPath, ThumbnailSize = 300 };
		var archiveItemVm = new Mock<IMediaItemViewModel>();
		archiveItemVm.SetupGet(x => x.FileModel).Returns(archiveFileModel);
		archiveItemVm.SetupGet(x => x.FilePath).Returns(zipPath);
		archiveItemVm.SetupGet(x => x.MediaType).Returns(MediaType.Archive);

		using var archivePicker = new ArchiveThumbnailPickerViewModel(
			this._basePickerModel,
			archiveOp,
			typeService.Object,
			new Mock<ILogger<ArchiveThumbnailPickerViewModel>>().Object,
			new Mock<IFilePickerService>().Object,
			this._config);

		await archivePicker.LoadAsync(archiveItemVm.Object);

		archivePicker.EntryCount.Value.ShouldBe(3);
		((IList<string>)archivePicker.Entries).ShouldBe(["m1.jpg", "m2.jpg", "m10.jpg"]);
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			var previous = Current;
			SetSynchronizationContext(this);
			try {
				d(state);
			} finally {
				SetSynchronizationContext(previous);
			}
		}

		public override void Send(SendOrPostCallback d, object? state) {
			var previous = Current;
			SetSynchronizationContext(this);
			try {
				d(state);
			} finally {
				SetSynchronizationContext(previous);
			}
		}
	}
}