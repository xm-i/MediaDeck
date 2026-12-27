using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.ViewModels.Tags;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tags;

/// <summary>
/// <see cref="TagCategoryEditDialogViewModel"/> の単体テスト。
/// </summary>
public sealed class TagCategoryEditDialogViewModelTests {
	/// <summary>
	/// 保存が終わる前に追加ボタンがもう一度押されても、タグカテゴリが 1 つしか作成されないことを検証します。
	/// </summary>
	[Fact]
	public async Task SaveAsync_WhileSaving_CreatesOnlyOnce() {
		var newCategory = new Mock<ITagCategoryModel>().Object;
		var creation = new TaskCompletionSource<ITagCategoryModel>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.CreateTagCategoryAsync("People", string.Empty)).Returns(creation.Task);

		using var viewModel = new TagCategoryEditDialogViewModel(tagsManager.Object, new StubStringProvider());
		viewModel.InitializeForCreate();
		viewModel.TagCategoryName.Value = "People";

		var first = viewModel.SaveAsync();
		var second = viewModel.SaveAsync();
		creation.SetResult(newCategory);

		(await first).ShouldBeTrue();
		(await second).ShouldBeFalse();
		viewModel.ResultCategory.ShouldBeSameAs(newCategory);
		tagsManager.Verify(x => x.CreateTagCategoryAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
	}

	/// <summary>
	/// 保存に失敗したあとは、同じ入力のままもう一度保存できることを検証します。
	/// </summary>
	[Fact]
	public async Task SaveAsync_AfterFailure_CanRetry() {
		var newCategory = new Mock<ITagCategoryModel>().Object;
		var tagsManager = new Mock<ITagsManager>();
		tagsManager
			.SetupSequence(x => x.CreateTagCategoryAsync("People", string.Empty))
			.ThrowsAsync(new InvalidOperationException())
			.ReturnsAsync(newCategory);

		using var viewModel = new TagCategoryEditDialogViewModel(tagsManager.Object, new StubStringProvider());
		viewModel.InitializeForCreate();
		viewModel.TagCategoryName.Value = "People";

		await Should.ThrowAsync<InvalidOperationException>(viewModel.SaveAsync);

		(await viewModel.SaveAsync()).ShouldBeTrue();
		viewModel.ResultCategory.ShouldBeSameAs(newCategory);
	}
}