using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.ViewModels.Tags;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tags;

/// <summary>
/// タグを統合するダイアログ（<see cref="TagMergeDialogViewModel"/>）と、統合したあとのタグ管理画面の単体テスト。
/// </summary>
public sealed class TagMergeDialogViewModelTests : IDisposable {
	private readonly UiThreadSynchronizationContext _uiThread = new();
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly TagModelFactory _tagModelFactory;
	private readonly TagsManager _tagsManager;
	private readonly IStringProvider _stringProvider = CreateStringProvider();
	private readonly TagMergeDialogViewModel _sut;

	/// <summary>
	/// <see cref="TagMergeDialogViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagMergeDialogViewModelTests() {
		this._tagModelFactory = new TagModelFactory(this._stringProvider);
		this._tagsManager = new TagsManager(this._dbFactory, this._tagModelFactory, this._writeCoordinator);
		this._sut = new TagMergeDialogViewModel(this._tagsManager, this._stringProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._tagsManager.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
		this._uiThread.Dispose();
	}

	/// <summary>
	/// 統合先を選ぶと、消えるタグの今の内容と統合先の統合後の内容が並び、変わる行にだけ印が付くことを検証します。
	/// </summary>
	[Fact]
	public async Task SelectTarget_ShowsRemovedTagAndChangesOfTarget() {
		await this._uiThread;
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, 4).Select(x => TestMediaItems.Create(x))]);
		await this._tagsManager.InitializeAsync();
		var animals = await this._tagsManager.CreateTagCategoryAsync("動物");
		var source = await this.CreateTagAsync("ネコ", "ねこ", "source detail", null, ("Cat", null), ("", null));
		var target = await this.CreateTagAsync("猫", "びょう", "", animals.TagCategoryId, ("にゃんこ", null), ("cat", "きゃっと"));
		await this._tagsManager.SetParentTagAsync(await this.CreateTagAsync("ミケ"), source);
		await this._tagsManager.SetParentTagAsync(await this.CreateTagAsync("黒猫"), target);
		await this._tagsManager.SetParentTagAsync(await this.CreateTagAsync("白猫"), target);
		await this._tagsManager.AddTagAsync(CreateFiles(1, 2, 3), source);
		await this._tagsManager.AddTagAsync(CreateFiles(3, 4), target);
		this._sut.Initialize(source);
		this._sut.DialogTitle.Value.ShouldBe("title:ネコ");
		this._sut.CanMerge.Value.ShouldBeFalse();

		await this._sut.SelectTargetAsync(target);

		this._sut.CanMerge.Value.ShouldBeTrue();
		var comparison = this._sut.Comparison.Value.ShouldNotBeNull();
		(comparison.SourceName, comparison.TargetName, comparison.HasNote).ShouldBe(("ネコ", "猫", false));
		FormatRows(comparison.SourceRows).ShouldBe([
			"Ruby: ねこ",
			"Category: カテゴリなし",
			"Detail: source detail",
			"Aliases: Cat",
			"ChildTags: ミケ",
			"Files: 3 件",
		]);
		FormatRows(comparison.TargetRows).ShouldBe([
			"Ruby: びょう",
			"Category: 動物",
			"Detail: (none)",
			"*Aliases: にゃんこ, cat (読み きゃっと) / [+ ネコ (読み ねこ)]",
			"*ChildTags: 黒猫, 白猫 / [+ ミケ]",
			"*Files: [2 件 → 4 件] / (1 件は両方)",
		]);
		// 消えるタグの説明だけ、写せるように選択できる
		comparison.SourceRows.Concat(comparison.TargetRows).SelectMany(x => x.Lines).Where(x => x.IsSelectable).Select(x => x.Text).ShouldBe(["source detail"]);
	}

	/// <summary>
	/// 親子関係にあるタグどうしの統合で、変わる親タグや、なくなる子タグ、統合先の子にならないタグを示すことを検証します。
	/// 「生き物 › 哺乳類 › 猫」の順の親子で確かめます。
	/// </summary>
	/// <param name="sourceName">消えるタグ</param>
	/// <param name="targetName">統合先のタグ</param>
	/// <param name="expectedParent">統合先の親タグの行</param>
	/// <param name="expectedChildren">統合先の子タグの行</param>
	/// <param name="expectedNote">説明</param>
	[Theory]
	[InlineData("哺乳類", "猫", "*ParentTag: [哺乳類 → 生き物]", "ChildTags: (none)", "")]
	[InlineData("生き物", "哺乳類", "*ParentTag: [生き物 → none]", "ChildTags: 猫", "")]
	[InlineData("生き物", "猫", "ParentTag: 哺乳類", "ChildTags: (none)", "note:哺乳類,猫")]
	[InlineData("哺乳類", "生き物", "ParentTag: (none)", "*ChildTags: -哺乳類 / [+ 猫]", "")]
	[InlineData("猫", "生き物", "ParentTag: (none)", "ChildTags: 哺乳類", "")]
	public async Task SelectTarget_WithinSameTree_ShowsHierarchyChanges(string sourceName, string targetName, string expectedParent, string expectedChildren, string expectedNote) {
		await this._uiThread;
		await this._tagsManager.InitializeAsync();
		await this.CreateTagAsync("生き物");
		await this._tagsManager.SetParentTagAsync(await this.CreateTagAsync("哺乳類"), this.FindTag("生き物"));
		await this._tagsManager.SetParentTagAsync(await this.CreateTagAsync("猫"), this.FindTag("哺乳類"));
		this._sut.Initialize(this.FindTag(sourceName));

		await this._sut.SelectTargetAsync(this.FindTag(targetName));

		var comparison = this._sut.Comparison.Value.ShouldNotBeNull();
		var rows = FormatRows(comparison.TargetRows);
		rows.ShouldContain(expectedParent);
		rows.ShouldContain(expectedChildren);
		comparison.Note.ShouldBe(expectedNote);
	}

	/// <summary>
	/// 統合先の候補に、統合するタグ自身が含まれず、読みやエイリアスでも見つかることを検証します。
	/// </summary>
	[Fact]
	public async Task GetTargetCandidates_ExcludesSourceAndMatchesRubyAndAlias() {
		await this._uiThread;
		await this._tagsManager.InitializeAsync();
		var source = await this.CreateTagAsync("ネコ", "ねこ");
		await this.CreateTagAsync("猫", "ねこ");
		await this.CreateTagAsync("三毛", null, "", null, ("みけねこ", null));
		await this.CreateTagAsync("犬", "いぬ");
		this._sut.Initialize(source);

		this._sut.GetTargetCandidates("ねこ").Select(x => x.TagName).ShouldBe(["猫", "三毛"], ignoreOrder: true);
		this._sut.GetTargetCandidates(null).Count.ShouldBe(3);
	}

	/// <summary>
	/// 選び直したときに、先に選んだタグのイメージがあとから届いても表示しないことを検証します。
	/// 選ぶ前に戻したときは、イメージが消えて統合できなくなります。
	/// </summary>
	[Fact]
	public async Task SelectTarget_IgnoresResultOfPreviousSelection() {
		await this._uiThread;
		var source = CreateTagStub(1, "ネコ");
		var first = CreateTagStub(2, "猫");
		var second = CreateTagStub(3, "犬");
		var firstResult = new TaskCompletionSource<TagMergePreview?>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel> { source, first, second });
		tagsManager.Setup(x => x.CreateMergePreviewAsync(source, first, It.IsAny<CancellationToken>())).Returns(firstResult.Task);
		tagsManager.Setup(x => x.CreateMergePreviewAsync(source, second, It.IsAny<CancellationToken>())).ReturnsAsync(CreatePreview(source, second));
		using var sut = new TagMergeDialogViewModel(tagsManager.Object, this._stringProvider);
		sut.Initialize(source);

		var firstSelection = sut.SelectTargetAsync(first);
		await sut.SelectTargetAsync(second);
		firstResult.SetResult(CreatePreview(source, first));
		await firstSelection;

		sut.Comparison.Value.ShouldNotBeNull().TargetName.ShouldBe("犬");
		sut.IsTargetName(" 犬 ").ShouldBeTrue();
		sut.IsTargetName("猫").ShouldBeFalse();
		await sut.SelectTargetAsync(null);
		sut.IsTargetName("犬").ShouldBeFalse();
		sut.Comparison.Value.ShouldBeNull();
		sut.CanMerge.Value.ShouldBeFalse();
		(await sut.MergeAsync()).ShouldBeFalse();
		tagsManager.Verify(x => x.MergeTagAsync(It.IsAny<ITagModel>(), It.IsAny<ITagModel>()), Times.Never);
	}

	/// <summary>
	/// 統合が終わる前に統合ボタンをもう一度押しても、統合が 1 回だけになることを検証します。
	/// </summary>
	[Fact]
	public async Task Merge_WhileMerging_IsIgnored() {
		await this._uiThread;
		var source = CreateTagStub(1, "ネコ");
		var target = CreateTagStub(2, "猫");
		var mergeResult = new TaskCompletionSource<bool>();
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel> { source, target });
		tagsManager.Setup(x => x.CreateMergePreviewAsync(source, target, It.IsAny<CancellationToken>())).ReturnsAsync(CreatePreview(source, target));
		tagsManager.Setup(x => x.MergeTagAsync(source, target)).Returns(mergeResult.Task);
		using var sut = new TagMergeDialogViewModel(tagsManager.Object, this._stringProvider);
		sut.Initialize(source);
		await sut.SelectTargetAsync(target);

		var firstMerge = sut.MergeAsync();
		(await sut.MergeAsync()).ShouldBeFalse();
		sut.MergedTarget.ShouldBeNull();
		mergeResult.SetResult(true);

		(await firstMerge).ShouldBeTrue();
		sut.MergedTarget.ShouldBe(target);
		tagsManager.Verify(x => x.MergeTagAsync(source, target), Times.Once);
	}

	/// <summary>
	/// 統合したあとのタグ管理画面で、消えたタグの選択が外れ、統合先のエイリアスの一覧に元の名前が加わることを検証します。
	/// そのあと統合先を編集して保存しても、加わったエイリアスは消えません。
	/// </summary>
	[Fact]
	public async Task Merge_UpdatesTagManager() {
		await this._uiThread;
		await this._tagsManager.InitializeAsync();
		var source = await this.CreateTagAsync("ネコ", "ねこ");
		var target = await this.CreateTagAsync("猫", null, "", null, ("にゃんこ", null));
		using var tagManager = new TagManagerViewModel(this._tagsManager, this._tagModelFactory, this._stringProvider);
		tagManager.SelectTag(source.TagId);
		var category = tagManager.SelectedTagCategory.Value.ShouldNotBeNull();
		category.SelectedTag.Value.ShouldNotBeNull().Model.ShouldBe(source);
		this._sut.Initialize(source);
		await this._sut.SelectTargetAsync(target);

		(await this._sut.MergeAsync()).ShouldBeTrue();

		category.SelectedTag.Value.ShouldBeNull();
		tagManager.SelectTag(target.TagId);
		var targetViewModel = category.SelectedTag.Value.ShouldNotBeNull();
		targetViewModel.TagAliases.Select(x => (x.Alias.Value, x.Ruby.Value)).ShouldBe([("にゃんこ", ""), ("ネコ", "ねこ")]);

		targetViewModel.Detail.Value = "edited";
		await targetViewModel.SavePendingChangesAsync();
		target.Detail.ShouldBe("edited");
		target.TagAliases.Select(x => (x.Alias, x.Ruby)).ShouldBe([("にゃんこ", null), ("ネコ", "ねこ")]);
	}

	/// <summary>
	/// 入力した直後の変更を、自動保存を待たずに保存できることを検証します。
	/// 統合のダイアログを開く前に保存しないと、入力する前の名前がエイリアスになってしまいます。
	/// </summary>
	[Fact]
	public async Task SavePendingChanges_SavesInputImmediately() {
		await this._uiThread;
		await this._tagsManager.InitializeAsync();
		var tag = await this.CreateTagAsync("ネコ");
		using var tagManager = new TagManagerViewModel(this._tagsManager, this._tagModelFactory, this._stringProvider);
		tagManager.SelectTag(tag.TagId);
		var viewModel = tagManager.SelectedTagCategory.Value!.SelectedTag.Value.ShouldNotBeNull();

		viewModel.TagName.Value = "ねこ";
		viewModel.Ruby.Value = "neko";
		await viewModel.SavePendingChangesAsync();

		(tag.TagName, tag.Ruby).ShouldBe(("ねこ", "neko"));
	}

	private async Task<ITagModel> CreateTagAsync(string name, string? ruby = null, string detail = "", int? categoryId = null, params (string Alias, string? Ruby)[] aliases) {
		return (await this._tagsManager.CreateTagImmediatelyAsync(categoryId, name, ruby, detail, aliases.Select(x => new TagAliasModel { Alias = x.Alias, Ruby = x.Ruby }))).ShouldNotBeNull();
	}

	private ITagModel FindTag(string name) {
		return this._tagsManager.Tags.Single(x => x.TagName == name);
	}

	private static IMediaItemModel[] CreateFiles(params long[] ids) {
		return [.. ids.Select(x => new TestFileModel { Id = x })];
	}

	private static ITagModel CreateTagStub(int tagId, string name) {
		return Mock.Of<ITagModel>(x =>
			x.TagId == tagId
			&& x.TagName == name
			&& x.Detail == ""
			&& x.TagAliases == new List<ITagAliasModel>()
			&& x.TagCategory == Mock.Of<ITagCategoryModel>(c => c.TagCategoryName == "category"));
	}

	private static TagMergePreview CreatePreview(ITagModel source, ITagModel target) {
		return new TagMergePreview(new TagMergePlan(source, target, [], [], null), 0, 0, 0);
	}

	/// <summary>
	/// 表示する行を「見出し: 内容 / 内容」の形にします。変わる行の頭には「*」を付け、内容は種類ごとに記号で囲みます。
	/// </summary>
	/// <param name="rows">表示する行</param>
	/// <returns>行ごとの文字列</returns>
	private static string[] FormatRows(IEnumerable<TagMergeRow> rows) {
		return [.. rows.Select(x => $"{(x.IsChanged ? "*" : "")}{x.Label}: {string.Join(" / ", x.Lines.Select(FormatLine))}")];
	}

	private static string FormatLine(TagMergeLine line) {
		return line.Kind switch {
			TagMergeLineKind.Changed => $"[{line.Text}]",
			TagMergeLineKind.Removed => $"-{line.Text}",
			TagMergeLineKind.Muted => $"({line.Text})",
			_ => line.Text
		};
	}

	/// <summary>
	/// ダイアログの文言だけを短い書式で返し、ほかはキーをそのまま返す文字列プロバイダーを作ります。
	/// </summary>
	/// <returns>文字列プロバイダー</returns>
	private static IStringProvider CreateStringProvider() {
		var formats = new Dictionary<string, string> {
			["TagMergeDialog_TitleFormat"] = "title:{0}",
			["TagMergeDialog_None"] = "none",
			["TagMergeDialog_RubyFormat"] = "読み {0}",
			["TagMergeDialog_ChangeFormat"] = "{0} → {1}",
			["TagMergeDialog_ReparentedChildNote"] = "note:{0},{1}",
			["TagMergeDialog_SharedFilesFormat"] = "{0} 件は両方",
			["Common_ItemCountFormat"] = "{0} 件",
			["TagCategory_Unassigned_Name"] = "カテゴリなし",
		};
		var mock = new Mock<IStringProvider>();
		mock.Setup(x => x.GetString(It.IsAny<string>()))
			.Returns((string key) => formats.GetValueOrDefault(key, key.Replace("TagMergeDialog_", string.Empty)));
		mock.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => string.Format(formats.GetValueOrDefault(key, key), args));
		mock.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => string.Format(formats.GetValueOrDefault(key, key), args));
		return mock.Object;
	}
}