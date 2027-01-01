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
/// および PDF・アーカイブ・画像の <c>*BulkThumbnailConfigViewModel</c> と <c>*ThumbnailRegenerator</c> の単体テスト。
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

		this._dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		this._dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		this._filePathService = new Mock<IFilePathService>();
		this._filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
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
			TestFiles.DeleteDirectory(this._tempDir);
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
		reanalyzed.ThumbnailFileName.ShouldNotBeNull();
		reanalyzed.PdfFile.ShouldNotBeNull().ThumbnailPage.ShouldBe(1);
		reanalyzed.Metadata.ShouldNotBeNull();
		reanalyzed.Metadata.Entries.ShouldContain(e => e.Key == "PageCount" && e.Value == "5");
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(pdf, 300, null, 1), Times.Exactly(2));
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
	/// <see cref="PdfThumbnailRegenerator"/>、<see cref="ArchiveThumbnailRegenerator"/>、<see cref="ImageThumbnailRegenerator"/> が、
	/// 画面の設定値（<see cref="BulkThumbnailConfigViewModelBase.CreateSettings"/>）に従って作り直し、保存することを検証します。
	/// </summary>
	[Fact]
	public async Task ThumbnailRegenerators_WithSettings_GenerateAndPersistExpectedThumbnails() {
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

		using var pdfBulkVm = new PdfBulkThumbnailConfigViewModel();
		var pdfRegenerator = new PdfThumbnailRegenerator(pdfDocMock.Object, this._basePickerModel, this._config);
		pdfBulkVm.MediaType.ShouldBe(MediaType.Pdf);
		pdfRegenerator.MediaType.ShouldBe(MediaType.Pdf);
		pdfBulkVm.PageNumber.Value = 0; // 1 にクランプされること
		(await pdfRegenerator.RegenerateAsync(pdfModel, pdfBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		pdfModel.LargeThumbnailSize.ShouldBe(1920);
		// サムネイルにしたページ（クランプ後の 1）が記録されること
		pdfModel.ThumbnailPage.ShouldBe(1);

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		pdfBulkVm.PageNumber.Value = 2;
		(await pdfRegenerator.RegenerateAsync(pdfModel, pdfBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		pdfModel.LargeThumbnailSize.ShouldBeNull();
		pdfModel.ThumbnailPage.ShouldBe(2);

		using (var cts = new CancellationTokenSource()) {
			await cts.CancelAsync();
			await Should.ThrowAsync<OperationCanceledException>(() => pdfRegenerator.RegenerateAsync(pdfModel, pdfBulkVm.CreateSettings(), cts.Token));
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

		using var archiveBulkVm = new ArchiveBulkThumbnailConfigViewModel();
		var archiveRegenerator = new ArchiveThumbnailRegenerator(archiveOp, typeService.Object, this._basePickerModel, this._config);
		archiveBulkVm.MediaType.ShouldBe(MediaType.Archive);
		archiveRegenerator.MediaType.ShouldBe(MediaType.Archive);
		archiveBulkVm.EntryIndex.Value = 2;
		(await archiveRegenerator.RegenerateAsync(archiveModel, archiveBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		archiveModel.LargeThumbnailSize.ShouldBe(1920);
		// 画像の 2 番目（自然順）のエントリ名が記録されること
		archiveModel.ThumbnailEntry.ShouldBe("02.jpg");

		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		(await archiveRegenerator.RegenerateAsync(archiveModel, archiveBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		archiveModel.LargeThumbnailSize.ShouldBeNull();

		// 画像なし ZIP は result == null でスキップ
		var emptyModel = new TestFileModel { Id = 103, MediaType = MediaType.Archive, DirectoryPath = this._tempDir, FilePath = emptyZip, ThumbnailSize = 300 };
		(await archiveRegenerator.RegenerateAsync(emptyModel, archiveBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeFalse();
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

		using var imageBulkVm = new ImageBulkThumbnailConfigViewModel();
		var imageRegenerator = new ImageThumbnailRegenerator(imageOp, this._basePickerModel, this._config);
		imageBulkVm.MediaType.ShouldBe(MediaType.Image);
		imageRegenerator.MediaType.ShouldBe(MediaType.Image);
		(await imageRegenerator.RegenerateAsync(imgModel, imageBulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		imgModel.LargeThumbnailSize.ShouldBeNull();
	}

	/// <summary>
	/// 一括のランダムが、PDF では今のページ以外のページから、アーカイブでは今の画像以外の画像から選んで作り直し、選んだ位置を記録することを検証します。
	/// 1 件しかない場合はそれから作り、画像のないアーカイブは作り直さず、ページ数を読めない PDF は失敗にします。
	/// </summary>
	[Fact]
	public async Task ThumbnailRegenerators_WithRandom_PickOtherPageAndEntry() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 200;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var pdfPath = Path.Combine(this._tempDir, "random.pdf");
		var zipPath = CreateTestZip(
			Path.Combine(this._tempDir, "random.zip"),
			("readme.txt", [1]),
			("01.jpg", CreateJpegBytes(40, 30)),
			("02.jpg", CreateJpegBytes(40, 30)),
			("03.jpg", CreateJpegBytes(40, 30)));
		var singleZip = CreateTestZip(Path.Combine(this._tempDir, "single.zip"), ("only.jpg", CreateJpegBytes(40, 30)));
		var emptyZip = CreateTestZip(Path.Combine(this._tempDir, "no-image.zip"), ("note.txt", [1]));
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				TestMediaItems.Create(301, pdfPath, MediaType.Pdf),
				TestMediaItems.Create(302, zipPath, MediaType.Archive),
				TestMediaItems.Create(303, singleZip, MediaType.Archive));
			await db.SaveChangesAsync();
		}

		var pdfDocument = new Mock<IPdfDocumentOperator>();
		pdfDocument.Setup(x => x.GetPdfPropertiesAsync(pdfPath)).ReturnsAsync(new PdfProperties { PageCount = 3 });
		pdfDocument.Setup(x => x.CreateThumbnailsAsync(pdfPath, 200, null, It.IsInRange(1, 3, Moq.Range.Inclusive))).ReturnsAsync(new ThumbnailGenerationResult([1], null));
		var pdfRegenerator = new PdfThumbnailRegenerator(pdfDocument.Object, this._basePickerModel, this._config, new Random(1));
		var pdf = new TestFileModel { Id = 301, MediaType = MediaType.Pdf, FilePath = pdfPath, ThumbnailPage = 2, IsAutoGeneratedThumbnail = true };
		var pdfSettings = new PdfThumbnailRegenerationSettings(2, IsRandom: true);
		var pages = new List<int?> { pdf.ThumbnailPage };
		for (var i = 0; i < 20; i++) {
			(await pdfRegenerator.RegenerateAsync(pdf, pdfSettings, CancellationToken.None)).ShouldBeTrue();
			pdf.ThumbnailPage.ShouldNotBe(pages[^1]);
			pages.Add(pdf.ThumbnailPage);
		}
		pages.Distinct().ShouldBe([1, 2, 3], ignoreOrder: true);
		pdf.IsAutoGeneratedThumbnail.ShouldBeFalse();

		pdfDocument.Setup(x => x.GetPdfPropertiesAsync(pdfPath)).ThrowsAsync(new InvalidOperationException("unreadable"));
		await Should.ThrowAsync<InvalidOperationException>(() => pdfRegenerator.RegenerateAsync(pdf, pdfSettings, CancellationToken.None));
		pdf.ThumbnailPage.ShouldBe(pages[^1]);

		var archiveRegenerator = new ArchiveThumbnailRegenerator(this.CreateArchiveOperator(), CreateJpegTypeService(), this._basePickerModel, this._config, new Random(1));
		var archive = new TestFileModel { Id = 302, MediaType = MediaType.Archive, FilePath = zipPath, ThumbnailEntry = "01.jpg", IsAutoGeneratedThumbnail = true };
		var archiveSettings = new ArchiveThumbnailRegenerationSettings(1, IsRandom: true);
		var entries = new List<string?> { archive.ThumbnailEntry };
		for (var i = 0; i < 20; i++) {
			(await archiveRegenerator.RegenerateAsync(archive, archiveSettings, CancellationToken.None)).ShouldBeTrue();
			archive.ThumbnailEntry.ShouldNotBe(entries[^1]);
			entries.Add(archive.ThumbnailEntry);
		}
		entries.Distinct().ShouldBe(["01.jpg", "02.jpg", "03.jpg"], ignoreOrder: true);
		archive.IsAutoGeneratedThumbnail.ShouldBeFalse();

		var single = new TestFileModel { Id = 303, MediaType = MediaType.Archive, FilePath = singleZip, ThumbnailEntry = "only.jpg" };
		(await archiveRegenerator.RegenerateAsync(single, archiveSettings, CancellationToken.None)).ShouldBeTrue();
		single.ThumbnailEntry.ShouldBe("only.jpg");
		var empty = new TestFileModel { Id = 304, MediaType = MediaType.Archive, FilePath = emptyZip };
		(await archiveRegenerator.RegenerateAsync(empty, archiveSettings, CancellationToken.None)).ShouldBeFalse();
	}

	/// <summary>
	/// 個別の「ランダム」が、PDF ではページ番号の入力欄を、アーカイブでは一覧の選択を別のものに変えて候補を作り、保存すると記録することを検証します。
	/// 総ページ数が分からない場合や画像がない場合は押せません。
	/// </summary>
	[Fact]
	public async Task ThumbnailPickers_RandomThumbnailCommand_PicksOtherPageAndEntry() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 200;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var pdfPath = Path.Combine(this._tempDir, "pick-random.pdf");
		var zipPath = CreateTestZip(
			Path.Combine(this._tempDir, "pick-random.zip"),
			("01.jpg", CreateJpegBytes(40, 30)),
			("02.jpg", CreateJpegBytes(40, 30)),
			("03.jpg", CreateJpegBytes(40, 30)));
		var singleZip = CreateTestZip(Path.Combine(this._tempDir, "pick-single.zip"), ("only.jpg", CreateJpegBytes(40, 30)));
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(TestMediaItems.Create(401, pdfPath, MediaType.Pdf), TestMediaItems.Create(402, zipPath, MediaType.Archive));
			await db.SaveChangesAsync();
		}

		var pdfDocument = new Mock<IPdfDocumentOperator>();
		pdfDocument.Setup(x => x.CreateThumbnailsAsync(pdfPath, 200, null, It.IsAny<int>()))
			.Returns<string, int, int?, int>((_, _, _, page) => Task.FromResult(new ThumbnailGenerationResult([(byte)page], null)));
		using var pdfPicker = new PdfThumbnailPickerViewModel(this._basePickerModel, pdfDocument.Object, Mock.Of<ILogger<PdfThumbnailPickerViewModel>>(), Mock.Of<IFilePickerService>(), this._config, new Random(1));
		var pdf = new TestFileModel { Id = 401, MediaType = MediaType.Pdf, FilePath = pdfPath, ThumbnailPage = 2 };
		await pdfPicker.LoadAsync(CreateItemViewModel(pdf));
		pdfPicker.RandomThumbnailCommand.CanExecute().ShouldBeFalse();
		pdfDocument.Setup(x => x.GetPdfPropertiesAsync(pdfPath)).ReturnsAsync(new PdfProperties { PageCount = 3 });
		await pdfPicker.LoadAsync(CreateItemViewModel(pdf));
		for (var i = 0; i < 10; i++) {
			var previous = pdfPicker.PageNumber.Value;
			await ExecuteRandomAsync(pdfPicker.RandomThumbnailCommand, pdfPicker.IsBusy);
			pdfPicker.PageNumber.Value.ShouldBeInRange(1, 3);
			pdfPicker.PageNumber.Value.ShouldNotBe(previous);
			pdfPicker.CandidateThumbnail.Value.ShouldBe([(byte)pdfPicker.PageNumber.Value]);
		}
		pdf.ThumbnailPage.ShouldBe(2);
		await pdfPicker.SaveAsync();
		pdf.ThumbnailPage.ShouldBe(pdfPicker.PageNumber.Value);

		using var archivePicker = new ArchiveThumbnailPickerViewModel(this._basePickerModel, this.CreateArchiveOperator(), CreateJpegTypeService(), Mock.Of<ILogger<ArchiveThumbnailPickerViewModel>>(), Mock.Of<IFilePickerService>(), this._config, new Random(1));
		archivePicker.RandomThumbnailCommand.CanExecute().ShouldBeFalse();
		var archive = new TestFileModel { Id = 402, MediaType = MediaType.Archive, FilePath = zipPath };
		await archivePicker.LoadAsync(CreateItemViewModel(archive));
		for (var i = 0; i < 10; i++) {
			var previous = archivePicker.SelectedEntry.Value;
			await ExecuteRandomAsync(archivePicker.RandomThumbnailCommand, archivePicker.IsBusy);
			archivePicker.SelectedEntry.Value.ShouldNotBeNull();
			archivePicker.SelectedEntry.Value.ShouldNotBe(previous);
			archivePicker.FileName.Value.ShouldBe(archivePicker.SelectedEntry.Value);
			archivePicker.CandidateThumbnail.Value.ShouldNotBeNull();
		}
		archive.ThumbnailEntry.ShouldBeNull();
		await archivePicker.SaveAsync();
		archive.ThumbnailEntry.ShouldBe(archivePicker.SelectedEntry.Value);

		// 画像が 1 件だけなら、選ばれている画像から作る。入力欄を書き換えていても、その画像に戻す
		var single = new TestFileModel { Id = 403, MediaType = MediaType.Archive, FilePath = singleZip };
		await archivePicker.LoadAsync(CreateItemViewModel(single));
		await ExecuteRandomAsync(archivePicker.RandomThumbnailCommand, archivePicker.IsBusy);
		archivePicker.SelectedEntry.Value.ShouldBe("only.jpg");
		archivePicker.FileName.Value = "missing.jpg";
		await archivePicker.RecreateThumbnailAsync();
		archivePicker.CandidateThumbnail.Value.ShouldBeNull();
		await ExecuteRandomAsync(archivePicker.RandomThumbnailCommand, archivePicker.IsBusy);
		archivePicker.FileName.Value.ShouldBe("only.jpg");
		archivePicker.CandidateThumbnail.Value.ShouldNotBeNull();
	}

	/// <summary>
	/// 「ランダム」を実行し、候補の作成が終わるまで待ちます。
	/// </summary>
	/// <param name="command">ランダムのコマンド。</param>
	/// <param name="isBusy">処理中かどうか。</param>
	private static async Task ExecuteRandomAsync(ReactiveCommand command, BindableReactiveProperty<bool> isBusy) {
		command.CanExecute().ShouldBeTrue();
		var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var seenBusy = false;
		using var subscription = isBusy.Skip(1).Subscribe(busy => {
			if (busy) {
				seenBusy = true;
			} else if (seenBusy) {
				finished.TrySetResult();
			}
		});
		command.Execute(Unit.Default);
		await finished.Task.WaitAsync(TestTimeouts.Wait);
	}

	private ArchiveMediaItemOperator CreateArchiveOperator() {
		return new ArchiveMediaItemOperator(
			this._filePathService.Object,
			Mock.Of<ILogger<ArchiveMediaItemOperator>>(),
			this._dbFactory.Object,
			Mock.Of<IFileHashUpdaterService>(),
			this._coordinator.Object,
			this._serviceProvider,
			this._config);
	}

	private static IMediaItemTypeService CreateJpegTypeService() {
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IsTargetPath(It.IsAny<string>(), MediaType.Image))
			.Returns<string, MediaType>((name, _) => name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
		return typeService.Object;
	}

	private static IMediaItemViewModel CreateItemViewModel(TestFileModel model) {
		return Mock.Of<IMediaItemViewModel>(x => x.FileModel == model && x.FilePath == model.FilePath && x.MediaType == model.MediaType);
	}

	/// <summary>
	/// 今と同じ方法での作り直し（設定値なし）が、
	/// 記録したページ・エントリで作り直し、記録がない場合は既定の方法で作るか（別の画像ファイルを指定したものは）スキップすることを検証します。
	/// </summary>
	[Fact]
	public async Task ThumbnailRegenerators_WithoutSettings_UseRecordedSourceAndSkipExternalImages() {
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

		TestFileModel CreateTarget(long id, MediaType mediaType, string filePath, bool isAuto, string? thumbnailPath, int? page = null, string? entry = null) {
			var model = new TestFileModel { Id = id, MediaType = mediaType, DirectoryPath = this._tempDir, FilePath = filePath, ThumbnailSize = 300, ThumbnailFilePath = thumbnailPath, ThumbnailPage = page, ThumbnailEntry = entry };
			model.IsAutoGeneratedThumbnail = isAuto;
			return model;
		}

		// 1. PDF
		var pdfDocMock = new Mock<IPdfDocumentOperator>();
		pdfDocMock.Setup(x => x.CreateThumbnailsAsync(pdfPath, 200, null, It.IsAny<int>()))
			.ReturnsAsync(new ThumbnailGenerationResult([1, 2], null));
		var pdfRegenerator = new PdfThumbnailRegenerator(pdfDocMock.Object, this._basePickerModel, this._config);

		// 選んだページの記録がある → そのページで作り直し、既定の方法でないことを引き継ぐ
		var pickedPdf = CreateTarget(201, MediaType.Pdf, pdfPath, false, existingThumb, page: 3);
		(await pdfRegenerator.RegenerateAsync(pickedPdf, null, CancellationToken.None)).ShouldBeTrue();
		pdfDocMock.Verify(x => x.CreateThumbnailsAsync(pdfPath, 200, null, 3), Times.Once);
		pickedPdf.ThumbnailPage.ShouldBe(3);
		pickedPdf.ThumbnailSize.ShouldBe(200);
		pickedPdf.IsAutoGeneratedThumbnail.ShouldBeFalse();

		// 別の画像ファイルを指定したサムネイル → 作り直さない
		var externalPdf = CreateTarget(202, MediaType.Pdf, pdfPath, false, existingThumb);
		(await pdfRegenerator.RegenerateAsync(externalPdf, null, CancellationToken.None)).ShouldBeFalse();
		externalPdf.ThumbnailSize.ShouldBe(300);

		// 記録はないが既定の方法で作ったサムネイル → 登録時と同じ 1 ページ目
		var autoPdf = CreateTarget(203, MediaType.Pdf, pdfPath, true, existingThumb);
		(await pdfRegenerator.RegenerateAsync(autoPdf, null, CancellationToken.None)).ShouldBeTrue();
		autoPdf.ThumbnailPage.ShouldBe(PdfMediaItemOperator.DefaultThumbnailPage);
		autoPdf.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// サムネイルがまだない → 既定の方法で作る
		var noThumbPdf = CreateTarget(204, MediaType.Pdf, pdfPath, false, null);
		(await pdfRegenerator.RegenerateAsync(noThumbPdf, null, CancellationToken.None)).ShouldBeTrue();
		noThumbPdf.ThumbnailPage.ShouldBe(PdfMediaItemOperator.DefaultThumbnailPage);
		noThumbPdf.IsAutoGeneratedThumbnail.ShouldBeTrue();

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
		var archiveRegenerator = new ArchiveThumbnailRegenerator(archiveOp, typeService.Object, this._basePickerModel, this._config);

		var pickedArchive = CreateTarget(205, MediaType.Archive, zipPath, false, existingThumb, entry: "02.jpg");
		(await archiveRegenerator.RegenerateAsync(pickedArchive, null, CancellationToken.None)).ShouldBeTrue();
		pickedArchive.ThumbnailEntry.ShouldBe("02.jpg");
		pickedArchive.IsAutoGeneratedThumbnail.ShouldBeFalse();

		// 記録したエントリがなくなっている → 別の画像に変えず作り直さない
		var missingArchive = CreateTarget(206, MediaType.Archive, zipPath, false, existingThumb, entry: "missing.jpg");
		(await archiveRegenerator.RegenerateAsync(missingArchive, null, CancellationToken.None)).ShouldBeFalse();
		missingArchive.ThumbnailEntry.ShouldBe("missing.jpg");

		var externalArchive = CreateTarget(207, MediaType.Archive, zipPath, false, existingThumb);
		(await archiveRegenerator.RegenerateAsync(externalArchive, null, CancellationToken.None)).ShouldBeFalse();
		externalArchive.ThumbnailEntry.ShouldBeNull();

		var autoArchive = CreateTarget(208, MediaType.Archive, zipPath, true, existingThumb);
		(await archiveRegenerator.RegenerateAsync(autoArchive, null, CancellationToken.None)).ShouldBeTrue();
		autoArchive.ThumbnailEntry.ShouldBe("01.jpg");
		autoArchive.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// 3. 画像は常に元ファイルから作り、既定の方法として記録する
		var imageOp = new ImageMediaItemOperator(
			this._filePathService.Object,
			this._config,
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			new Mock<ILogger<ImageMediaItemOperator>>().Object);
		var imageRegenerator = new ImageThumbnailRegenerator(imageOp, this._basePickerModel, this._config);
		var image = CreateTarget(209, MediaType.Image, imgPath, false, existingThumb);
		(await imageRegenerator.RegenerateAsync(image, null, CancellationToken.None)).ShouldBeTrue();
		image.IsAutoGeneratedThumbnail.ShouldBeTrue();

		// 設定の値で作り直した場合は、ユーザーが選んだ方法として記録する
		var configPdf = CreateTarget(210, MediaType.Pdf, pdfPath, true, existingThumb);
		(await pdfRegenerator.RegenerateAsync(configPdf, new PdfThumbnailRegenerationSettings(2), CancellationToken.None)).ShouldBeTrue();
		configPdf.IsAutoGeneratedThumbnail.ShouldBeFalse();

		using (var cts = new CancellationTokenSource()) {
			await cts.CancelAsync();
			await Should.ThrowAsync<OperationCanceledException>(() => pdfRegenerator.RegenerateAsync(pickedPdf, null, cts.Token));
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
		await tcs.Task.WaitAsync(TestTimeouts.Wait);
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