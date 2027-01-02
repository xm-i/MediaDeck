using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Tags;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="TagsDetailViewModel"/> の単体テスト。
/// </summary>
public sealed class TagsDetailViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="TagsDetailViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagsDetailViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// タグ名コピーコマンドを実行すると、対象タグ名がクリップボードサービスへ渡されることを検証します。
	/// </summary>
	[Fact]
	public void CopyTagNameCommand_CopiesTagNameToClipboard() {
		using var disposables = new CompositeDisposable();
		var clipboardMock = new Mock<IClipboardService>();
		var (vm, tagsManagerMock, tagModelFactoryMock) = CreateViewModel(clipboardMock.Object, disposables);
		var tagVm = CreateTagViewModel("風景", tagsManagerMock.Object, tagModelFactoryMock.Object, disposables);

		vm.CopyTagNameCommand.Execute(new ValueCountPair<TagViewModel>(tagVm, 3));

		clipboardMock.Verify(x => x.SetText("風景"), Times.Once);
	}

	/// <summary>
	/// タグでの検索は今の条件をすべて外してそのタグだけにし、追加先を指定したときは今の条件に足すことを検証します。
	/// </summary>
	[Fact]
	public void SearchByTag_ReplacesAllConditionsOrAddsToTarget() {
		using var disposables = new CompositeDisposable();
		var word = new WordSearchCondition { Word = "a" };
		var conditions = new ObservableList<ISearchCondition> { word };
		using var updateRequest = new Subject<Action<ObservableList<ISearchCondition>>>();
		using var subscription = updateRequest.Subscribe(x => x(conditions));
		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.SetupGet(x => x.UpdateRequest).Returns(updateRequest);
		var (vm, tagsManagerMock, tagModelFactoryMock) = CreateViewModel(new Mock<IClipboardService>().Object, disposables, notificationDispatcher: dispatcherMock.Object);
		var tagVm = CreateTagViewModel("風景", tagsManagerMock.Object, tagModelFactoryMock.Object, disposables);

		vm.SearchByTag(tagVm, SearchConditionRowTarget.FirstRow);

		conditions.Count.ShouldBe(2);
		conditions[0].ShouldBeSameAs(word);
		conditions[1].ShouldBeOfType<TagSearchCondition>();

		vm.SearchByTag(tagVm);

		conditions.ShouldHaveSingleItem().ShouldBeOfType<TagSearchCondition>().TagId.ShouldBe(tagVm.Model.TagId);
	}

	/// <summary>
	/// タグ名が空文字の場合、タグ名コピーコマンドがクリップボードサービスを呼び出さないことを検証します。
	/// </summary>
	[Fact]
	public void CopyTagNameCommand_DoesNothing_WhenTagNameIsEmpty() {
		using var disposables = new CompositeDisposable();
		var clipboardMock = new Mock<IClipboardService>();
		var (vm, tagsManagerMock, tagModelFactoryMock) = CreateViewModel(clipboardMock.Object, disposables);
		var tagVm = CreateTagViewModel(string.Empty, tagsManagerMock.Object, tagModelFactoryMock.Object, disposables);

		vm.CopyTagNameCommand.Execute(new ValueCountPair<TagViewModel>(tagVm, 1));

		clipboardMock.Verify(x => x.SetText(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// ペアの値が null（既定値）の場合、例外を投げずにクリップボードサービスを呼び出さないことを検証します。
	/// </summary>
	[Fact]
	public void CopyTagNameCommand_DoesNothing_WhenPairValueIsNull() {
		using var disposables = new CompositeDisposable();
		var clipboardMock = new Mock<IClipboardService>();
		var (vm, _, _) = CreateViewModel(clipboardMock.Object, disposables);

		vm.CopyTagNameCommand.Execute(default);

		clipboardMock.Verify(x => x.SetText(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 複数カテゴリのタグと未設定タグがカテゴリ単位でグループ化され、未設定が末尾・カラーインデックスが正しく割り当てられることを検証します。
	/// </summary>
	[Fact]
	public void TagGroups_GroupsByCategoryWithUnassignedLastAndColorIndices() {
		using var disposables = new CompositeDisposable();
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables);

		var cat2 = CreateCategoryMock(2, "背景", disposables);
		var cat7 = CreateCategoryMock(7, "イベント", disposables);
		var catNone = CreateCategoryMock(null, string.Empty, disposables);

		var tag2 = CreateTagMock(1, "空", cat2.Object, usageCount: 10, detail: string.Empty, disposables);
		var tag7 = CreateTagMock(2, "夏", cat7.Object, usageCount: 20, detail: string.Empty, disposables);
		var tagNone = CreateTagMock(3, "メモ", catNone.Object, usageCount: 5, detail: string.Empty, disposables);

		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns([tagNone.Object, tag7.Object, tag2.Object]);

		vm.TargetFiles.Value = [fileMock.Object];

		vm.HasTags.Value.ShouldBeTrue();
		vm.TotalTagCount.Value.ShouldBe(3);
		IReadOnlyList<TagDetailGroupViewModel> groups = vm.TagGroups;
		groups.Count.ShouldBe(3);

		groups[0].CategoryId.ShouldBe(2);
		groups[0].CategoryName.Value.ShouldBe("背景");
		groups[0].ColorIndex.ShouldBe(2);

		groups[1].CategoryId.ShouldBe(7);
		groups[1].CategoryName.Value.ShouldBe("イベント");
		groups[1].ColorIndex.ShouldBe(1);

		groups[2].CategoryId.ShouldBeNull();
		groups[2].CategoryName.Value.ShouldBe("TagCategory_Unassigned_Name");
		groups[2].ColorIndex.ShouldBe(0);
	}

	/// <summary>
	/// 複数アイテム選択時に全員一致タグと一部付与タグのフラグ・表示値が正しく切り替わることを検証します。
	/// </summary>
	[Fact]
	public void TagDetailItem_DistinguishesCommonAndPartialTags_InMultiSelection() {
		using var disposables = new CompositeDisposable();
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables);

		var cat = CreateCategoryMock(1, "カテゴリ", disposables);
		var commonTag = CreateTagMock(1, "共通", cat.Object, usageCount: 30, detail: string.Empty, disposables);
		var partialTag = CreateTagMock(2, "一部", cat.Object, usageCount: 15, detail: string.Empty, disposables);

		var file1 = new Mock<IMediaItemModel>();
		file1.SetupGet(x => x.Tags).Returns([commonTag.Object, partialTag.Object]);
		var file2 = new Mock<IMediaItemModel>();
		file2.SetupGet(x => x.Tags).Returns([commonTag.Object]);

		vm.TargetFiles.Value = [file1.Object, file2.Object];

		IReadOnlyList<TagDetailGroupViewModel> groups = vm.TagGroups;
		var items = groups[0].Items;
		items.Count.ShouldBe(2);

		var commonItem = items[0];
		commonItem.Tag.TagName.Value.ShouldBe("共通");
		commonItem.Tag.UsageCount.Value.ShouldBe(30);
		commonItem.IsPartial.ShouldBeFalse();
		commonItem.ChipOpacity.ShouldBe(1.0);

		var partialItem = items[1];
		partialItem.Tag.TagName.Value.ShouldBe("一部");
		partialItem.Tag.UsageCount.Value.ShouldBe(15);
		partialItem.IsPartial.ShouldBeTrue();
		partialItem.PartialCountText.ShouldBe("1");
		partialItem.ChipOpacity.ShouldBeLessThan(1.0);
	}

	/// <summary>
	/// ツールチップテキストが単一選択・複数選択・詳細の有無に応じて生成され、タグ名とカテゴリ名の変更に追従することを検証します。
	/// </summary>
	[Fact]
	public void TagDetailItem_ToolTipText_IncludesExpectedDetailsAndReactsToChanges() {
		using var disposables = new CompositeDisposable();
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables);

		var catChanged = new Subject<Unit>().AddTo(disposables);
		var categoryName = "初期カテゴリ";
		var cat = new Mock<ITagCategoryModel>();
		cat.SetupGet(x => x.TagCategoryId).Returns(1);
		cat.SetupGet(x => x.TagCategoryName).Returns(() => categoryName);
		cat.SetupGet(x => x.Changed).Returns(catChanged);

		var tagChanged = new Subject<Unit>().AddTo(disposables);
		var tagName = "山";
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(1);
		tag.SetupGet(x => x.TagName).Returns(() => tagName);
		tag.SetupGet(x => x.Detail).Returns("山の説明");
		tag.SetupGet(x => x.TagCategory).Returns(cat.Object);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(42).AddTo(disposables));
		tag.SetupGet(x => x.TagAliases).Returns([]);
		tag.SetupGet(x => x.Changed).Returns(tagChanged);

		var file1 = new Mock<IMediaItemModel>();
		file1.SetupGet(x => x.Tags).Returns([tag.Object]);

		vm.TargetFiles.Value = [file1.Object];

		IReadOnlyList<TagDetailGroupViewModel> groups = vm.TagGroups;
		var item = groups[0].Items[0];
		var expectedSingle = string.Join(
			Environment.NewLine,
			"山",
			"Details_TagToolTip_CategoryFormat",
			"Details_TagToolTip_UsageCountFormat",
			"山の説明",
			"Details_TagToolTip_Hint");
		item.ToolTipText.Value.ShouldBe(expectedSingle);

		var file2 = new Mock<IMediaItemModel>();
		file2.SetupGet(x => x.Tags).Returns([]);
		vm.TargetFiles.Value = [file1.Object, file2.Object];

		groups = vm.TagGroups;
		item = groups[0].Items[0];
		item.ToolTipText.Value.ShouldContain("Details_TagToolTip_AssignedCountFormat");

		tagName = "高い山";
		tagChanged.OnNext(Unit.Default);
		item.ToolTipText.Value.ShouldStartWith("高い山");

		categoryName = "新カテゴリ";
		catChanged.OnNext(Unit.Default);
		groups[0].CategoryName.Value.ShouldBe("新カテゴリ");
		item.CategoryName.Value.ShouldBe("新カテゴリ");
	}

	/// <summary>
	/// 対象ファイルの選択・選択解除に応じて HasTags と TotalTagCount が更新され、Dispose でリソースが解放されることを検証します。
	/// </summary>
	[Fact]
	public void EmptyStateAndDispose_BehaveProperly() {
		using var disposables = new CompositeDisposable();
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables);

		vm.HasTags.Value.ShouldBeFalse();
		vm.TotalTagCount.Value.ShouldBe(0);
		vm.TagGroups.ShouldBeEmpty();

		var cat = CreateCategoryMock(1, "カテゴリ", disposables);
		var tag = CreateTagMock(1, "タグ", cat.Object, usageCount: 1, detail: string.Empty, disposables);
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Tags).Returns([tag.Object]);

		vm.TargetFiles.Value = [fileMock.Object];
		vm.HasTags.Value.ShouldBeTrue();
		vm.TotalTagCount.Value.ShouldBe(1);

		vm.TargetFiles.Value = null;
		vm.HasTags.Value.ShouldBeFalse();
		vm.TotalTagCount.Value.ShouldBe(0);
		vm.TagGroups.ShouldBeEmpty();

		vm.TargetFiles.Value = [fileMock.Object];
		IReadOnlyList<TagDetailGroupViewModel> groups = vm.TagGroups;
		var group = groups[0];
		var item = group.Items[0];
		vm.Dispose();
		group.CategoryName.IsDisposed.ShouldBeTrue();
		item.ToolTipText.IsDisposed.ShouldBeTrue();
		vm.TagGroups.ShouldBeEmpty();
	}

	/// <summary>
	/// 削除ボタンのツールチップがタグ名の変更に追従することを検証します。
	/// </summary>
	[Fact]
	public void TagDetailItem_RemoveToolTip_UpdatesWhenTagNameChanges() {
		using var disposables = new CompositeDisposable();
		var stringProviderMock = new Mock<MediaDeck.Composition.Interfaces.IStringProvider>();
		stringProviderMock.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		stringProviderMock.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => $"{key}({string.Join('|', args)})");
		stringProviderMock.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => $"{key}({string.Join('|', args)})");
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables, stringProviderMock.Object);

		var cat = CreateCategoryMock(1, "カテゴリ", disposables);
		var tagChanged = new Subject<Unit>().AddTo(disposables);
		var tagName = "山";
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(1);
		tag.SetupGet(x => x.TagName).Returns(() => tagName);
		tag.SetupGet(x => x.Detail).Returns(string.Empty);
		tag.SetupGet(x => x.TagCategory).Returns(cat.Object);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(1).AddTo(disposables));
		tag.SetupGet(x => x.TagAliases).Returns([]);
		tag.SetupGet(x => x.Changed).Returns(tagChanged);

		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Tags).Returns([tag.Object]);

		vm.TargetFiles.Value = [file.Object];
		IReadOnlyList<TagDetailGroupViewModel> groups = vm.TagGroups;
		var item = groups[0].Items[0];
		item.RemoveToolTip.Value.ShouldBe("DisplayItems_RemoveFormat(山)");

		tagName = "高い山";
		tagChanged.OnNext(Unit.Default);
		item.RemoveToolTip.Value.ShouldBe("DisplayItems_RemoveFormat(高い山)");
	}

	/// <summary>
	/// <see cref="TagsDetailViewModel.ClearInput"/> を呼ぶと入力欄のテキストが空に戻ることを検証します。
	/// </summary>
	[Fact]
	public void ClearInput_ResetsTextToEmpty() {
		using var disposables = new CompositeDisposable();
		var (vm, _, _) = CreateViewModel(new Mock<IClipboardService>().Object, disposables);
		vm.Text.Value = "風景";

		vm.ClearInput();

		vm.Text.Value.ShouldBeEmpty();
	}

	private static Mock<ITagCategoryModel> CreateCategoryMock(int? categoryId, string name, CompositeDisposable disposables) {
		var mock = new Mock<ITagCategoryModel>();
		mock.SetupGet(x => x.TagCategoryId).Returns(categoryId);
		mock.SetupGet(x => x.TagCategoryName).Returns(name);
		mock.SetupGet(x => x.Changed).Returns(new Subject<Unit>().AddTo(disposables));
		return mock;
	}

	private static Mock<ITagModel> CreateTagMock(
		int tagId,
		string tagName,
		ITagCategoryModel category,
		int usageCount,
		string detail,
		CompositeDisposable disposables) {
		var mock = new Mock<ITagModel>();
		mock.SetupGet(x => x.TagId).Returns(tagId);
		mock.SetupGet(x => x.TagName).Returns(tagName);
		mock.SetupGet(x => x.Detail).Returns(detail);
		mock.SetupGet(x => x.TagCategory).Returns(category);
		mock.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(usageCount).AddTo(disposables));
		mock.SetupGet(x => x.TagAliases).Returns([]);
		mock.SetupGet(x => x.Changed).Returns(new Subject<Unit>().AddTo(disposables));
		return mock;
	}

	private static (TagsDetailViewModel ViewModel, Mock<ITagsManager> TagsManagerMock, Mock<ITagModelFactory> TagModelFactoryMock) CreateViewModel(
		IClipboardService clipboardService,
		CompositeDisposable disposables,
		MediaDeck.Composition.Interfaces.IStringProvider? stringProvider = null,
		ISearchConditionNotificationDispatcher? notificationDispatcher = null) {
		var tagsManagerMock = new Mock<ITagsManager>();
		tagsManagerMock.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());
		tagsManagerMock.Setup(x => x.TagCategories).Returns(new ObservableList<ITagCategoryModel>());

		var model = new TagsDetailModel(tagsManagerMock.Object).AddTo(disposables);
		var tagModelFactoryMock = new Mock<ITagModelFactory>();

		var vm = new TagsDetailViewModel(
			model,
			notificationDispatcher ?? new Mock<ISearchConditionNotificationDispatcher>().Object,
			tagModelFactoryMock.Object,
			clipboardService,
			stringProvider ?? new StubStringProvider()).AddTo(disposables);

		return (vm, tagsManagerMock, tagModelFactoryMock);
	}

	private static TagViewModel CreateTagViewModel(
		string tagName,
		ITagsManager tagsManager,
		ITagModelFactory tagModelFactory,
		CompositeDisposable disposables) {
		var usageCount = new ReactiveProperty<int>(1).AddTo(disposables);
		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagName).Returns(tagName);
		tagMock.SetupGet(x => x.Detail).Returns(string.Empty);
		tagMock.SetupGet(x => x.UsageCount).Returns(usageCount);
		tagMock.SetupGet(x => x.TagAliases).Returns([]);

		return new TagViewModel(null, tagMock.Object, tagsManager, tagModelFactory).AddTo(disposables);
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