using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.Store.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tags;

/// <summary>
/// タグの統合（<see cref="TagsManager.MergeTagAsync"/>）で、データベース・メモリ上のタグ・保存した検索条件がそろって統合先に変わることを検証するテスト。
/// </summary>
public sealed class TagsManagerMergeTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly ServiceProvider _provider;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;
	private readonly SearchConditionSerializer _serializer;
	private readonly TagsManager _sut;

	/// <summary>
	/// <see cref="TagsManagerMergeTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagsManagerMergeTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
		services.AddSingleton<ITagsManager>(_ => this._sut!);
		this._provider = services.BuildServiceProvider();
		this._searchDefinitions = this._provider.GetRequiredService<SearchDefinitionsConfigModel>();
		this._serializer = new SearchConditionSerializer(this._provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<SearchConditionSerializer>.Instance);
		this._sut = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator, this._searchDefinitions, this._serializer);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._provider.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// ファイルに付いたタグが統合先に付け替わり、両方付いていたファイルでも重ならず、使用数が合うことを検証します。
	/// 統合の前に見せる内容も、同じ数になります。
	/// </summary>
	[Fact]
	public async Task MergeTag_MovesFilesWithoutDuplicates() {
		await this.InitializeAsync(5);
		var source = await this.CreateTagAsync("ネコ", "ねこ");
		var target = await this.CreateTagAsync("猫");
		var other = await this.CreateTagAsync("犬");
		await this._sut.AddTagAsync(CreateFiles(1, 2, 3), source);
		await this._sut.AddTagAsync(CreateFiles(3, 4), target);
		await this._sut.AddTagAsync(CreateFiles(1, 5), other);

		var preview = (await this._sut.CreateMergePreviewAsync(source, target)).ShouldNotBeNull();
		(preview.SourceFileCount, preview.TargetFileCount, preview.SharedFileCount, preview.MergedFileCount).ShouldBe((3, 2, 1, 4));
		// 見せるだけでは何も変わらない
		(await this.GetTaggedItemIdsAsync(source.TagId)).ShouldBe([1, 2, 3]);

		(await this._sut.MergeTagAsync(source, target)).ShouldBeTrue();

		(await this.GetTaggedItemIdsAsync(target.TagId)).ShouldBe([1, 2, 3, 4]);
		(await this.GetTaggedItemIdsAsync(source.TagId)).ShouldBeEmpty();
		(await this.GetTaggedItemIdsAsync(other.TagId)).ShouldBe([1, 5]);
		target.UsageCount.Value.ShouldBe(4);
		other.UsageCount.Value.ShouldBe(2);
		this._sut.Tags.ShouldBe([target, other]);
		this._sut.NoCategory.Tags.ShouldBe([target, other]);
		this._sut.FindTagById(source.TagId).ShouldBeNull();
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.Tags.Select(x => x.TagName).OrderBy(x => x).ToArrayAsync()).ShouldBe(["犬", "猫"]);
	}

	/// <summary>
	/// 元のタグの名前・読み・エイリアスが統合先のエイリアスになり、元の名前や読みで統合先が見つかることを検証します。
	/// 統合先の名前・読み・カテゴリ・説明は変わりません。
	/// </summary>
	[Fact]
	public async Task MergeTag_KeepsNamesAsAliasesAndTargetProperties() {
		await this.InitializeAsync();
		var animals = await this._sut.CreateTagCategoryAsync("動物");
		var source = await this.CreateTagAsync("ネコ", "ねこ", "source detail", ("Cat", null));
		var target = (await this._sut.CreateTagImmediatelyAsync(animals.TagCategoryId, "猫", "びょう", "target detail", [CreateAlias("にゃんこ", null)])).ShouldNotBeNull();

		await this._sut.MergeTagAsync(source, target);

		(target.TagName, target.Ruby, target.Detail, target.TagCategory).ShouldBe(("猫", "びょう", "target detail", animals));
		target.TagAliases.Select(x => (x.Alias, x.Ruby)).ShouldBe([("にゃんこ", null), ("ネコ", "ねこ"), ("Cat", null)]);
		target.MatchesFilter("ネコ", out _).ShouldBeTrue();
		target.MatchesFilter("ねこ", out _).ShouldBeTrue();
		await using var db = await this._dbFactory.CreateDbContextAsync();
		var saved = await db.Tags.Include(x => x.TagAliases).SingleAsync();
		(saved.TagName, saved.Ruby, saved.Detail, saved.TagCategoryId).ShouldBe(("猫", "びょう", "target detail", animals.TagCategoryId));
		saved.TagAliases.OrderBy(x => x.TagAliasId).Select(x => (x.TagAliasId, x.Alias, x.Ruby)).ShouldBe([(0, "にゃんこ", null), (1, "ネコ", "ねこ"), (2, "Cat", null)]);
		(await db.TagAliases.CountAsync()).ShouldBe(3);
	}

	/// <summary>
	/// 子タグが統合先に移り、統合先が元のタグの子孫でも、親子関係が輪にならないことを検証します。
	/// </summary>
	/// <param name="targetName">統合先のタグ</param>
	/// <param name="expected">統合後の「タグ:親」の一覧</param>
	[Theory]
	// 生き物 › 動物 › 哺乳類 › 猫、動物 › 鳥 の「動物」を統合する
	[InlineData("石", "哺乳類:石 猫:哺乳類 生き物: 石: 鳥:石")]
	[InlineData("生き物", "哺乳類:生き物 猫:哺乳類 生き物: 石: 鳥:生き物")]
	[InlineData("哺乳類", "哺乳類:生き物 猫:哺乳類 生き物: 石: 鳥:哺乳類")]
	[InlineData("猫", "哺乳類:生き物 猫:哺乳類 生き物: 石: 鳥:猫")]
	public async Task MergeTag_MovesChildrenWithoutCycle(string targetName, string expected) {
		await this.InitializeAsync();
		var life = await this.CreateTagAsync("生き物");
		var source = await this.CreateTagAsync("動物");
		var mammal = await this.CreateTagAsync("哺乳類");
		var cat = await this.CreateTagAsync("猫");
		var bird = await this.CreateTagAsync("鳥");
		await this.CreateTagAsync("石");
		await this._sut.SetParentTagAsync(source, life);
		await this._sut.SetParentTagAsync(mammal, source);
		await this._sut.SetParentTagAsync(cat, mammal);
		await this._sut.SetParentTagAsync(bird, source);
		var hierarchyChanged = 0;
		using var _ = this._sut.TagHierarchyChanged.Subscribe(_ => hierarchyChanged++);
		var target = this._sut.Tags.Single(x => x.TagName == targetName);
		var preview = (await this._sut.CreateMergePreviewAsync(source, target)).ShouldNotBeNull();

		await this._sut.MergeTagAsync(source, target);

		this.FormatParents(this._sut.Tags.Select(x => (x.TagId, x.TagName, x.ParentTagId))).ShouldBe(expected);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		this.FormatParents((await db.Tags.ToArrayAsync()).Select(x => (x.TagId, x.TagName, x.ParentTagId))).ShouldBe(expected);
		target.ParentTagId.ShouldBe(preview.Plan.TargetParentTagId);
		preview.Plan.AddedChildren.ShouldAllBe(x => x.ParentTagId == target.TagId);
		hierarchyChanged.ShouldBe(1);
	}

	/// <summary>
	/// 自分自身や、すでに削除されたタグとの統合では、何も変えないことを検証します。
	/// </summary>
	[Fact]
	public async Task MergeTag_WithSelfOrDeletedTag_ChangesNothing() {
		await this.InitializeAsync();
		var tag = await this.CreateTagAsync("猫");
		var deleted = await this.CreateTagAsync("ネコ");
		await this._sut.DeleteTagAsync(deleted);

		(await this._sut.MergeTagAsync(tag, tag)).ShouldBeFalse();
		(await this._sut.MergeTagAsync(tag, deleted)).ShouldBeFalse();
		(await this._sut.MergeTagAsync(deleted, tag)).ShouldBeFalse();
		(await this._sut.CreateMergePreviewAsync(tag, tag)).ShouldBeNull();

		this._sut.Tags.ShouldBe([tag]);
		tag.TagAliases.ShouldBeEmpty();
	}

	/// <summary>
	/// 途中で保存に失敗したとき、データベースもメモリ上の状態も元のままになることを検証します。
	/// </summary>
	[Fact]
	public async Task MergeTag_WhenSaveFails_ChangesNothing() {
		await this.InitializeAsync(2);
		var source = await this.CreateTagAsync("ネコ", "ねこ");
		var child = await this.CreateTagAsync("三毛猫");
		await this._sut.SetParentTagAsync(child, source);
		var target = await this.CreateTagAsync("猫");
		await this._sut.AddTagAsync(CreateFiles(1, 2), source);
		var filter = this.AddSavedFilter(new TagFilterItemObject { TagId = source.TagId, TagName = "ネコ" });
		var notified = 0;
		using var _ = this._sut.TagMerged.Subscribe(_ => notified++);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			// ファイルのタグや親子関係を書き換えたあとの、最後の削除で失敗させる
			await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectDelete BEFORE DELETE ON Tags BEGIN SELECT RAISE(ABORT, 'rejected'); END;");
		}

		await Should.ThrowAsync<DbUpdateException>(() => this._sut.MergeTagAsync(source, target));

		(await this.GetTaggedItemIdsAsync(source.TagId)).ShouldBe([1, 2]);
		(await this.GetTaggedItemIdsAsync(target.TagId)).ShouldBeEmpty();
		this._sut.Tags.ShouldBe([source, child, target]);
		child.ParentTagId.ShouldBe(source.TagId);
		target.TagAliases.ShouldBeEmpty();
		target.UsageCount.Value.ShouldBe(0);
		source.MergedInto.ShouldBeNull();
		filter.FilterItemObjects.ShouldHaveSingleItem().ShouldBeOfType<TagFilterItemObject>().TagId.ShouldBe(source.TagId);
		notified.ShouldBe(0);
		await using var context = await this._dbFactory.CreateDbContextAsync();
		(await context.Tags.SingleAsync(x => x.TagId == child.TagId)).ParentTagId.ShouldBe(source.TagId);
		(await context.TagAliases.AnyAsync()).ShouldBeFalse();
	}

	/// <summary>
	/// 保存したフィルターの条件が統合先のタグに変わり、同じ条件が重なる場合は 1 つになることを検証します。
	/// </summary>
	[Fact]
	public async Task MergeTag_ReplacesTagInSavedFilters() {
		await this.InitializeAsync();
		var source = await this.CreateTagAsync("ネコ");
		var target = await this.CreateTagAsync("猫");
		var excluded = this.AddSavedFilter(
			new RateFilterItemObject { Rate = 3 },
			new TagFilterItemObject { TagId = source.TagId, TagName = "ネコ", SearchType = SearchTypeInclude.Exclude });
		var both = this.AddSavedFilter(
			new TagFilterItemObject { TagId = source.TagId, TagName = "ネコ" },
			new TagFilterItemObject { TagId = target.TagId, TagName = "猫" });

		await this._sut.MergeTagAsync(source, target);

		excluded.FilterItemObjects.Count.ShouldBe(2);
		var item = excluded.FilterItemObjects[1].ShouldBeOfType<TagFilterItemObject>();
		(item.TagId, item.TagName, item.SearchType).ShouldBe((target.TagId, "猫", SearchTypeInclude.Exclude));
		both.FilterItemObjects.ShouldHaveSingleItem().ShouldBeOfType<TagFilterItemObject>().TagId.ShouldBe(target.TagId);
	}

	/// <summary>
	/// スマートアルバムに保存した検索条件が統合先のタグに変わり、関係のないスマートアルバムは保存した内容のまま残ることを検証します。
	/// </summary>
	[Fact]
	public async Task MergeTag_ReplacesTagInSmartAlbums() {
		await this.InitializeAsync();
		var source = await this.CreateTagAsync("ネコ");
		var target = await this.CreateTagAsync("猫");
		const string unreadable = "[{broken";
		var unrelated = this._serializer.Serialize([new TagSearchCondition(this._sut) { TagId = target.TagId }]);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Albums.AddRange(
				new Album {
					Path = "smart",
					SmartSearchConditionJson = this._serializer.Serialize([
						new TagSearchCondition(this._sut) { TagId = source.TagId, IsExcluded = true },
						new WordSearchCondition { Word = "sea" },
					])
				},
				new Album { Path = "unrelated", SmartSearchConditionJson = unrelated },
				new Album { Path = "unreadable", SmartSearchConditionJson = unreadable },
				new Album { Path = "normal" });
			await db.SaveChangesAsync();
		}

		await this._sut.MergeTagAsync(source, target);

		await using var context = await this._dbFactory.CreateDbContextAsync();
		var saved = await context.Albums.ToDictionaryAsync(x => x.Path, x => x.SmartSearchConditionJson);
		this._serializer.Deserialize(saved["smart"].ShouldNotBeNull()).Select(x => x.DisplayText).ShouldBe(["NOT TagName=猫", "Word=sea"]);
		saved["unrelated"].ShouldBe(unrelated);
		saved["unreadable"].ShouldBe(unreadable);
		saved["normal"].ShouldBeNull();
	}

	/// <summary>
	/// 統合の通知が、データベースへの反映のあと、元のタグが一覧から消える前に届くことを検証します。
	/// 検索条件などは、この通知で統合先に付け替えて検索し直すため、この時点で統合先の子孫のタグもそろっている必要があります。
	/// </summary>
	[Fact]
	public async Task MergeTag_NotifiesBeforeSourceIsRemoved() {
		await this.InitializeAsync(1);
		var source = await this.CreateTagAsync("ネコ");
		var child = await this.CreateTagAsync("三毛猫");
		await this._sut.SetParentTagAsync(child, source);
		var target = await this.CreateTagAsync("猫");
		await this._sut.AddTagAsync(CreateFiles(1), source);
		var events = new List<string>();
		using var merged = this._sut.TagMerged.Subscribe(x => {
			events.Add("merged");
			(x.Source, x.Target).ShouldBe((source, target));
			this._sut.Tags.ShouldContain(source);
			this._sut.GetSelfAndDescendantTagIds(target.TagId).ShouldBe([target.TagId, child.TagId]);
			using var db = this._dbFactory.CreateDbContext();
			db.MediaItemTags.Count(t => t.TagId == target.TagId).ShouldBe(1);
		});
		using var removed = this._sut.Tags.ObserveRemove().Subscribe(_ => events.Add("removed"));
		using var changed = this._sut.TagChanged.Subscribe(x => events.Add($"changed:{x.TagName}"));

		await this._sut.MergeTagAsync(source, target);

		events.ShouldBe(["merged", "removed", "changed:三毛猫", "changed:猫"]);
	}

	/// <summary>
	/// 続けて統合しても、読み込み済みのファイルが持つ古いタグから、最後に残ったタグをたどれることを検証します。
	/// </summary>
	[Fact]
	public async Task MergeTag_Twice_StaleTagsResolveToSurvivingTag() {
		await this.InitializeAsync();
		var first = await this.CreateTagAsync("ねこ");
		var second = await this.CreateTagAsync("ネコ");
		var last = await this.CreateTagAsync("猫");
		var other = await this.CreateTagAsync("犬");
		List<ITagModel> tags = [first, other, last];

		await this._sut.MergeTagAsync(first, second);
		await this._sut.MergeTagAsync(second, last);
		tags.ReplaceMergedTags();

		tags.ShouldBe([last, other]);
		last.TagAliases.Select(x => x.Alias).ShouldBe(["ネコ", "ねこ"]);
	}

	private async Task InitializeAsync(int fileCount = 0) {
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, fileCount).Select(x => TestMediaItems.Create(x))]);
		await this._sut.InitializeAsync();
	}

	private async Task<ITagModel> CreateTagAsync(string name, string? ruby = null, string detail = "", params (string Alias, string? Ruby)[] aliases) {
		return (await this._sut.CreateTagImmediatelyAsync(null, name, ruby, detail, aliases.Select(x => CreateAlias(x.Alias, x.Ruby)))).ShouldNotBeNull();
	}

	private static TagAliasModel CreateAlias(string alias, string? ruby) {
		return new TagAliasModel { Alias = alias, Ruby = ruby };
	}

	private static IMediaItemModel[] CreateFiles(params long[] ids) {
		return [.. ids.Select(x => new TestFileModel { Id = x })];
	}

	private FilterObject AddSavedFilter(params IFilterItemObject[] items) {
		var filter = new FilterObject();
		filter.FilterItemObjects.AddRange(items);
		this._searchDefinitions.FilteringConditions.Add(filter);
		return filter;
	}

	private async Task<long[]> GetTaggedItemIdsAsync(int tagId) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItemTags.Where(x => x.TagId == tagId).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}

	private string FormatParents(IEnumerable<(int Id, string Name, int? ParentId)> tags) {
		var array = tags.ToArray();
		return string.Join(' ', array.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => $"{x.Name}:{array.FirstOrDefault(p => p.Id == x.ParentId).Name}"));
	}
}