using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Services.Database;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="DetailSelectorViewModel"/> の単体テスト。
/// </summary>
public sealed class DetailSelectorViewModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 下段の最大の高さが、上段の最小の高さと境目を除いた残りになり、下段の最小の高さは下回らないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(800, 8, 672)]
	[InlineData(248, 8, 120)]
	[InlineData(150, 8, 120)]
	public void CalculateTagsPaneMaxHeight_KeepsMinHeights(double containerHeight, double splitterHeight, double expected) {
		DetailSelectorViewModel.CalculateTagsPaneMaxHeight(containerHeight, splitterHeight).ShouldBe(expected);
	}

	/// <summary>
	/// 領域の高さがまだ決まっていないときは、下段の高さを制限しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(0)]
	[InlineData(double.NaN)]
	public void CalculateTagsPaneMaxHeight_ReturnsInfinity_WhenHeightIsUnknown(double containerHeight) {
		DetailSelectorViewModel.CalculateTagsPaneMaxHeight(containerHeight, 8).ShouldBe(double.PositiveInfinity);
	}

	/// <summary>
	/// プレビュー枠の高さが、幅に応じた比率で最小・最大の高さの範囲に収まることを検証します。
	/// </summary>
	[Theory]
	[InlineData(100, DetailSelectorViewModel.PreviewMinHeight)]
	[InlineData(200, DetailSelectorViewModel.PreviewMinHeight)]
	[InlineData(300, 255)]
	[InlineData(400, 340)]
	[InlineData(500, DetailSelectorViewModel.PreviewMaxHeight)]
	public void CalculatePreviewHeight_ClampsRatioWithinBounds(double availableWidth, double expected) {
		DetailSelectorViewModel.CalculatePreviewHeight(availableWidth).ShouldBe(expected);
	}

	/// <summary>
	/// 幅がまだ決まっていないか不正な値のときは、最小の高さを返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(0)]
	[InlineData(-50)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void CalculatePreviewHeight_ReturnsMinHeight_WhenWidthIsInvalid(double availableWidth) {
		DetailSelectorViewModel.CalculatePreviewHeight(availableWidth).ShouldBe(DetailSelectorViewModel.PreviewMinHeight);
	}

	/// <summary>
	/// 対象ファイル・抑止状態・右ペインの開閉状態がプロパティ詳細 ViewModel のプレビュー状態へ同期されることを検証します。
	/// </summary>
	[Fact]
	public void PreviewState_SyncsToPropertiesViewModel() {
		var stringProvider = new StubStringProvider();
		var propertiesModel = new PropertiesDetailModel(
			new MediaItemMetadataReader(this._dbFactory),
			null!,
			new FilePropertyListBuilder(stringProvider),
			NullLogger<PropertiesDetailModel>.Instance);
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		var tagsModel = new TagsDetailModel(tagsManager.Object);
		var selectorModel = new DetailSelectorModel(propertiesModel, tagsModel);

		var customPropertiesManager = TestCustomProperties.CreateManager(this._dbFactory);
		var customPropertiesEditor = TestCustomProperties.CreateEditor(this._dbFactory);
		var customPropertiesVm = new CustomPropertiesDetailViewModel(
			new CustomPropertiesDetailModel(customPropertiesManager, customPropertiesEditor, NullLogger<CustomPropertiesDetailModel>.Instance),
			customPropertiesManager,
			customPropertiesEditor,
			Mock.Of<ISearchConditionNotificationDispatcher>(),
			Mock.Of<IClipboardService>(),
			stringProvider);
		using var favoriteToggle = new FavoriteToggleViewModel(
			new MediaItemFavoriteEditor(this._dbFactory, new DatabaseWriteCoordinator()),
			Mock.Of<IAppNotificationService>(),
			stringProvider,
			NullLogger<FavoriteToggleViewModel>.Instance);
		var propertiesVm = new PropertiesDetailViewModel(
			propertiesModel,
			Mock.Of<IClipboardService>(),
			null!,
			Mock.Of<ISearchConditionNotificationDispatcher>(),
			new SearchConfigModel(),
			stringProvider,
			favoriteToggle,
			new DisplayItemsConfigModel(),
			customPropertiesVm);
		var tagsVm = new TagsDetailViewModel(
			tagsModel,
			Mock.Of<ISearchConditionNotificationDispatcher>(),
			Mock.Of<ITagModelFactory>(),
			Mock.Of<IClipboardService>(),
			stringProvider);
		var tabState = new TabStateModel(Mock.Of<IServiceProvider>(), new SearchStateModel(), new ViewerStateModel());

		using var sut = new DetailSelectorViewModel(selectorModel, propertiesVm, tagsVm, tabState, new DisplayItemsConfigModel());

		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Id).Returns(1);
		fileMock.SetupGet(x => x.FilePath).Returns("C:\\test\\a.jpg");
		fileMock.SetupGet(x => x.Description).Returns(string.Empty);
		fileMock.SetupGet(x => x.Tags).Returns([]);
		fileMock.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		var itemMock = new Mock<IMediaItemViewModel>();
		itemMock.SetupGet(x => x.FileModel).Returns(fileMock.Object);

		sut.SetTargetItems([itemMock.Object]);
		sut.TargetFiles.Value.ShouldBe([fileMock.Object]);
		propertiesVm.PreviewItems.Value.ShouldBe([itemMock.Object]);
		propertiesVm.IsPreviewVisible.Value.ShouldBeTrue();
		propertiesVm.IsPreviewActive.Value.ShouldBeTrue();

		sut.IsPreviewSuppressed.Value = true;
		propertiesVm.IsPreviewSuppressed.Value.ShouldBeTrue();
		propertiesVm.IsPreviewVisible.Value.ShouldBeFalse();
		propertiesVm.IsPreviewActive.Value.ShouldBeFalse();

		sut.IsPreviewSuppressed.Value = false;
		tabState.IsRightPaneOpen.Value = false;
		propertiesVm.IsPaneVisible.Value.ShouldBeFalse();
		propertiesVm.IsPreviewActive.Value.ShouldBeFalse();

		tabState.IsRightPaneOpen.Value = true;
		propertiesVm.IsPreviewActive.Value.ShouldBeTrue();
	}
}