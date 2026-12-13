using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.ViewModels.Tags;
using Moq;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tags;

/// <summary>
/// <see cref="NewTagDialogViewModel"/> の単体テスト。
/// </summary>
public sealed class NewTagDialogViewModelTests {
	/// <summary>
	/// <see cref="NewTagDialogViewModel.CreateTagAsync"/> がタグ作成の完了を待ってから結果を返し、
	/// 完了前には <see cref="NewTagDialogViewModel.CreatedTag"/> が設定されないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagAsync_WaitsForCreationAndReturnsCreatedTag() {
		var category = new Mock<ITagCategoryModel>();
		category.SetupGet(x => x.TagCategoryId).Returns(5);
		var createdTag = new Mock<ITagModel>().Object;
		var creation = new TaskCompletionSource<ITagModel?>();

		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel> { category.Object });
		tagsManager
			.Setup(x => x.CreateTagImmediatelyAsync(5, "NewTag", "ruby", "detail", It.IsAny<IEnumerable<ITagAliasModel>>()))
			.Returns(creation.Task);

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object);
		viewModel.TagName.Value = "NewTag";
		viewModel.Ruby.Value = "ruby";
		viewModel.Detail.Value = "detail";

		var task = viewModel.CreateTagAsync();

		task.IsCompleted.ShouldBeFalse();
		viewModel.CreatedTag.Value.ShouldBeNull();

		creation.SetResult(createdTag);
		var result = await task;

		result.ShouldBeSameAs(createdTag);
		viewModel.CreatedTag.Value.ShouldBeSameAs(createdTag);
		viewModel.Result.Value.ShouldBe(DialogResult.Confirmed);
	}
}