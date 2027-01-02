using System.Windows.Input;
using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Image.Models;
using MediaDeck.MediaItemTypes.Image.ViewModels;
using MediaDeck.MediaItemTypes.Unknown.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ImageThumbnailPickerViewModel"/> および <see cref="UnknownThumbnailPickerViewModel"/> の
/// 別画像ファイルアップロード制御を検証する単体テスト。
/// </summary>
public sealed class ImageThumbnailPickerViewModelTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;
	private readonly BaseThumbnailPickerModel _pickerModel;
	private readonly ImageMediaItemOperator _imageOperator;

	/// <summary>
	/// テスト用の一時ディレクトリ・インメモリ SQLite・依存サービスを初期化します。
	/// </summary>
	public ImageThumbnailPickerViewModelTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_PickerVmTests_{Guid.NewGuid():N}");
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

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, size.ToString(), rel));
		filePathService
			.Setup(x => x.GetLargeThumbnailAbsoluteFilePath(It.IsAny<string>(), It.IsAny<int>()))
			.Returns<string, int>((rel, size) => Path.Combine(this._tempDir, "large", size.ToString(), rel));
		filePathService.Setup(x => x.GetThumbnailSourceRelativeFilePath(It.IsAny<string>())).Returns<string>(name => $"{Guid.NewGuid():N}{Path.GetExtension(name)}");
		filePathService.Setup(x => x.GetThumbnailSourceAbsoluteFilePath(It.IsAny<string>())).Returns<string>(rel => Path.Combine(this._tempDir, "sources", rel));

		this._pickerModel = new BaseThumbnailPickerModel(
			dbFactory.Object,
			new Mock<ILogger<BaseThumbnailPickerModel>>().Object,
			filePathService.Object,
			new DatabaseWriteCoordinator());

		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));

		this._imageOperator = new ImageMediaItemOperator(
			filePathService.Object,
			this._config,
			dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			coordinator.Object,
			new Mock<ILogger<ImageMediaItemOperator>>().Object);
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

	/// <summary>
	/// <see cref="ImageThumbnailPickerViewModel"/> を継承して保護メソッドの呼び出しを可能にするテスト用サブクラス。
	/// </summary>
	private sealed class TestableImageThumbnailPickerViewModel(
		BaseThumbnailPickerModel thumbnailPickerModel,
		ImageMediaItemOperator imageMediaItemOperator,
		ConfigModel config)
		: ImageThumbnailPickerViewModel(thumbnailPickerModel, imageMediaItemOperator, config) {
		/// <summary>
		/// 保護された <c>PickThumbnailFromFileAsync</c> を直接呼び出します。
		/// </summary>
		public Task InvokePickThumbnailFromFileAsync() {
			return this.PickThumbnailFromFileAsync();
		}
	}

	/// <summary>
	/// <see cref="ImageThumbnailPickerViewModel"/> では <c>PickThumbnailFromFileCommand</c> が常に実行不可であり、
	/// 実行しても例外を出さず候補サムネイルが <c>null</c> のままになることを検証します。
	/// </summary>
	[Fact]
	public void ImageThumbnailPickerViewModel_PickThumbnailFromFileCommand_IsDisabledAndNoOp() {
		using var vm = new ImageThumbnailPickerViewModel(this._pickerModel, this._imageOperator, this._config);

		((ICommand)vm.PickThumbnailFromFileCommand).CanExecute(null).ShouldBeFalse();

		Should.NotThrow(() => vm.PickThumbnailFromFileCommand.Execute(Unit.Default));
		vm.CandidateThumbnail.Value.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="ImageThumbnailPickerViewModel"/> で <c>PickThumbnailFromFileAsync</c> を直接呼び出した場合に
	/// <see cref="NotSupportedException"/> をスローし、一方で <see cref="UnknownThumbnailPickerViewModel"/> では
	/// <c>PickThumbnailFromFileCommand</c> が実行可能であることを検証します。
	/// </summary>
	[Fact]
	public async Task ImageThumbnailPickerViewModel_PickThumbnailFromFileAsync_ThrowsNotSupportedException() {
		using var imageVm = new TestableImageThumbnailPickerViewModel(this._pickerModel, this._imageOperator, this._config);
		await Should.ThrowAsync<NotSupportedException>(() => imageVm.InvokePickThumbnailFromFileAsync());

		var filePickerService = new Mock<IFilePickerService>();
		using var unknownVm = new UnknownThumbnailPickerViewModel(this._pickerModel, filePickerService.Object, this._config);
		((ICommand)unknownVm.PickThumbnailFromFileCommand).CanExecute(null).ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="UnknownThumbnailPickerViewModel"/> で別画像ファイルを選択して保存した場合に、
	/// 設定値に応じた小さいサムネイルと大きいサムネイルの両方が生成・永続化されることを検証します。
	/// </summary>
	[Fact]
	public async Task UnknownThumbnailPickerViewModel_PickThumbnailFromFileAndSave_CreatesAndPersistsSmallAndLargeThumbnails() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		this._config.ThumbnailConfig.LargeThumbnailSize.Value = 1920;

		byte[] sourceBytes;
		using (var img = new MagickImage(MagickColors.Blue, 1200, 800)) {
			img.Format = MagickFormat.Png;
			sourceBytes = img.ToByteArray();
		}

		var filesDir = Path.Combine(this._tempDir, "files");
		var archivePath = Path.Combine(filesDir, "archive.dat");

		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 20,
				MediaType = MediaType.Unknown,
				DirectoryPath = filesDir,
				FilePath = archivePath,
				ThumbnailFileName = null,
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}

		var fileModel = new TestFileModel {
			Id = 20,
			MediaType = MediaType.Unknown,
			DirectoryPath = filesDir,
			FilePath = archivePath,
			ThumbnailSize = 300
		};

		var itemViewModel = new Mock<IMediaItemViewModel>();
		itemViewModel.SetupGet(x => x.FileModel).Returns(fileModel);
		itemViewModel.SetupGet(x => x.FilePath).Returns(fileModel.FilePath);
		itemViewModel.SetupGet(x => x.MediaType).Returns(MediaType.Unknown);

		var filePickerService = new Mock<IFilePickerService>();
		filePickerService.Setup(x => x.PickImageAsync()).ReturnsAsync(new PickedImage("source.png", sourceBytes));

		using var vm = new UnknownThumbnailPickerViewModel(this._pickerModel, filePickerService.Object, this._config);
		await vm.LoadAsync(itemViewModel.Object);

		var tcs = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = vm.CandidateThumbnail
			.Skip(1)
			.Where(x => x is not null)
			.Subscribe(bytes => tcs.TrySetResult(bytes));

		vm.PickThumbnailFromFileCommand.Execute(Unit.Default);
		var candidate = await tcs.Task.WaitAsync(TestTimeouts.Wait);
		candidate.ShouldNotBeNull();

		await vm.SaveAsync();

		fileModel.ThumbnailSize.ShouldBe(300);
		fileModel.LargeThumbnailSize.ShouldBe(1920);
		fileModel.ThumbnailFilePath.ShouldNotBeNull();
		fileModel.LargeThumbnailFilePath.ShouldNotBeNull();
		File.Exists(fileModel.ThumbnailFilePath).ShouldBeTrue();
		File.Exists(fileModel.LargeThumbnailFilePath).ShouldBeTrue();
		itemViewModel.Verify(x => x.RefreshThumbnail(), Times.Once);

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var record = await db.MediaItems.SingleAsync(x => x.MediaItemId == 20);
			record.ThumbnailSize.ShouldBe(300);
			record.LargeThumbnailSize.ShouldBe(1920);
			record.ThumbnailFileName.ShouldNotBeNull();
			// 選んだ画像そのものも、加工せずに残す
			Path.GetExtension(record.ThumbnailSourceFileName).ShouldBe(".png");
			File.ReadAllBytes(Path.Combine(this._tempDir, "sources", record.ThumbnailSourceFileName!)).ShouldBe(sourceBytes);
		}
	}

	/// <summary>
	/// 候補未生成時は <c>SaveCommand</c> が無効化され、生成後の保存で <c>OriginalThumbnail</c> と <c>IsSaved</c> が更新され、
	/// 新しい候補を設定すると <c>IsSaved</c> がリセットされることを検証します。
	/// </summary>
	[Fact]
	public async Task BaseThumbnailPickerViewModel_SaveCommandAndFeedbackState_UpdatesAsExpected() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		byte[] sourceBytes1;
		using (var img = new MagickImage(MagickColors.Red, 400, 400)) {
			img.Format = MagickFormat.Png;
			sourceBytes1 = img.ToByteArray();
		}
		byte[] sourceBytes2;
		using (var img = new MagickImage(MagickColors.Green, 400, 400)) {
			img.Format = MagickFormat.Png;
			sourceBytes2 = img.ToByteArray();
		}

		var filesDir = Path.Combine(this._tempDir, "files");
		var itemPath = Path.Combine(filesDir, "item21.dat");

		await using (var setupDb = new MediaDeckDbContext(this._dbOptions)) {
			setupDb.MediaItems.Add(new MediaItem {
				MediaItemId = 21,
				MediaType = MediaType.Unknown,
				DirectoryPath = filesDir,
				FilePath = itemPath,
				ThumbnailFileName = null,
				ThumbnailSize = 300,
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await setupDb.SaveChangesAsync();
		}

		var fileModel = new TestFileModel {
			Id = 21,
			MediaType = MediaType.Unknown,
			DirectoryPath = filesDir,
			FilePath = itemPath,
			ThumbnailSize = 300
		};

		var itemViewModel = new Mock<IMediaItemViewModel>();
		itemViewModel.SetupGet(x => x.FileModel).Returns(fileModel);
		itemViewModel.SetupGet(x => x.FilePath).Returns(fileModel.FilePath);
		itemViewModel.SetupGet(x => x.MediaType).Returns(MediaType.Unknown);

		var filePickerService = new Mock<IFilePickerService>();
		filePickerService.SetupSequence(x => x.PickImageAsync())
			.ReturnsAsync(new PickedImage("1.png", sourceBytes1))
			.ReturnsAsync(new PickedImage("2.png", sourceBytes2));

		using var vm = new UnknownThumbnailPickerViewModel(this._pickerModel, filePickerService.Object, this._config);
		await vm.LoadAsync(itemViewModel.Object);

		((ICommand)vm.SaveCommand).CanExecute(null).ShouldBeFalse();
		vm.IsSaved.Value.ShouldBeFalse();

		await PickAndWaitUntilNotBusyAsync(vm);

		vm.CandidateThumbnail.Value.ShouldNotBeNull();
		((ICommand)vm.SaveCommand).CanExecute(null).ShouldBeTrue();
		vm.IsSaved.Value.ShouldBeFalse();

		await vm.SaveAsync();

		vm.OriginalThumbnail.Value.ShouldBe(vm.CandidateThumbnail.Value);
		vm.IsSaved.Value.ShouldBeTrue();

		await PickAndWaitUntilNotBusyAsync(vm);

		vm.IsSaved.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 別画像の読み込みに失敗すると <see cref="IThumbnailPickerViewModel.HasError"/> が立ち、
	/// 次の操作が成功すると解除されることを検証します。
	/// </summary>
	[Fact]
	public async Task BaseThumbnailPickerViewModel_WhenOperationFails_SetsHasErrorUntilNextSuccess() {
		this._config.ThumbnailConfig.ThumbnailSize.Value = 300;
		this._config.ThumbnailConfig.CreateLargeThumbnail.Value = false;

		byte[] sourceBytes;
		using (var img = new MagickImage(MagickColors.Red, 400, 400)) {
			img.Format = MagickFormat.Png;
			sourceBytes = img.ToByteArray();
		}

		var filePickerService = new Mock<IFilePickerService>();
		filePickerService.SetupSequence(x => x.PickImageAsync())
			.ThrowsAsync(new IOException("file is locked"))
			.ReturnsAsync(new PickedImage("source.png", sourceBytes));

		using var vm = new UnknownThumbnailPickerViewModel(this._pickerModel, filePickerService.Object, this._config);
		vm.HasError.Value.ShouldBeFalse();

		await PickAndWaitUntilNotBusyAsync(vm);

		vm.HasError.Value.ShouldBeTrue();
		vm.CandidateThumbnail.Value.ShouldBeNull();

		await PickAndWaitUntilNotBusyAsync(vm);

		vm.HasError.Value.ShouldBeFalse();
		vm.CandidateThumbnail.Value.ShouldNotBeNull();
	}

	/// <summary>
	/// 枠いっぱいに表示する設定のときだけ、一覧の枠と対象のファイルから見える範囲の縦横比を求め、設定と枠の変更にも追従することを検証します。
	/// </summary>
	[Fact]
	public async Task BaseThumbnailPickerViewModel_VisibleAspectRatio_FollowsDisplayAreaAndConfig() {
		var config = this._config.ThumbnailConfig;
		config.FitMode.Value = ThumbnailFitMode.Cover;
		config.DisableEnlargement.Value = true;
		var fileModel = new Mock<IMediaItemModel>();
		fileModel.SetupGet(x => x.MediaType).Returns(MediaType.Image);
		fileModel.SetupGet(x => x.Resolution).Returns(new ComparableSize(120, 50));
		var itemViewModel = new Mock<IMediaItemViewModel>();
		itemViewModel.SetupGet(x => x.FileModel).Returns(fileModel.Object);

		using var vm = new ImageThumbnailPickerViewModel(this._pickerModel, this._imageOperator, this._config);
		await vm.LoadAsync(itemViewModel.Object);
		vm.VisibleAspectRatio.Value.ShouldBe(double.NaN);

		vm.DisplayArea = new ThumbnailDisplayArea(240, 200, 1);
		vm.VisibleAspectRatio.Value.ShouldBe(2.4, 1e-9);

		config.DisableEnlargement.Value = false;
		vm.VisibleAspectRatio.Value.ShouldBe(1.2, 1e-9);

		config.FitMode.Value = ThumbnailFitMode.Contain;
		vm.VisibleAspectRatio.Value.ShouldBe(double.NaN);

		config.FitMode.Value = ThumbnailFitMode.Fill;
		vm.VisibleAspectRatio.Value.ShouldBe(double.NaN);

		config.FitMode.Value = ThumbnailFitMode.Cover;
		vm.VisibleAspectRatio.Value.ShouldBe(1.2, 1e-9);

		vm.DisplayArea = null;
		vm.VisibleAspectRatio.Value.ShouldBe(double.NaN);
	}

	private static async Task PickAndWaitUntilNotBusyAsync(UnknownThumbnailPickerViewModel vm) {
		var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var seenBusy = false;
		using var subscription = vm.IsBusy.Skip(1).Subscribe(busy => {
			if (busy) {
				seenBusy = true;
			} else if (seenBusy) {
				tcs.TrySetResult();
			}
		});
		vm.PickThumbnailFromFileCommand.Execute(Unit.Default);
		await tcs.Task.WaitAsync(TestTimeouts.Wait);
	}
}