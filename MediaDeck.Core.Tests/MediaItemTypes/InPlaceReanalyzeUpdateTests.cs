using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.MediaItemTypes.Archive;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Archive.ViewModels;
using MediaDeck.MediaItemTypes.Image;
using MediaDeck.MediaItemTypes.Image.Models;
using MediaDeck.MediaItemTypes.Image.ViewModels;
using MediaDeck.MediaItemTypes.Pdf;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.MediaItemTypes.Pdf.ViewModels;
using MediaDeck.MediaItemTypes.Video;
using MediaDeck.MediaItemTypes.Video.Models;
using MediaDeck.MediaItemTypes.Video.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// 再解析時のモデルインプレース更新と ViewModel リアクティブ追従を検証する単体テスト。
/// </summary>
public sealed class InPlaceReanalyzeUpdateTests : IDisposable {
	private readonly ServiceProvider _serviceProvider;
	private readonly ConfigModel _config;

	/// <summary>
	/// テスト用 DI コンテナと設定モデルを初期化します。
	/// </summary>
	public InPlaceReanalyzeUpdateTests() {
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

		services.AddTransient<ImageMediaItemOperator>(_ => null!);
		services.AddTransient<ArchiveMediaItemOperator>(_ => null!);
		services.AddTransient<PdfMediaItemOperator>(_ => null!);
		services.AddTransient<VideoMediaItemOperator>(_ => null!);
		services.AddTransient<ImageMediaItemTypeProvider>(_ => null!);
		services.AddTransient<ArchiveMediaItemTypeProvider>(_ => null!);
		services.AddTransient<PdfMediaItemTypeProvider>(_ => null!);
		services.AddTransient<VideoMediaItemTypeProvider>(_ => null!);
		services.AddTransient<ImageMediaItemModel>();
		services.AddTransient<ArchiveMediaItemModel>();
		services.AddTransient<PdfMediaItemModel>();
		services.AddTransient<VideoMediaItemModel>();

		this._serviceProvider = services.BuildServiceProvider();
		this._config = this._serviceProvider.GetRequiredService<ConfigModel>();
		this._config.PathConfig.ThumbnailFolderPath.Value = Path.Combine(Path.GetTempPath(), "md_thumbs");
	}

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// <see cref="ImageMediaItemFactory.UpdateMediaItemModelFromRecord"/> がモデルを更新し、null のサムネイルや位置情報をクリアし、既存タグを維持して変更通知を発行することを確認する。
	/// </summary>
	[Fact]
	public void ImageFactory_UpdateMediaItemModelFromRecord_UpdatesAndClearsNullFieldsWhilePreservingTags() {
		var locationMock = new Mock<ILocation>();
		var locationFactoryMock = new Mock<ILocationFactory>();
		locationFactoryMock.Setup(x => x.Create(35.0, 139.0, 10.0)).Returns(locationMock.Object);

		var tagMock = new Mock<ITagModel>();
		tagMock.Setup(x => x.TagId).Returns(7);
		var tagsManagerMock = new Mock<ITagsManager>();
		tagsManagerMock.Setup(x => x.FindTagById(7)).Returns(tagMock.Object);

		var factory = new ImageMediaItemFactory(
			null!,
			this._config,
			locationFactoryMock.Object,
			tagsManagerMock.Object,
			this._serviceProvider);

		var model = this._serviceProvider.GetRequiredService<ImageMediaItemModel>();
		var filePath = Path.Combine(Path.GetTempPath(), "sample.png");
		model.Initialize(10, filePath);
		model.HealthStatus = FileHealthStatus.ReadError;
		model.ErrorMessage = "decode failed";
		model.ThumbnailFilePath = Path.Combine(Path.GetTempPath(), "old.jpg");
		model.LargeThumbnailFilePath = Path.Combine(Path.GetTempPath(), "old_large.jpg");
		model.Location = locationMock.Object;
		model.Tags = [tagMock.Object];

		var changedCount = 0;
		using var sub = model.Changed.Subscribe(_ => changedCount++);

		// MediaItemTags は未ロード（null）を想定し、アクセスしても例外にならないことを検証する
		var updatedRecord = new MediaItem {
			MediaItemId = 10,
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			FilePath = filePath,
			DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty,
			Description = "reanalyzed",
			IsExists = true,
			HealthStatus = FileHealthStatus.Normal,
			ErrorMessage = null,
			ThumbnailFileName = "new.jpg",
			ThumbnailSize = 300,
			LargeThumbnailSize = 1200,
			Width = 1920,
			Height = 1080,
			FileSize = 4096,
			Latitude = null,
			Longitude = null
		};

		factory.UpdateMediaItemModelFromRecord(model, updatedRecord);

		model.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		model.ErrorMessage.ShouldBeNull();
		model.Description.ShouldBe("reanalyzed");
		model.Resolution.ShouldBe(new ComparableSize(1920, 1080));
		model.FileSize.ShouldBe(4096);
		model.ThumbnailFilePath.ShouldBe(Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, "300", "new.jpg"));
		model.LargeThumbnailFilePath.ShouldBe(Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, FilePathConstants.LargeThumbnailFolderName, "1200", "new.jpg"));
		model.Location.ShouldBeNull();
		model.Tags.ShouldBe([tagMock.Object]);
		changedCount.ShouldBe(1);

		// サムネイルが null になった場合もクリアされることを確認する
		var clearedRecord = new MediaItem {
			MediaItemId = 10,
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			FilePath = filePath,
			DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty,
			Description = "cleared",
			IsExists = true,
			HealthStatus = FileHealthStatus.ReadError,
			ErrorMessage = "still broken",
			ThumbnailFileName = null,
			ThumbnailSize = 300,
			LargeThumbnailSize = null
		};
		factory.UpdateMediaItemModelFromRecord(model, clearedRecord);

		model.ThumbnailFilePath.ShouldBeNull();
		model.LargeThumbnailFilePath.ShouldBeNull();
		model.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		changedCount.ShouldBe(2);
	}

	/// <summary>
	/// <see cref="ArchiveMediaItemFactory.UpdateMediaItemModelFromRecord"/> がページ数などの種別固有プロパティを更新することを確認する。
	/// </summary>
	[Fact]
	public void ArchiveFactory_UpdateMediaItemModelFromRecord_UpdatesFileCount() {
		var locationFactoryMock = new Mock<ILocationFactory>();
		var tagsManagerMock = new Mock<ITagsManager>();
		tagsManagerMock.Setup(x => x.Tags).Returns(new ObservableCollections.ObservableList<ITagModel>());

		var factory = new ArchiveMediaItemFactory(
			null!,
			this._config,
			locationFactoryMock.Object,
			tagsManagerMock.Object,
			this._serviceProvider);

		var model = this._serviceProvider.GetRequiredService<ArchiveMediaItemModel>();
		var filePath = Path.Combine(Path.GetTempPath(), "book.zip");
		model.Initialize(20, filePath);
		model.FileCount = null;

		var record = new MediaItem {
			MediaItemId = 20,
			MediaType = MediaType.Archive,
			IsUnderFolderGroup = false,
			FilePath = filePath,
			DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty,
			Description = string.Empty,
			IsExists = true,
			HealthStatus = FileHealthStatus.Normal,
			Metadata = new MediaMetadata {
				Entries = [new MediaMetadataEntry { Key = "PageCount", Value = "48" }]
			}
		};

		factory.UpdateMediaItemModelFromRecord(model, record);

		model.FileCount.ShouldBe(48);
	}

	/// <summary>
	/// <see cref="ImageMediaItemViewModel"/> がモデルの変更通知を受けてオーバーレイ状態・メタデータ・サムネイル URI を更新し、
	/// 評価のみの変更ではサムネイルを再更新しないことを確認する。
	/// </summary>
	[Fact]
	public void ImageViewModel_ReactsToModelChangesAndSkipsThumbnailRefreshForRateOnlyChange() {
		var model = this._serviceProvider.GetRequiredService<ImageMediaItemModel>();
		var filePath = Path.Combine(Path.GetTempPath(), "img.png");
		model.Initialize(30, filePath);
		model.Exists = true;
		model.HealthStatus = FileHealthStatus.ReadError;
		model.ErrorMessage = "corrupted";
		model.Resolution = new ComparableSize(0, 0);
		model.FileSize = 100;
		model.Rate = 1;

		using var vm = new ImageMediaItemViewModel();
		vm.Initialize(model);

		vm.IsReadErrorOverlayVisible.Value.ShouldBeTrue();
		vm.IsMissingOverlayVisible.Value.ShouldBeFalse();
		vm.LargeThumbnailFilePath.Value.ShouldBeNull();

		var thumbChangedCount = 0;
		using var thumbSub = vm.ThumbnailFilePath.Skip(1).Subscribe(_ => thumbChangedCount++);

		// 評価とお気に入りだけを変更してもサムネイルは再更新されない
		vm.IsFavorite.Value.ShouldBeFalse();
		model.Rate = 5;
		model.IsFavorite = true;
		model.NotifyChanged();

		vm.Rate.Value.ShouldBe(5);
		vm.IsFavorite.Value.ShouldBeTrue();
		thumbChangedCount.ShouldBe(0);

		// 正常復帰時はオーバーレイが消え、解像度とサムネイルが更新される
		model.HealthStatus = FileHealthStatus.Normal;
		model.ErrorMessage = null;
		model.ThumbnailFilePath = Path.Combine(Path.GetTempPath(), "thumb.jpg");
		model.Resolution = new ComparableSize(800, 600);
		model.FileSize = 2048;
		model.NotifyChanged();

		vm.IsReadErrorOverlayVisible.Value.ShouldBeFalse();
		vm.ShowReadErrorOverlay.ShouldBeFalse();
		vm.Resolution.Value.ShouldBe(new ComparableSize(800, 600));
		vm.FileSize.Value.ShouldBe(2048);
		thumbChangedCount.ShouldBe(1);
		vm.LargeThumbnailFilePath.Value.ShouldNotBeNull();

		// 不在時は Missing オーバーレイが優先される
		model.Exists = false;
		model.HealthStatus = FileHealthStatus.ReadError;
		model.NotifyChanged();

		vm.IsMissingOverlayVisible.Value.ShouldBeTrue();
		vm.IsReadErrorOverlayVisible.Value.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="MediaItemThumbnail.ApplyTo"/> が、同じパスのファイルを上書きした場合でもサムネイルの表示を更新し、
	/// サムネイル以外の情報を変えないことを確認する。
	/// </summary>
	[Fact]
	public void MediaItemThumbnailApplyTo_SamePath_RefreshesThumbnailAndKeepsOtherValues() {
		var thumbnailPath = Path.Combine(Path.GetTempPath(), "thumb.jpg");
		var source = this._serviceProvider.GetRequiredService<VideoMediaItemModel>();
		source.Initialize(31, Path.Combine(Path.GetTempPath(), "clip.mp4"));
		source.ThumbnailFilePath = thumbnailPath;
		source.ThumbnailSize = 300;
		source.LargeThumbnailFilePath = Path.Combine(Path.GetTempPath(), "large.jpg");
		source.LargeThumbnailSize = 1920;
		source.IsAutoGeneratedThumbnail = false;
		source.ThumbnailTime = 12.5;
		source.Rate = 0;

		var displayed = this._serviceProvider.GetRequiredService<VideoMediaItemModel>();
		displayed.Initialize(31, source.FilePath);
		displayed.Exists = true;
		displayed.ThumbnailFilePath = thumbnailPath;
		displayed.ThumbnailSize = 300;
		displayed.IsAutoGeneratedThumbnail = true;
		displayed.Rate = 4;
		using var vm = new VideoMediaItemViewModel();
		vm.Initialize(displayed);
		var thumbChangedCount = 0;
		var modelChangedCount = 0;
		var modelThumbChangedCount = 0;
		using var thumbSub = vm.ThumbnailFilePath.Skip(1).Subscribe(_ => thumbChangedCount++);
		using var modelChangedSub = displayed.Changed.Subscribe(_ => modelChangedCount++);
		using var modelThumbChangedSub = displayed.ThumbnailChanged.Subscribe(_ => modelThumbChangedCount++);

		var thumbnail = MediaItemThumbnail.FromModel(source);
		thumbnail.ApplyTo(displayed);

		MediaItemThumbnail.FromModel(displayed).ShouldBe(thumbnail);
		displayed.Rate.ShouldBe(4);
		modelChangedCount.ShouldBe(0);
		modelThumbChangedCount.ShouldBe(1);
		thumbChangedCount.ShouldBe(1);
		vm.ThumbnailFilePath.Value.ShouldNotBeNull().ShouldContain("thumb.jpg?refresh=");
	}

	/// <summary>
	/// <see cref="VideoMediaItemViewModel"/>・<see cref="ArchiveMediaItemViewModel"/>・<see cref="PdfMediaItemViewModel"/> が
	/// 種別固有のリアクティブプロパティを更新することを確認する。
	/// </summary>
	[Fact]
	public void TypeSpecificViewModels_UpdateReactivePropertiesOnModelChange() {
		var stringProvider = this._serviceProvider.GetRequiredService<IStringProvider>();

		var videoModel = this._serviceProvider.GetRequiredService<VideoMediaItemModel>();
		videoModel.Initialize(1, Path.Combine(Path.GetTempPath(), "movie.mp4"));
		videoModel.Duration = null;
		using var videoVm = new VideoMediaItemViewModel();
		videoVm.Initialize(videoModel);
		videoVm.Duration.Value.ShouldBeNull();
		videoModel.Duration = 123.4;
		videoModel.NotifyChanged();
		videoVm.Duration.Value.ShouldBe(123.4);

		var archiveModel = this._serviceProvider.GetRequiredService<ArchiveMediaItemModel>();
		archiveModel.Initialize(2, Path.Combine(Path.GetTempPath(), "arc.zip"));
		archiveModel.FileCount = null;
		using var archiveVm = new ArchiveMediaItemViewModel(stringProvider);
		archiveVm.Initialize(archiveModel);
		archiveVm.FileCountText.Value.ShouldBe(string.Empty);
		archiveModel.FileCount = 12;
		archiveModel.NotifyChanged();
		archiveVm.FileCount.ShouldBe(12);
		archiveVm.FileCountText.Value.ShouldBe("Archive_FilesCountFormat");

		var pdfModel = this._serviceProvider.GetRequiredService<PdfMediaItemModel>();
		pdfModel.Initialize(3, Path.Combine(Path.GetTempPath(), "doc.pdf"));
		pdfModel.FileCount = null;
		using var pdfVm = new PdfMediaItemViewModel(stringProvider);
		pdfVm.Initialize(pdfModel);
		pdfVm.FileCountText.Value.ShouldBe(string.Empty);
		pdfModel.FileCount = 34;
		pdfModel.NotifyChanged();
		pdfVm.FileCount.ShouldBe(34);
		pdfVm.FileCountText.Value.ShouldBe("Pdf_PagesCountFormat");
	}
}