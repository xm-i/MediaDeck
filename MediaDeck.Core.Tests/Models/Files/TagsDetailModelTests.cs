using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Tags;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="TagsDetailModel"/> の単体テスト。
/// </summary>
public sealed class TagsDetailModelTests : IDisposable {
	private readonly Mock<ITagsManager> _tagsManagerMock;
	private readonly TagsDetailModel _sut;

	public TagsDetailModelTests() {
		this._tagsManagerMock = new Mock<ITagsManager>();
		this._tagsManagerMock.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());
		this._tagsManagerMock.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());
		this._sut = new TagsDetailModel(this._tagsManagerMock.Object);
	}

	public void Dispose() {
		this._sut.Dispose();
	}

	[Fact]
	public void Tags_IsInitiallyEmpty() {
		this._sut.Tags.Count.ShouldBe(0);
	}

	[Fact]
	public void Refresh_GroupsAndCountsTags() {
		var tag1 = new Mock<ITagModel>();
		tag1.SetupGet(x => x.TagId).Returns(1);
		var tag2 = new Mock<ITagModel>();
		tag2.SetupGet(x => x.TagId).Returns(2);

		var fileMock1 = new Mock<IMediaItemModel>();
		fileMock1.SetupGet(x => x.Tags).Returns([tag1.Object, tag2.Object]);

		var fileMock2 = new Mock<IMediaItemModel>();
		fileMock2.SetupGet(x => x.Tags).Returns([tag1.Object]);

		this._sut.Refresh([fileMock1.Object, fileMock2.Object]);

		this._sut.Tags.Count.ShouldBe(2);
		this._sut.Tags.First(x => x.Value.TagId == 1).Count.ShouldBe(2);
		this._sut.Tags.First(x => x.Value.TagId == 2).Count.ShouldBe(1);
	}

	[Fact]
	public async Task FindTagByNameAsync_DelegatesToTagsManager() {
		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagName).Returns("TestTag");
		this._tagsManagerMock.Setup(x => x.FindTagByNameAsync("TestTag")).ReturnsAsync(tagMock.Object);

		var result = await this._sut.FindTagByNameAsync("TestTag");

		result.ShouldBe(tagMock.Object);
		this._tagsManagerMock.Verify(x => x.FindTagByNameAsync("TestTag"), Times.Once);
	}

	[Fact]
	public async Task AddTagAsync_DelegatesToTagsManager() {
		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagId).Returns(1);

		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns([tagMock.Object]);

		await this._sut.AddTagAsync([fileMock.Object], tagMock.Object);

		this._tagsManagerMock.Verify(x => x.AddTagAsync(It.IsAny<IMediaItemModel[]>(), tagMock.Object), Times.Once);
	}

	[Fact]
	public async Task RemoveTagAsync_DelegatesToTagsManager() {
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns([]);

		await this._sut.RemoveTagAsync([fileMock.Object], 1);

		this._tagsManagerMock.Verify(x => x.RemoveTagAsync(It.IsAny<IMediaItemModel[]>(), 1), Times.Once);
	}

	/// <summary>
	/// 選択していない間に削除されたタグが、あとから選んだファイルに表示されないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_RemovesTagsDeletedWhileNotSelected() {
		var deletedTag = new Mock<ITagModel>();
		deletedTag.SetupGet(x => x.TagId).Returns(1);
		deletedTag.SetupGet(x => x.DisposeState).Returns(DisposeState.Disposed);
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(2);
		List<ITagModel> tags = [deletedTag.Object, tag.Object];
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Tags).Returns(tags);

		this._sut.Refresh([file.Object]);

		this._sut.Tags.ShouldHaveSingleItem().Value.ShouldBe(tag.Object);
		tags.ShouldBe([tag.Object]);
	}

	/// <summary>
	/// 表示中のファイルに付いたタグを統合すると、統合先のタグが付いた表示に変わることを検証します。
	/// 選択していない間に統合されたタグも、あとから選んだときに統合先のタグになります。
	/// </summary>
	[Fact]
	public void TagMerged_ShowsTargetTagInsteadOfSource() {
		var tags = new ObservableList<ITagModel>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(tags);
		using var tagMerged = new Subject<TagMergedEvent>();
		tagsManager.Setup(x => x.TagMerged).Returns(tagMerged);
		using var sut = new TagsDetailModel(tagsManager.Object);
		var source = new TagModel { TagId = 1, TagName = "neko" };
		using var target = new TagModel { TagId = 2, TagName = "cat" };
		tags.AddRange([source, target]);
		var selected = Mock.Of<IMediaItemModel>(x => x.Tags == new List<ITagModel> { source });
		var selectedWithBoth = Mock.Of<IMediaItemModel>(x => x.Tags == new List<ITagModel> { target, source });
		var notSelected = Mock.Of<IMediaItemModel>(x => x.Tags == new List<ITagModel> { source });
		sut.Refresh([selected, selectedWithBoth]);

		source.MergedInto = target;
		tagMerged.OnNext(new TagMergedEvent(source, target));
		tags.Remove(source);
		source.Dispose();

		var shown = sut.Tags.ShouldHaveSingleItem();
		(shown.Value, shown.Count).ShouldBe((target, 2));
		selectedWithBoth.Tags.ShouldBe([target]);

		sut.Refresh([notSelected]);
		sut.Tags.ShouldHaveSingleItem().Value.ShouldBe(target);
	}

	/// <summary>
	/// 表示中のファイルのタグが属するカテゴリーの名前が変わったときだけ、表示し直すことを検証します。
	/// </summary>
	[Fact]
	public void TagCategoryChanged_RefreshesOnlyWhenCurrentFilesUseCategory() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());
		using var categoryChanged = new Subject<ITagCategoryModel>();
		tagsManager.Setup(x => x.TagCategoryChanged).Returns(categoryChanged);
		using var sut = new TagsDetailModel(tagsManager.Object);
		var category = new Mock<ITagCategoryModel>().Object;
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagCategory).Returns(category);
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Tags).Returns([tag.Object]);
		sut.Refresh([file.Object]);
		var refreshed = 0;
		using var subscription = sut.Refreshed.Subscribe(_ => refreshed++);

		categoryChanged.OnNext(new Mock<ITagCategoryModel>().Object);
		refreshed.ShouldBe(0);

		categoryChanged.OnNext(category);
		refreshed.ShouldBe(1);
	}

	[Fact]
	public void SystemTagRemoval_UpdatesCurrentFilesAndTagsList() {
		var tagsList = new ObservableList<ITagModel>();
		this._tagsManagerMock.Setup(x => x.Tags).Returns(tagsList);
		using var sut = new TagsDetailModel(this._tagsManagerMock.Object);

		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagId).Returns(10);
		tagsList.Add(tagMock.Object);

		var fileTags = new List<ITagModel> { tagMock.Object };
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns(fileTags);

		sut.Refresh([fileMock.Object]);
		sut.Tags.Count.ShouldBe(1);

		tagsList.Remove(tagMock.Object);

		fileTags.ShouldBeEmpty();
		sut.Tags.Count.ShouldBe(0);
	}

	/// <summary>
	/// Refresh が対象ファイル数を設定し、カテゴリ順・付与数・全体使用数・タグ名・ID の順でソートすることを検証します。
	/// </summary>
	[Fact]
	public void Refresh_SetsTargetFileCountAndSortsDeterministically() {
		var cat2 = CreateCategoryMock(2, "場所");
		var cat1 = CreateCategoryMock(1, "人物");
		var catNone = CreateCategoryMock(null, "未設定");

		var tagUnassigned = CreateTagMock(10, "z_unassigned", catNone.Object, usageCount: 100);
		var tagCat2 = CreateTagMock(20, "海", cat2.Object, usageCount: 50);
		var tagCat1Partial = CreateTagMock(30, "佐藤", cat1.Object, usageCount: 200);
		var tagCat1CommonLowUsage = CreateTagMock(40, "田中", cat1.Object, usageCount: 5);
		var tagCat1CommonHighUsage = CreateTagMock(50, "伊藤", cat1.Object, usageCount: 10);

		var file1 = new Mock<IMediaItemModel>();
		file1.SetupGet(x => x.Tags).Returns([tagUnassigned.Object, tagCat2.Object, tagCat1Partial.Object, tagCat1CommonLowUsage.Object, tagCat1CommonHighUsage.Object]);

		var file2 = new Mock<IMediaItemModel>();
		file2.SetupGet(x => x.Tags).Returns([tagUnassigned.Object, tagCat2.Object, tagCat1CommonLowUsage.Object, tagCat1CommonHighUsage.Object]);

		this._sut.Refresh([file1.Object, file2.Object]);

		this._sut.TargetFileCount.ShouldBe(2);
		this._sut.Tags.Select(x => x.Value.TagId).ToArray().ShouldBe([50, 40, 30, 20, 10]);
	}

	/// <summary>
	/// TagsManager.TagChanged 発火時に、表示中ファイルに含まれるタグの場合のみ再計算と Refreshed 通知が行われることを検証します。
	/// </summary>
	[Fact]
	public void TagChanged_RefreshesAndRaisesRefreshed_OnlyWhenCurrentFilesContainTag() {
		var tagChanged = new Subject<ITagModel>();
		this._tagsManagerMock.Setup(x => x.TagChanged).Returns(tagChanged);
		using var sut = new TagsDetailModel(this._tagsManagerMock.Object);

		var refreshCount = 0;
		using var sub = sut.Refreshed.Subscribe(_ => refreshCount++);

		var cat = CreateCategoryMock(1, "カテゴリ");
		var tagInFile = CreateTagMock(1, "風景", cat.Object, usageCount: 10);
		var unrelatedTag = CreateTagMock(2, "無関係", cat.Object, usageCount: 5);

		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns([tagInFile.Object]);

		sut.Refresh([fileMock.Object]);
		refreshCount.ShouldBe(1);

		tagChanged.OnNext(unrelatedTag.Object);
		refreshCount.ShouldBe(1);

		tagChanged.OnNext(tagInFile.Object);
		refreshCount.ShouldBe(2);
	}

	private static Mock<ITagCategoryModel> CreateCategoryMock(int? categoryId, string name) {
		var mock = new Mock<ITagCategoryModel>();
		mock.SetupGet(x => x.TagCategoryId).Returns(categoryId);
		mock.SetupGet(x => x.TagCategoryName).Returns(name);
		return mock;
	}

	private static Mock<ITagModel> CreateTagMock(int tagId, string name, ITagCategoryModel category, int usageCount) {
		var mock = new Mock<ITagModel>();
		mock.SetupGet(x => x.TagId).Returns(tagId);
		mock.SetupGet(x => x.TagName).Returns(name);
		mock.SetupGet(x => x.TagCategory).Returns(category);
		mock.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(usageCount));
		return mock;
	}

	/// <summary>
	/// タグ追加の完了を待つ間に選択が変わった場合、完了後のタグ一覧が古い選択ではなく現在の選択のものになることを検証します。
	/// </summary>
	[Fact]
	public async Task AddTagAsync_WhenSelectionChangesDuringAdd_ShowsCurrentSelection() {
		var oldTag = new Mock<ITagModel>();
		oldTag.SetupGet(x => x.TagId).Returns(1);
		var newTag = new Mock<ITagModel>();
		newTag.SetupGet(x => x.TagId).Returns(2);
		var oldFile = new Mock<IMediaItemModel>();
		oldFile.SetupGet(x => x.Tags).Returns([oldTag.Object]);
		var newFile1 = new Mock<IMediaItemModel>();
		newFile1.SetupGet(x => x.Tags).Returns([newTag.Object]);
		var newFile2 = new Mock<IMediaItemModel>();
		newFile2.SetupGet(x => x.Tags).Returns([newTag.Object]);

		var addCompletion = new TaskCompletionSource();
		this._tagsManagerMock
			.Setup(x => x.AddTagAsync(It.IsAny<IMediaItemModel[]>(), It.IsAny<ITagModel>()))
			.Returns(addCompletion.Task);

		this._sut.Refresh([oldFile.Object]);
		var addTask = this._sut.AddTagAsync([oldFile.Object], oldTag.Object);
		this._sut.Refresh([newFile1.Object, newFile2.Object]);
		addCompletion.SetResult();
		await addTask;

		this._sut.TargetFileCount.ShouldBe(2);
		this._sut.Tags.ShouldHaveSingleItem().Value.TagId.ShouldBe(2);
	}

	/// <summary>
	/// タグ削除の完了を待つ間に選択が変わった場合も、完了後のタグ一覧が現在の選択のものになることを検証します。
	/// </summary>
	[Fact]
	public async Task RemoveTagAsync_WhenSelectionChangesDuringRemove_ShowsCurrentSelection() {
		var oldTag = new Mock<ITagModel>();
		oldTag.SetupGet(x => x.TagId).Returns(1);
		var newTag = new Mock<ITagModel>();
		newTag.SetupGet(x => x.TagId).Returns(2);
		var oldFile = new Mock<IMediaItemModel>();
		oldFile.SetupGet(x => x.Tags).Returns([oldTag.Object]);
		var newFile = new Mock<IMediaItemModel>();
		newFile.SetupGet(x => x.Tags).Returns([newTag.Object]);

		var removeCompletion = new TaskCompletionSource();
		this._tagsManagerMock
			.Setup(x => x.RemoveTagAsync(It.IsAny<IMediaItemModel[]>(), It.IsAny<int>()))
			.Returns(removeCompletion.Task);

		this._sut.Refresh([oldFile.Object]);
		var removeTask = this._sut.RemoveTagAsync([oldFile.Object], 1);
		this._sut.Refresh([newFile.Object]);
		removeCompletion.SetResult();
		await removeTask;

		this._sut.TargetFileCount.ShouldBe(1);
		this._sut.Tags.ShouldHaveSingleItem().Value.TagId.ShouldBe(2);
	}

	/// <summary>
	/// 複数選択時は個別ファイルの変更通知を購読せず、再集計されないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_MultipleFiles_IgnoresIndividualChangedNotifications() {
		var changed1 = new Subject<Unit>();
		var changed2 = new Subject<Unit>();
		var tag = CreateTagMock(1, "風景", CreateCategoryMock(1, "カテゴリ").Object, usageCount: 10);
		var file1 = new Mock<IMediaItemModel>();
		file1.SetupGet(x => x.Tags).Returns([tag.Object]);
		file1.SetupGet(x => x.Changed).Returns(changed1);
		var file2 = new Mock<IMediaItemModel>();
		file2.SetupGet(x => x.Tags).Returns([]);
		file2.SetupGet(x => x.Changed).Returns(changed2);

		this._sut.Refresh([file1.Object, file2.Object]);
		var refreshedCount = 0;
		using var sub = this._sut.Refreshed.Subscribe(_ => refreshedCount++);

		changed1.OnNext(Unit.Default);
		changed2.OnNext(Unit.Default);

		refreshedCount.ShouldBe(0);
	}

	/// <summary>
	/// 単一選択時は変更通知が複数回届いても再集計が行われ、購読を張り直さないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_SingleFile_RefreshesWithoutResubscribingOnChanged() {
		using var context = new ManualSynchronizationContext();
		var subscribeCount = 0;
		var changedSubject = new Subject<Unit>();
		var countingChanged = Observable.Create<Unit>(observer => {
			subscribeCount++;
			return changedSubject.Subscribe(observer.OnNext, observer.OnErrorResume, observer.OnCompleted);
		});
		var tag = CreateTagMock(1, "風景", CreateCategoryMock(1, "カテゴリ").Object, usageCount: 10);
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Tags).Returns([tag.Object]);
		file.SetupGet(x => x.Changed).Returns(countingChanged);

		this._sut.Refresh([file.Object]);
		subscribeCount.ShouldBe(1);
		var refreshedCount = 0;
		using var sub = this._sut.Refreshed.Subscribe(_ => refreshedCount++);

		changedSubject.OnNext(Unit.Default);
		context.RunAll();
		changedSubject.OnNext(Unit.Default);
		context.RunAll();

		refreshedCount.ShouldBe(2);
		subscribeCount.ShouldBe(1);
	}
}