using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.ViewModels.Tags;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tags;

/// <summary>
/// <see cref="NewTagDialogViewModel"/> の単体テスト。
/// </summary>
public sealed class NewTagDialogViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;

	/// <summary>
	/// <see cref="NewTagDialogViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public NewTagDialogViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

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

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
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

	/// <summary>
	/// 追加したタグ別名が作成時に渡され、空のまま残した行と削除した行は渡されないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagAsync_PassesEnteredAliasesOnly() {
		var tagModelFactory = new Mock<ITagModelFactory>();
		tagModelFactory.Setup(x => x.CreateAlias()).Returns(() => new StubTagAlias());

		IEnumerable<ITagAliasModel>? passedAliases = null;
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		tagsManager
			.Setup(x => x.CreateTagImmediatelyAsync(It.IsAny<int?>(), "NewTag", It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<IEnumerable<ITagAliasModel>>()))
			.Callback<int?, string, string?, string, IEnumerable<ITagAliasModel>>((_, _, _, _, aliases) => passedAliases = aliases.ToArray())
			.ReturnsAsync(new Mock<ITagModel>().Object);

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, tagModelFactory.Object);
		viewModel.TagName.Value = "NewTag";
		viewModel.AddTagAliasCommand.Execute(Unit.Default);
		viewModel.AddTagAliasCommand.Execute(Unit.Default);
		viewModel.AddTagAliasCommand.Execute(Unit.Default);
		viewModel.AddTagAliasCommand.Execute(Unit.Default);
		// ビューリストは CopyTo に対応していないため、列挙して取り出す
		var rows = new List<TagAliasViewModel>();
		foreach (var row in viewModel.TagAliases) {
			rows.Add(row);
		}
		rows[0].Alias.Value = "alias1";
		rows[0].Ruby.Value = "ruby1";
		rows[1].Alias.Value = "removed";
		rows[3].Alias.Value = "alias2";
		viewModel.RemoveTagAliasCommand.Execute(rows[1]);

		await viewModel.CreateTagAsync();

		passedAliases.ShouldNotBeNull();
		passedAliases.Select(x => (x.Alias, x.Ruby)).ShouldBe([("alias1", "ruby1"), ("alias2", null)]);
	}

	/// <summary>
	/// ダイアログ内でタグカテゴリーを作成すると、前後の空白を除いた内容で作成され、
	/// 一覧に加わったカテゴリーが選択されて入力欄が空に戻ることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagCategoryAsync_CreatesAndSelectsCategory() {
		var categories = new ObservableList<ITagCategoryModel> { new Mock<ITagCategoryModel>().Object };
		var newCategory = new Mock<ITagCategoryModel>().Object;
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(categories);
		tagsManager
			.Setup(x => x.CreateTagCategoryAsync("People", "detail"))
			.ReturnsAsync(() => {
				categories.Add(newCategory);
				return newCategory;
			});

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
		viewModel.NewCategoryName.Value = "  People ";
		viewModel.NewCategoryDetail.Value = " detail ";

		var result = await viewModel.CreateTagCategoryAsync();

		result.ShouldBeSameAs(newCategory);
		viewModel.TagCategories.ShouldContain(newCategory);
		viewModel.SelectedCategory.Value.ShouldBeSameAs(newCategory);
		viewModel.NewCategoryName.Value.ShouldBeEmpty();
		viewModel.NewCategoryDetail.Value.ShouldBeEmpty();
		viewModel.CanCreateCategory.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 作成が終わる前に作成ボタンや Enter キーがもう一度押されても、タグカテゴリーが 1 つしか作成されないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagCategoryAsync_WhileCreating_CreatesOnlyOnce() {
		var newCategory = new Mock<ITagCategoryModel>().Object;
		var creation = new TaskCompletionSource<ITagCategoryModel>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		tagsManager.Setup(x => x.CreateTagCategoryAsync("People", string.Empty)).Returns(creation.Task);

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
		viewModel.NewCategoryName.Value = "People";

		var first = viewModel.CreateTagCategoryAsync();
		var second = viewModel.CreateTagCategoryAsync();
		creation.SetResult(newCategory);

		(await first).ShouldBeSameAs(newCategory);
		(await second).ShouldBeNull();
		tagsManager.Verify(x => x.CreateTagCategoryAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
	}

	/// <summary>
	/// 作成に失敗したあとは、同じ入力のままもう一度作成できることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagCategoryAsync_AfterFailure_CanRetry() {
		var newCategory = new Mock<ITagCategoryModel>().Object;
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		tagsManager
			.SetupSequence(x => x.CreateTagCategoryAsync("People", string.Empty))
			.ThrowsAsync(new InvalidOperationException())
			.ReturnsAsync(newCategory);

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
		viewModel.NewCategoryName.Value = "People";

		await Should.ThrowAsync<InvalidOperationException>(viewModel.CreateTagCategoryAsync);

		(await viewModel.CreateTagCategoryAsync()).ShouldBeSameAs(newCategory);
	}

	/// <summary>
	/// 作成が終わる前に作成ボタンがもう一度押されても、タグの作成が 1 回しか行われないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagAsync_WhileCreating_CreatesOnlyOnce() {
		var createdTag = new Mock<ITagModel>().Object;
		var creation = new TaskCompletionSource<ITagModel?>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		tagsManager
			.Setup(x => x.CreateTagImmediatelyAsync(It.IsAny<int?>(), "NewTag", It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<IEnumerable<ITagAliasModel>>()))
			.Returns(creation.Task);

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
		viewModel.TagName.Value = "NewTag";

		var first = viewModel.CreateTagAsync();
		var second = viewModel.CreateTagAsync();
		creation.SetResult(createdTag);

		(await first).ShouldBeSameAs(createdTag);
		(await second).ShouldBeNull();
		tagsManager.Verify(
			x => x.CreateTagImmediatelyAsync(It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<IEnumerable<ITagAliasModel>>()),
			Times.Once);
	}

	/// <summary>
	/// タグカテゴリー名が空白だけの場合は作成しないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateTagCategoryAsync_DoesNothingWhenNameIsBlank() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());

		using var viewModel = new NewTagDialogViewModel(tagsManager.Object, new Mock<ITagModelFactory>().Object);
		viewModel.NewCategoryName.Value = "   ";

		var result = await viewModel.CreateTagCategoryAsync();

		result.ShouldBeNull();
		viewModel.CanCreateCategory.Value.ShouldBeFalse();
		tagsManager.Verify(x => x.CreateTagCategoryAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
	}

	private sealed class StubTagAlias : ITagAliasModel {
		public int TagAliasId {
			get;
			set;
		}

		public int TagId {
			get;
			set;
		}

		public string Alias {
			get;
			set;
		} = string.Empty;

		public string? Ruby {
			get;
			set;
		}

		public string Romaji {
			get;
			set;
		} = string.Empty;

		public void Dispose() {
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}