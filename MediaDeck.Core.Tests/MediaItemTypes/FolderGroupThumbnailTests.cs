using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Utils;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.FolderGroup.Models;
using MediaDeck.MediaItemTypes.FolderGroup.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="FolderGroupMediaItemOperator"/>、<see cref="FolderGroupThumbnailPickerModel"/>、
/// <see cref="FolderGroupThumbnailPickerViewModel"/>、および <see cref="FolderGroupThumbnailRegenerator"/> の単体テスト。
/// </summary>
public sealed class FolderGroupThumbnailTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;
	private readonly Mock<IFilePathService> _filePathService;
	private readonly Mock<IDbContextFactory<MediaDeckDbContext>> _dbFactory;
	private readonly Mock<IDatabaseWriteCoordinator> _coordinator;
	private readonly SynchronizationContext? _previousSyncContext;

	/// <summary>
	/// テスト用の一時ディレクトリ・インメモリ SQLite・同期コンテキスト・依存モックを初期化します。
	/// </summary>
	public FolderGroupThumbnailTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());

		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_FolderGroupTests_{Guid.NewGuid():N}");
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
			.Returns<byte[]>(thumbnail => $"{Guid.NewGuid():N}{ThumbnailFileName.GetSuffix(thumbnail)}");
		this._filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.IsPathRooted(rel)
				? rel
				: Path.Combine(this._tempDir, this._config.ThumbnailConfig.ThumbnailSize.Value.ToString(), rel));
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
		using var img = new MagickImage(MagickColors.Teal, width, height);
		img.Format = MagickFormat.Jpeg;
		return img.ToByteArray();
	}

	private static (uint Width, uint Height, MagickFormat Format) Inspect(byte[] bytes) {
		using var image = new MagickImage(bytes);
		return (image.Width, image.Height, image.Format);
	}

	/// <summary>
	/// 登録したフォルダグループの、保存されている小・大サムネイルの大きさと形式を調べます。
	/// </summary>
	private ((uint, uint, MagickFormat) Small, (uint, uint, MagickFormat) Large) InspectGroupThumbnails(MediaItem group) {
		return (
			Inspect(File.ReadAllBytes(this._filePathService.Object.GetThumbnailAbsoluteFilePath(group.ThumbnailFileName!, group.ThumbnailSize))),
			Inspect(File.ReadAllBytes(this._filePathService.Object.GetLargeThumbnailAbsoluteFilePath(group.ThumbnailFileName!, group.LargeThumbnailSize!.Value))));
	}

	private FolderGroupMediaItemOperator CreateOperator() {
		return new FolderGroupMediaItemOperator(
			this._dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			this._coordinator.Object,
			this._filePathService.Object,
			this._config,
			new Mock<ILogger<FolderGroupMediaItemOperator>>().Object);
	}

	private static IMediaItemTypeService CreateMockMediaItemTypeService(Func<MediaItem, string?> largePathResolver) {
		var service = new Mock<IMediaItemTypeService>();
		service.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>()))
			.Returns<IQueryable<MediaItem>>(q => q);
		service.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>()))
			.Returns<MediaItem>(record => new TestFileModel {
				Id = record.MediaItemId,
				MediaType = record.MediaType,
				DirectoryPath = record.DirectoryPath,
				FilePath = record.FilePath,
				ThumbnailSize = record.ThumbnailSize,
				ThumbnailFilePath = record.ThumbnailFileName,
				LargeThumbnailSize = record.LargeThumbnailSize,
				LargeThumbnailFilePath = largePathResolver(record)
			});
		service.Setup(x => x.CreateMediaItemViewModel(It.IsAny<IMediaItemModel>()))
			.Returns<IMediaItemModel>(model => {
				var vm = new Mock<IMediaItemViewModel>();
				vm.SetupGet(v => v.FileModel).Returns(model);
				vm.SetupGet(v => v.FilePath).Returns(model.FilePath);
				vm.SetupGet(v => v.MediaType).Returns(model.MediaType);
				return vm.Object;
			});
		return service.Object;
	}

	/// <summary>
	/// <see cref="FolderGroupMediaItemOperator.RegisterMediaItemAsync"/> が画像・動画代表アイテム・サイズ変更・
	/// 大サムネイル無効・重複・代表欠損を正しく処理することを検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupMediaItemOperator_RegisterMediaItemAsync_HandlesAllRepresentativeCases() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		var folderImg = Path.Combine(this._tempDir, "GroupImg");
		var folderVidSame = Path.Combine(this._tempDir, "GroupVidSame");
		var folderVidDiff = Path.Combine(this._tempDir, "GroupVidDiff");
		var folderVidMissingLarge = Path.Combine(this._tempDir, "GroupVidMissingLarge");
		var folderNoLarge = Path.Combine(this._tempDir, "GroupNoLarge");
		var folderMissingSmall = Path.Combine(this._tempDir, "GroupMissingSmall");
		var folderEmpty = Path.Combine(this._tempDir, "GroupEmpty");
		foreach (var dir in new[] { folderImg, folderVidSame, folderVidDiff, folderVidMissingLarge, folderNoLarge, folderMissingSmall, folderEmpty }) {
			Directory.CreateDirectory(dir);
		}

		// 代表画像ファイル・サムネイルを配置
		var repImageFile = Path.Combine(folderImg, "a.jpg");
		await File.WriteAllBytesAsync(repImageFile, CreateJpegBytes(1200, 800));
		var repImageThumbRel = @"img\small.jpg";
		var repImageThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(repImageThumbRel, 300);
		Directory.CreateDirectory(Path.GetDirectoryName(repImageThumbPath)!);
		await File.WriteAllBytesAsync(repImageThumbPath, CreateJpegBytes(300, 200));

		// 代表動画ファイル（サイズ一致 1920）
		var repVidSameThumbRel = @"vid1\small.jpg";
		var repVidSameThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(repVidSameThumbRel, 300);
		var repVidSameLargePath = this._filePathService.Object.GetLargeThumbnailAbsoluteFilePath(repVidSameThumbRel, 1920);
		Directory.CreateDirectory(Path.GetDirectoryName(repVidSameThumbPath)!);
		Directory.CreateDirectory(Path.GetDirectoryName(repVidSameLargePath)!);
		await File.WriteAllBytesAsync(repVidSameThumbPath, CreateJpegBytes(300, 200));
		await File.WriteAllBytesAsync(repVidSameLargePath, CreateJpegBytes(1920, 1080));

		// 代表動画ファイル（サイズ不一致 1600 -> 1920 リサイズ）
		var repVidDiffThumbRel = @"vid2\small.jpg";
		var repVidDiffThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(repVidDiffThumbRel, 300);
		var repVidDiffLargePath = this._filePathService.Object.GetLargeThumbnailAbsoluteFilePath(repVidDiffThumbRel, 1600);
		Directory.CreateDirectory(Path.GetDirectoryName(repVidDiffThumbPath)!);
		Directory.CreateDirectory(Path.GetDirectoryName(repVidDiffLargePath)!);
		await File.WriteAllBytesAsync(repVidDiffThumbPath, CreateJpegBytes(300, 200));
		await File.WriteAllBytesAsync(repVidDiffLargePath, CreateJpegBytes(1600, 900));

		// 代表動画（DB 上は大サムネイルありだがファイル欠損）
		var repVidMissingThumbRel = @"vid3\small.jpg";
		var repVidMissingThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(repVidMissingThumbRel, 300);
		Directory.CreateDirectory(Path.GetDirectoryName(repVidMissingThumbPath)!);
		await File.WriteAllBytesAsync(repVidMissingThumbPath, CreateJpegBytes(300, 200));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 1, MediaType = MediaType.Image, DirectoryPath = folderImg, FilePath = repImageFile, ThumbnailFileName = repImageThumbRel, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 2, MediaType = MediaType.Video, DirectoryPath = folderVidSame, FilePath = Path.Combine(folderVidSame, "v1.mp4"), ThumbnailFileName = repVidSameThumbRel, ThumbnailSize = 300, LargeThumbnailSize = 1920, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 3, MediaType = MediaType.Video, DirectoryPath = folderVidDiff, FilePath = Path.Combine(folderVidDiff, "v2.mp4"), ThumbnailFileName = repVidDiffThumbRel, ThumbnailSize = 300, LargeThumbnailSize = 1600, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 4, MediaType = MediaType.Video, DirectoryPath = folderVidMissingLarge, FilePath = Path.Combine(folderVidMissingLarge, "v3.mp4"), ThumbnailFileName = repVidMissingThumbRel, ThumbnailSize = 300, LargeThumbnailSize = 1920, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 5, MediaType = MediaType.Image, DirectoryPath = folderNoLarge, FilePath = repImageFile + "_nolarge", ThumbnailFileName = repImageThumbRel, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 6, MediaType = MediaType.Image, DirectoryPath = folderMissingSmall, FilePath = Path.Combine(folderMissingSmall, "missing.jpg"), ThumbnailFileName = @"none\missing.jpg", ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		var op = this.CreateOperator();

		// 1. 代表画像あり＋Large ON
		var imgGroup = await op.RegisterMediaItemAsync(folderImg);
		imgGroup.ShouldNotBeNull();
		imgGroup.ThumbnailFileName.ShouldNotBeNull();
		imgGroup.LargeThumbnailSize.ShouldBe(1920);
		// 画像は大きいサムネイルのコピー元がないため、小さいほうもコピーせず、大小とも元の画像から WebP で作ること
		imgGroup.ThumbnailFileName.ShouldEndWith(ThumbnailFileName.OpaqueSuffix);
		this.InspectGroupThumbnails(imgGroup).ShouldBe(((300u, 200u, MagickFormat.WebP), (1200u, 800u, MagickFormat.WebP)));
		// サムネイルに使ったアイテムをフォルダからの相対パスで記録し、既定の方法で作ったものとして扱うこと
		imgGroup.IsAutoGeneratedThumbnail.ShouldBeTrue();
		imgGroup.FolderGroupFile.ShouldNotBeNull();
		imgGroup.FolderGroupFile.ThumbnailItemPath.ShouldBe("a.jpg");

		// 重複登録は null
		(await op.RegisterMediaItemAsync(folderImg)).ShouldBeNull();

		// 配下アイテムの IsUnderFolderGroup が更新されていること
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 1)).IsUnderFolderGroup.ShouldBeTrue();
		}

		// 2. 代表動画・Large サイズ一致コピー
		var vidSameGroup = await op.RegisterMediaItemAsync(folderVidSame);
		vidSameGroup.ShouldNotBeNull();
		vidSameGroup.LargeThumbnailSize.ShouldBe(1920);
		// 以前のバージョンで作った JPEG のサムネイルも、変換せずにそのままコピーすること
		vidSameGroup.ThumbnailFileName.ShouldNotBeNull().ShouldEndWith(ThumbnailFileName.JpegSuffix);
		this.InspectGroupThumbnails(vidSameGroup).ShouldBe(((300u, 200u, MagickFormat.Jpeg), (1920u, 1080u, MagickFormat.Jpeg)));

		// 3. 代表動画・Large サイズ不一致リサイズ
		var vidDiffGroup = await op.RegisterMediaItemAsync(folderVidDiff);
		vidDiffGroup.ShouldNotBeNull();
		vidDiffGroup.LargeThumbnailSize.ShouldBe(1920);
		// 設定のサイズと違う場合は、代表の大きいサムネイルから大小とも作ること
		vidDiffGroup.ThumbnailFileName.ShouldNotBeNull().ShouldEndWith(ThumbnailFileName.OpaqueSuffix);
		this.InspectGroupThumbnails(vidDiffGroup).ShouldBe(((300u, 169u, MagickFormat.WebP), (1600u, 900u, MagickFormat.WebP)));

		// 4. 代表動画・Large ファイル欠損 -> LargeThumbnailSize は null
		var vidMissingLargeGroup = await op.RegisterMediaItemAsync(folderVidMissingLarge);
		vidMissingLargeGroup.ShouldNotBeNull();
		vidMissingLargeGroup.ThumbnailFileName.ShouldNotBeNull();
		vidMissingLargeGroup.LargeThumbnailSize.ShouldBeNull();

		// 5. CreateLargeThumbnail == false
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var noLargeGroup = await op.RegisterMediaItemAsync(folderNoLarge);
		noLargeGroup.ShouldNotBeNull();
		noLargeGroup.ThumbnailFileName.ShouldNotBeNull();
		noLargeGroup.LargeThumbnailSize.ShouldBeNull();

		// 6. 小サムネイルコピー元が存在しない場合 -> 例外吸収して ThumbnailFileName == null で登録
		var missingSmallGroup = await op.RegisterMediaItemAsync(folderMissingSmall);
		missingSmallGroup.ShouldNotBeNull();
		missingSmallGroup.ThumbnailFileName.ShouldBeNull();
		// サムネイルを作れなかった場合はアイテムを記録しない
		missingSmallGroup.FolderGroupFile!.ThumbnailItemPath.ShouldBeNull();

		// 7. 空フォルダ（代表アイテムなし）
		var emptyGroup = await op.RegisterMediaItemAsync(folderEmpty);
		emptyGroup.ShouldNotBeNull();
		emptyGroup.ThumbnailFileName.ShouldBeNull();
		emptyGroup.LargeThumbnailSize.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="FolderGroupThumbnailPickerModel"/> の読み込みと、フォルダ内のアイテムからのサムネイルの用意、および
	/// 例外時の安全フォールバックを検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupThumbnailPickerModel_LoadsItemsAndResolvesThumbnails() {
		var targetFolder = Path.Combine(this._tempDir, "PickerFolder");
		Directory.CreateDirectory(targetFolder);
		var validImg = Path.Combine(targetFolder, "01_img.jpg");
		var brokenImg = Path.Combine(targetFolder, "02_broken.jpg");
		var videoThumbSmall = Path.Combine(targetFolder, "thumb_small.jpg");
		var videoThumbLarge = Path.Combine(targetFolder, "thumb_large.jpg");
		await File.WriteAllBytesAsync(validImg, CreateJpegBytes(1000, 600));
		await File.WriteAllBytesAsync(brokenImg, [0x00, 0x01, 0x02]);
		await File.WriteAllBytesAsync(videoThumbSmall, CreateJpegBytes(300, 200));
		await File.WriteAllBytesAsync(videoThumbLarge, CreateJpegBytes(1920, 1080));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 10, MediaType = MediaType.Image, DirectoryPath = targetFolder, FilePath = validImg, ThumbnailFileName = videoThumbSmall, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 11, MediaType = MediaType.Video, DirectoryPath = targetFolder, FilePath = Path.Combine(targetFolder, "03_vid.mp4"), ThumbnailFileName = videoThumbSmall, ThumbnailSize = 300, LargeThumbnailSize = 1920, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 12, MediaType = MediaType.Image, DirectoryPath = Path.Combine(this._tempDir, "Other"), FilePath = Path.Combine(this._tempDir, "Other", "z.jpg"), ThumbnailFileName = null, Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		var typeService = CreateMockMediaItemTypeService(rec => rec.MediaType == MediaType.Video ? videoThumbLarge : null);
		var model = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<FolderGroupThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			typeService,
			new DatabaseWriteCoordinator());

		await model.LoadItemsInFolderAsync(targetFolder);
		model.Items.Count.ShouldBe(2);
		model.Items[0].FilePath.ShouldBe(validImg);

		var withLarge = new ThumbnailGenerationSize(300, 1920);

		// 元になるファイルがない
		model.CreateThumbnails(new TestFileModel { ThumbnailFilePath = null }, withLarge).ShouldBeNull();
		model.CreateThumbnails(new TestFileModel { ThumbnailFilePath = Path.Combine(targetFolder, "none.jpg") }, withLarge).ShouldBeNull();

		// 画像 → 元の画像から大小とも作る。大きいサムネイルが不要な場合はコピーする
		var image = new TestFileModel { MediaType = MediaType.Image, FilePath = validImg, ThumbnailFilePath = videoThumbSmall };
		var fromImage = model.CreateThumbnails(image, withLarge).ShouldNotBeNull();
		Inspect(fromImage.Small).ShouldBe((300u, 180u, MagickFormat.WebP));
		Inspect(fromImage.Large.ShouldNotBeNull()).ShouldBe((1000u, 600u, MagickFormat.WebP));
		var smallOnly = model.CreateThumbnails(image, new(300, null)).ShouldNotBeNull();
		smallOnly.Small.ShouldBe(File.ReadAllBytes(videoThumbSmall));
		smallOnly.Large.ShouldBeNull();

		// 元の画像がない、または壊れている → 小さいサムネイルだけをコピーする
		foreach (var path in new[] { Path.Combine(targetFolder, "missing.jpg"), brokenImg }) {
			var fallback = model.CreateThumbnails(new TestFileModel { MediaType = MediaType.Image, FilePath = path, ThumbnailFilePath = videoThumbSmall }, withLarge).ShouldNotBeNull();
			fallback.Small.ShouldBe(File.ReadAllBytes(videoThumbSmall));
			fallback.Large.ShouldBeNull();
		}

		// 動画 → 大きさが設定と同じなら大小ともコピーし、違う場合は大小とも作り、大きいサムネイルがなければ小さいほうだけをコピーする
		TestFileModel CreateVideo(string? largePath, int? largeSize) {
			return new TestFileModel { MediaType = MediaType.Video, FilePath = "v.mp4", ThumbnailFilePath = videoThumbSmall, LargeThumbnailFilePath = largePath, LargeThumbnailSize = largeSize };
		}
		var copied = model.CreateThumbnails(CreateVideo(videoThumbLarge, 1920), withLarge).ShouldNotBeNull();
		copied.Small.ShouldBe(File.ReadAllBytes(videoThumbSmall));
		copied.Large.ShouldBe(File.ReadAllBytes(videoThumbLarge));
		var resized = model.CreateThumbnails(CreateVideo(videoThumbLarge, 1920), new(300, 1600)).ShouldNotBeNull();
		Inspect(resized.Small).Format.ShouldBe(MagickFormat.WebP);
		Inspect(resized.Large.ShouldNotBeNull()).ShouldBe((1600u, 900u, MagickFormat.WebP));
		model.CreateThumbnails(CreateVideo(null, null), withLarge).ShouldNotBeNull().Large.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="FolderGroupThumbnailPickerModel.LoadItemsInFolderAsync"/> が孫以降のアイテムも読み込み、
	/// 配下のフォルダグループ自体と、名前が前方一致するだけの別フォルダのアイテムを除外することを検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupThumbnailPickerModel_LoadsDescendantItems() {
		var targetFolder = Path.Combine(this._tempDir, "Group");
		var childFolder = Path.Combine(targetFolder, "Child");
		var grandChildFolder = Path.Combine(childFolder, "GrandChild");
		var siblingFolder = Path.Combine(this._tempDir, "Group2");

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 20, MediaType = MediaType.Image, DirectoryPath = targetFolder, FilePath = Path.Combine(targetFolder, "a.jpg"), Description = "", IsUnderFolderGroup = true },
				new MediaItem { MediaItemId = 21, MediaType = MediaType.Image, DirectoryPath = childFolder, FilePath = Path.Combine(childFolder, "b.jpg"), Description = "", IsUnderFolderGroup = true },
				new MediaItem { MediaItemId = 22, MediaType = MediaType.Image, DirectoryPath = grandChildFolder, FilePath = Path.Combine(grandChildFolder, "c.jpg"), Description = "", IsUnderFolderGroup = true },
				new MediaItem { MediaItemId = 23, MediaType = MediaType.FolderGroup, DirectoryPath = targetFolder, FilePath = childFolder, Description = "", IsUnderFolderGroup = true },
				new MediaItem { MediaItemId = 24, MediaType = MediaType.Image, DirectoryPath = siblingFolder, FilePath = Path.Combine(siblingFolder, "d.jpg"), Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		var model = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<FolderGroupThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			CreateMockMediaItemTypeService(_ => null),
			new DatabaseWriteCoordinator());

		await model.LoadItemsInFolderAsync(targetFolder);

		model.Items.Select(x => x.FilePath).ShouldBe([
			Path.Combine(targetFolder, "a.jpg"),
			Path.Combine(childFolder, "b.jpg"),
			Path.Combine(grandChildFolder, "c.jpg")
		], ignoreOrder: true);
	}

	/// <summary>
	/// <see cref="FolderGroupThumbnailPickerViewModel"/> と、一括再生成の設定値を使う <see cref="FolderGroupThumbnailRegenerator"/> の
	/// サムネイル再生成・保存・スキップ・キャンセル処理を検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupPickerAndRegenerator_UpdateAndHandleEdgeCases() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		var folderPath = Path.Combine(this._tempDir, "GroupVmFolder");
		Directory.CreateDirectory(folderPath);
		var img1 = Path.Combine(folderPath, "01.jpg");
		var img2 = Path.Combine(folderPath, "02.jpg");
		var smallThumb = Path.Combine(folderPath, "small.jpg");
		await File.WriteAllBytesAsync(img1, CreateJpegBytes(1200, 800));
		await File.WriteAllBytesAsync(img2, CreateJpegBytes(1000, 600));
		await File.WriteAllBytesAsync(smallThumb, CreateJpegBytes(300, 200));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 20, MediaType = MediaType.FolderGroup, DirectoryPath = this._tempDir, FilePath = folderPath, ThumbnailFileName = null, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 21, MediaType = MediaType.Image, DirectoryPath = folderPath, FilePath = img1, ThumbnailFileName = smallThumb, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false },
				new MediaItem { MediaItemId = 22, MediaType = MediaType.Image, DirectoryPath = folderPath, FilePath = img2, ThumbnailFileName = smallThumb, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false }
			);
			await db.SaveChangesAsync();
		}

		var typeService = CreateMockMediaItemTypeService(_ => null);
		var pickerModel = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<FolderGroupThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			typeService,
			new DatabaseWriteCoordinator());
		var basePickerModel = new BaseThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<BaseThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			new DatabaseWriteCoordinator());

		var groupModel = new TestFileModel {
			Id = 20,
			MediaType = MediaType.FolderGroup,
			DirectoryPath = this._tempDir,
			FilePath = folderPath,
			ThumbnailSize = 300
		};
		var groupVm = new Mock<IMediaItemViewModel>();
		groupVm.SetupGet(x => x.FileModel).Returns(groupModel);
		groupVm.SetupGet(x => x.FilePath).Returns(folderPath);
		groupVm.SetupGet(x => x.MediaType).Returns(MediaType.FolderGroup);

		// 1. FolderGroupThumbnailPickerViewModel
		using (var pickerVm = new FolderGroupThumbnailPickerViewModel(pickerModel, new Mock<IFilePickerService>().Object, this._config)) {
			await pickerVm.LoadAsync(groupVm.Object);
			pickerVm.ItemCount.Value.ShouldBe(2);
			pickerVm.HasItems.Value.ShouldBeTrue();
			var items = (IList<IMediaItemViewModel>)pickerVm.Items;
			items.Count.ShouldBe(2);

			// 未選択時は候補 null
			await pickerVm.RecreateThumbnailAsync();
			pickerVm.CandidateThumbnail.Value.ShouldBeNull();

			// SelectedItem 設定で自動再生成が走る
			var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var seenBusy = false;
			using var sub = pickerVm.IsBusy.Skip(1).Subscribe(busy => {
				if (busy) {
					seenBusy = true;
				} else if (seenBusy) {
					tcs.TrySetResult();
				}
			});
			pickerVm.SelectedItem.Value = items[0];
			await tcs.Task.WaitAsync(TestTimeouts.Wait);
			pickerVm.CandidateThumbnail.Value.ShouldNotBeNull();

			await pickerVm.SaveAsync();
			groupModel.LargeThumbnailSize.ShouldBe(1920);
			groupVm.Verify(x => x.RefreshThumbnail(), Times.Once);
			// 選んだアイテムを記録し、ユーザーが選んだものとして扱うこと
			groupModel.ThumbnailItemPath.ShouldBe("01.jpg");
			groupModel.IsAutoGeneratedThumbnail.ShouldBeFalse();

			// CreateLargeThumbnail OFF + SelectedItem = null でクリア
			this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
			await pickerVm.RecreateThumbnailAsync();
			await pickerVm.SaveAsync();
			groupModel.LargeThumbnailSize.ShouldBeNull();

			pickerVm.SelectedItem.Value = null;
			pickerVm.CandidateThumbnail.Value.ShouldBeNull();
		}

		// 2. FolderGroupThumbnailRegenerator
		var bulkModel = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<FolderGroupThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			typeService,
			new DatabaseWriteCoordinator());
		using var bulkVm = new FolderGroupBulkThumbnailConfigViewModel();
		var regenerator = new FolderGroupThumbnailRegenerator(bulkModel, basePickerModel, this._config);
		bulkVm.MediaType.ShouldBe(MediaType.FolderGroup);
		regenerator.MediaType.ShouldBe(MediaType.FolderGroup);

		// 事前キャンセル
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();
		await Should.ThrowAsync<OperationCanceledException>(() => regenerator.RegenerateAsync(groupModel, bulkVm.CreateSettings(), cts.Token));

		// CreateLargeThumbnail ON で適用
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		bulkVm.ItemIndex.Value = 2;
		(await regenerator.RegenerateAsync(groupModel, bulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		groupModel.LargeThumbnailSize.ShouldBe(1920);
		groupModel.ThumbnailItemPath.ShouldBe("02.jpg");
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.FolderGroupFiles.SingleAsync(x => x.MediaItemId == 20)).ThumbnailItemPath.ShouldBe("02.jpg");
		}

		// CreateLargeThumbnail OFF で適用
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		(await regenerator.RegenerateAsync(groupModel, bulkVm.CreateSettings(), CancellationToken.None)).ShouldBeTrue();
		groupModel.LargeThumbnailSize.ShouldBeNull();

		// フォルダ内アイテム 0 件時は更新スキップ
		var emptyModel = new TestFileModel { Id = 20, MediaType = MediaType.FolderGroup, FilePath = Path.Combine(this._tempDir, "NoSuchFolder") };
		(await regenerator.RegenerateAsync(emptyModel, bulkVm.CreateSettings(), CancellationToken.None)).ShouldBeFalse();

		// 小サムネイルが null の場合は更新スキップ
		var noThumbFolder = Path.Combine(this._tempDir, "NoThumbFolder");
		Directory.CreateDirectory(noThumbFolder);
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.Add(new MediaItem { MediaItemId = 23, MediaType = MediaType.Image, DirectoryPath = noThumbFolder, FilePath = Path.Combine(noThumbFolder, "x.jpg"), ThumbnailFileName = null, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false });
			await db.SaveChangesAsync();
		}
		var noThumbModel = new TestFileModel { Id = 20, MediaType = MediaType.FolderGroup, FilePath = noThumbFolder };
		(await regenerator.RegenerateAsync(noThumbModel, bulkVm.CreateSettings(), CancellationToken.None)).ShouldBeFalse();
	}

	/// <summary>
	/// 一括と個別のランダムが、サムネイルのあるアイテムから、今のサムネイルのものや選ばれているもの以外を選んで作り、選んだアイテムを記録することを検証します。
	/// サムネイルのあるアイテムがない場合、一括では作り直さず、個別では押せません。
	/// </summary>
	[Fact]
	public async Task FolderGroupRandom_PicksOtherItemWithThumbnail() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 200;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		var folderPath = Path.Combine(this._tempDir, "RandomFolder");
		var noThumbnailFolder = Path.Combine(this._tempDir, "RandomNoThumbnail");
		Directory.CreateDirectory(folderPath);
		var thumbnail = Path.Combine(folderPath, "small.jpg");
		await File.WriteAllBytesAsync(thumbnail, CreateJpegBytes(300, 200));
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				TestMediaItems.Create(60, folderPath, MediaType.FolderGroup),
				TestMediaItems.Create(61, Path.Combine(folderPath, "01.jpg"), configure: x => x.ThumbnailFileName = thumbnail),
				TestMediaItems.Create(62, Path.Combine(folderPath, "02.jpg"), configure: x => x.ThumbnailFileName = thumbnail),
				TestMediaItems.Create(63, Path.Combine(folderPath, "03.mp4"), MediaType.Video, x => x.ThumbnailFileName = thumbnail),
				TestMediaItems.Create(64, Path.Combine(folderPath, "04.jpg")),
				TestMediaItems.Create(65, Path.Combine(noThumbnailFolder, "05.jpg")));
			await db.SaveChangesAsync();
		}
		var model = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			Mock.Of<ILogger<FolderGroupThumbnailPickerModel>>(),
			this._filePathService.Object,
			CreateMockMediaItemTypeService(_ => null),
			new DatabaseWriteCoordinator());
		string?[] withThumbnail = ["01.jpg", "02.jpg", "03.mp4"];

		// 一括
		var regenerator = new FolderGroupThumbnailRegenerator(model, model, this._config, new Random(1));
		var settings = new FolderGroupThumbnailRegenerationSettings(1, IsRandom: true);
		var group = new TestFileModel { Id = 60, MediaType = MediaType.FolderGroup, FilePath = folderPath, ThumbnailItemPath = "01.jpg", IsAutoGeneratedThumbnail = true };
		var picked = new List<string?> { group.ThumbnailItemPath };
		for (var i = 0; i < 20; i++) {
			(await regenerator.RegenerateAsync(group, settings, CancellationToken.None)).ShouldBeTrue();
			group.ThumbnailItemPath.ShouldNotBe(picked[^1]);
			picked.Add(group.ThumbnailItemPath);
		}
		picked.Distinct().ShouldBe(withThumbnail, ignoreOrder: true);
		group.IsAutoGeneratedThumbnail.ShouldBeFalse();
		var noThumbnailGroup = new TestFileModel { Id = 66, MediaType = MediaType.FolderGroup, FilePath = noThumbnailFolder };
		(await regenerator.RegenerateAsync(noThumbnailGroup, settings, CancellationToken.None)).ShouldBeFalse();

		// 個別
		using var picker = new FolderGroupThumbnailPickerViewModel(model, Mock.Of<IFilePickerService>(), this._config, new Random(1));
		await picker.LoadAsync(CreateItemViewModel(noThumbnailGroup));
		picker.HasItems.Value.ShouldBeTrue();
		picker.RandomThumbnailCommand.CanExecute().ShouldBeFalse();
		await picker.LoadAsync(CreateItemViewModel(group));
		var previous = group.ThumbnailItemPath;
		for (var i = 0; i < 20; i++) {
			await ExecuteRandomAsync(picker.RandomThumbnailCommand, picker.IsBusy);
			var name = Path.GetFileName(picker.SelectedItem.Value.ShouldNotBeNull().FilePath);
			withThumbnail.ShouldContain(name);
			name.ShouldNotBe(previous);
			picker.CandidateThumbnail.Value.ShouldNotBeNull();
			previous = name;
		}
		await picker.SaveAsync();
		group.ThumbnailItemPath.ShouldBe(previous);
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

	private static IMediaItemViewModel CreateItemViewModel(TestFileModel model) {
		return Mock.Of<IMediaItemViewModel>(x => x.FileModel == model && x.FilePath == model.FilePath && x.MediaType == model.MediaType);
	}

	/// <summary>
	/// <see cref="FolderGroupThumbnailRegenerator"/> の今と同じ方法での作り直し（設定値なし）が、
	/// 記録したアイテムから作り直し、記録がない場合は既定の方法なら先頭のアイテムから作り、外部画像や見つからないアイテムはスキップすることを検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupThumbnailRegenerator_WithoutSettings_UsesRecordedItemAndSkipsExternalImages() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 200;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		var folderPath = Path.Combine(this._tempDir, "CurrentMethodFolder");
		Directory.CreateDirectory(folderPath);
		var smallThumb = Path.Combine(folderPath, "small.jpg");
		await File.WriteAllBytesAsync(smallThumb, CreateJpegBytes(300, 200));
		var existingGroupThumb = Path.Combine(this._tempDir, "group.jpg");

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem { MediaItemId = 40, MediaType = MediaType.FolderGroup, DirectoryPath = this._tempDir, FilePath = folderPath, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = false, IsAutoGeneratedThumbnail = true },
				new MediaItem { MediaItemId = 41, MediaType = MediaType.Image, DirectoryPath = folderPath, FilePath = Path.Combine(folderPath, "01.jpg"), ThumbnailFileName = smallThumb, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = true },
				new MediaItem { MediaItemId = 42, MediaType = MediaType.Image, DirectoryPath = Path.Combine(folderPath, "Sub"), FilePath = Path.Combine(folderPath, "Sub", "02.jpg"), ThumbnailFileName = smallThumb, ThumbnailSize = 300, Description = "", IsUnderFolderGroup = true }
			);
			await db.SaveChangesAsync();
		}

		var typeService = CreateMockMediaItemTypeService(_ => null);
		var bulkModel = new FolderGroupThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<FolderGroupThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			typeService,
			new DatabaseWriteCoordinator());
		var basePickerModel = new BaseThumbnailPickerModel(
			this._dbFactory.Object,
			new Mock<ILogger<BaseThumbnailPickerModel>>().Object,
			this._filePathService.Object,
			new DatabaseWriteCoordinator());
		var regenerator = new FolderGroupThumbnailRegenerator(bulkModel, basePickerModel, this._config);

		TestFileModel CreateTarget(bool isAuto, string? thumbnailItemPath) {
			var model = new TestFileModel { Id = 40, MediaType = MediaType.FolderGroup, DirectoryPath = this._tempDir, FilePath = folderPath, ThumbnailSize = 300, ThumbnailFilePath = existingGroupThumb, ThumbnailItemPath = thumbnailItemPath };
			model.IsAutoGeneratedThumbnail = isAuto;
			return model;
		}

		// 記録したアイテム（サブフォルダ内、大文字・小文字違い）から作り直し、ユーザーが選んだものであることを引き継ぐ
		var picked = CreateTarget(false, Path.Combine("SUB", "02.JPG"));
		(await regenerator.RegenerateAsync(picked, null, CancellationToken.None)).ShouldBeTrue();
		picked.ThumbnailSize.ShouldBe(200);
		picked.ThumbnailItemPath.ShouldBe(Path.Combine("Sub", "02.jpg"));
		picked.IsAutoGeneratedThumbnail.ShouldBeFalse();

		// 記録したアイテムが見つからない → 作り直さない
		var missing = CreateTarget(false, "missing.jpg");
		(await regenerator.RegenerateAsync(missing, null, CancellationToken.None)).ShouldBeFalse();
		missing.ThumbnailItemPath.ShouldBe("missing.jpg");

		// 別の画像ファイルを指定したサムネイル → 作り直さない
		var external = CreateTarget(false, null);
		(await regenerator.RegenerateAsync(external, null, CancellationToken.None)).ShouldBeFalse();

		// 記録はないが既定の方法で作ったサムネイル（既存データ） → 先頭のアイテムから作る
		var legacy = CreateTarget(true, null);
		(await regenerator.RegenerateAsync(legacy, null, CancellationToken.None)).ShouldBeTrue();
		legacy.ThumbnailItemPath.ShouldBe("01.jpg");
		legacy.IsAutoGeneratedThumbnail.ShouldBeTrue();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.FolderGroupFiles.SingleAsync(x => x.MediaItemId == 40)).ThumbnailItemPath.ShouldBe("01.jpg");
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 40)).IsAutoGeneratedThumbnail.ShouldBeTrue();
		}
	}

	/// <summary>
	/// 既存のサムネイルと <see cref="FolderGroupFile.ThumbnailItemPath"/> を持つフォルダグループを再解析した際、
	/// サムネイル情報・実ファイル・選択済みアイテムパスが保持され、配下アイテムの <see cref="MediaItem.IsUnderFolderGroup"/> が更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task FolderGroupMediaItemOperator_ReanalyzeWithExistingThumbnail_PreservesThumbnailAndUpdatesChildren() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		var folderPath = Path.Combine(this._tempDir, "ReanalyzeGroup");
		Directory.CreateDirectory(folderPath);

		var groupThumbRel = Path.Combine("group", "picked.jpg");
		var groupThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(groupThumbRel, 240);
		Directory.CreateDirectory(Path.GetDirectoryName(groupThumbPath)!);
		var groupThumbBytes = CreateJpegBytes(240, 180);
		await File.WriteAllBytesAsync(groupThumbPath, groupThumbBytes);

		var childThumbRel = Path.Combine("child", "small.jpg");
		var childThumbPath = this._filePathService.Object.GetThumbnailAbsoluteFilePath(childThumbRel, 300);
		Directory.CreateDirectory(Path.GetDirectoryName(childThumbPath)!);
		await File.WriteAllBytesAsync(childThumbPath, CreateJpegBytes(300, 200));

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.MediaItems.AddRange(
				new MediaItem {
					MediaItemId = 50,
					MediaType = MediaType.FolderGroup,
					DirectoryPath = this._tempDir,
					FilePath = folderPath,
					ThumbnailFileName = groupThumbRel,
					ThumbnailSize = 240,
					LargeThumbnailSize = 960,
					IsAutoGeneratedThumbnail = false,
					HealthStatus = FileHealthStatus.ReadError,
					ErrorMessage = "previous error",
					Description = string.Empty,
					IsUnderFolderGroup = false,
					FolderGroupFile = new FolderGroupFile { ThumbnailItemPath = "02.jpg" }
				},
				new MediaItem {
					MediaItemId = 51,
					MediaType = MediaType.Image,
					DirectoryPath = folderPath,
					FilePath = Path.Combine(folderPath, "01.jpg"),
					ThumbnailFileName = childThumbRel,
					ThumbnailSize = 300,
					Description = string.Empty,
					IsUnderFolderGroup = false
				});
			await db.SaveChangesAsync();
		}

		this._filePathService.Invocations.Clear();
		var op = this.CreateOperator();

		var reanalyzed = await op.ReanalyzeMediaItemAsync(50);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.ErrorMessage.ShouldBeNull();
		reanalyzed.ThumbnailFileName.ShouldBe(groupThumbRel);
		reanalyzed.ThumbnailSize.ShouldBe(240);
		reanalyzed.LargeThumbnailSize.ShouldBe(960);
		reanalyzed.IsAutoGeneratedThumbnail.ShouldBeFalse();
		reanalyzed.FolderGroupFile.ShouldNotBeNull();
		reanalyzed.FolderGroupFile.ThumbnailItemPath.ShouldBe("02.jpg");
		File.Exists(groupThumbPath).ShouldBeTrue();
		(await File.ReadAllBytesAsync(groupThumbPath)).ShouldBe(groupThumbBytes);
		this._filePathService.Verify(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()), Times.Never);
		this._filePathService.Verify(x => x.DeleteThumbnailFiles(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int?>()), Times.Never);

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.MediaItems.SingleAsync(x => x.MediaItemId == 51)).IsUnderFolderGroup.ShouldBeTrue();
		}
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