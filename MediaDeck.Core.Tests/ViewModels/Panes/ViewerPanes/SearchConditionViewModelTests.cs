using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Tags;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Moq;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionViewModel"/> のユニットテストクラスです。
/// </summary>
public class SearchConditionViewModelTests {
	/// <summary>
	/// 補足表示の有無に応じて <see cref="SearchConditionViewModel.HasDetail"/> が初期化されることを確認します。
	/// </summary>
	[Fact]
	public void HasDetail_ReflectsInitialDetailPresence() {
		var strings = new StubStringProvider();

		using var metadataVm = new SearchConditionViewModel(new MetadataSearchCondition(), strings);
		metadataVm.Detail.Value.ShouldBeEmpty();
		metadataVm.HasDetail.Value.ShouldBeFalse();

		var folderPath = Path.Combine("photos", "2026", "summer");
		using var folderVm = new SearchConditionViewModel(new FolderSearchCondition { FolderPath = folderPath }, strings);
		folderVm.Detail.Value.ShouldBe(Path.Combine("photos", "2026"));
		folderVm.HasDetail.Value.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="SearchConditionViewModel.RefreshDisplayText"/> で <see cref="SearchConditionViewModel.Detail"/> と <see cref="SearchConditionViewModel.HasDetail"/> が連動して更新されることを確認します。
	/// </summary>
	[Fact]
	public void RefreshDisplayText_UpdatesDetailAndHasDetail() {
		var strings = new StubStringProvider();
		using var tag = new TagModel { TagId = 1, TagName = "風景" };
		var tags = new ObservableList<ITagModel> { tag };
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(tags);

		var condition = new TagSearchCondition(tagsManager.Object) { TagId = 1 };
		using var vm = new SearchConditionViewModel(condition, strings);

		vm.Detail.Value.ShouldBeEmpty();
		vm.HasDetail.Value.ShouldBeFalse();

		condition.RepresentativeText = "ふうけい";
		vm.RefreshDisplayText();
		vm.Detail.Value.ShouldNotBeEmpty();
		vm.HasDetail.Value.ShouldBeTrue();

		condition.RepresentativeText = null;
		vm.RefreshDisplayText();
		vm.Detail.Value.ShouldBeEmpty();
		vm.HasDetail.Value.ShouldBeFalse();
	}
}