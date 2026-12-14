using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// サイドバーの「タグ」タブ（<see cref="TagRepository"/> / <see cref="TagRepositoryViewModel"/>）のテスト。
/// </summary>
public class TagRepositoryTests {
	private readonly ITagsManager _tagsManager = new Mock<ITagsManager>().Object;

	private TagSearchCondition Tag(int tagId) {
		return new TagSearchCondition(this._tagsManager) { TagId = tagId };
	}

	/// <summary>
	/// 普通のクリックでは、ほかのタグ条件を外してこのタグだけにし、タグ以外の条件は残すことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithoutCtrl_ReplacesOtherTagConditions() {
		var word = new WordSearchCondition { Word = "cat" };
		var conditions = new ObservableList<ISearchCondition> { word, this.Tag(1), this.Tag(2) };

		TagRepository.ApplyTagSelection(conditions, 3, addWithAnd: false, () => this.Tag(3));

		conditions.Count.ShouldBe(2);
		conditions.ShouldContain(word);
		conditions.OfType<TagSearchCondition>().Single().TagId.ShouldBe(3);
	}

	/// <summary>
	/// 普通のクリックで、既に条件にあるタグを選んだときは、そのタグだけを残すことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithoutCtrl_KeepsSameTagOnly() {
		var same = this.Tag(2);
		var conditions = new ObservableList<ISearchCondition> { this.Tag(1), same };

		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: false, () => this.Tag(2));

		conditions.Count.ShouldBe(1);
		conditions[0].ShouldBeSameAs(same);
	}

	/// <summary>
	/// Ctrl+クリックでは今のタグ条件を残して AND で追加し、同じタグは二重に追加しないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyTagSelection_WithCtrl_AddsWithoutDuplicates() {
		var conditions = new ObservableList<ISearchCondition> { this.Tag(1) };

		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: true, () => this.Tag(2));
		TagRepository.ApplyTagSelection(conditions, 2, addWithAnd: true, () => this.Tag(2));

		conditions.OfType<TagSearchCondition>().Select(x => x.TagId).ShouldBe([1, 2]);
	}

	/// <summary>
	/// カテゴリ名順（未分類は最後）、カテゴリ内は使用数の多い順・名前順に並び、絞り込みが効くことを検証します。
	/// </summary>
	[Fact]
	public void BuildGroups_OrdersCategoriesAndTagsAndFilters() {
		var people = CreateCategory(1, "People");
		var animals = CreateCategory(2, "Animals");
		var none = CreateCategory(null, "");
		var tags = new[] {
			CreateTag(1, "Bob", people, 3),
			CreateTag(2, "Alice", people, 3),
			CreateTag(3, "Carol", people, 10),
			CreateTag(4, "Cat", animals, 1),
			CreateTag(5, "Misc", none, 0)
		};
		static string Name(ITagCategoryModel? c) {
			return string.IsNullOrEmpty(c?.TagCategoryName) ? "(none)" : c.TagCategoryName;
		}

		var groups = TagRepositoryViewModel.BuildGroups(tags, "", Name);

		groups.Select(g => g.CategoryName).ShouldBe(["Animals", "People", "(none)"]);
		groups[1].Tags.Select(t => t.TagName).ShouldBe(["Carol", "Alice", "Bob"]);
		groups[1].Tags[0].UsageCount.ShouldBe(10);

		var filtered = TagRepositoryViewModel.BuildGroups(tags, " ca ", Name);
		filtered.Select(g => g.CategoryName).ShouldBe(["Animals", "People"]);
		filtered.SelectMany(g => g.Tags).Select(t => t.TagName).ShouldBe(["Cat", "Carol"]);
	}

	/// <summary>
	/// グループ数・カテゴリ名・タグ構成・使用数・モデル参照が一致するときだけ <see cref="TagRepositoryViewModel.AreGroupsEqual"/> が <c>true</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void AreGroupsEqual_DetectsIdenticalAndDifferentGroups() {
		var category = CreateCategory(1, "People");
		var tagA = CreateTag(1, "Alice", category, 3);
		var tagB = CreateTag(2, "Bob", category, 1);
		var tagAOther = CreateTag(1, "Alice", category, 3);

		var baseGroups = new[] {
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		};
		var sameGroups = new[] {
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		};

		TagRepositoryViewModel.AreGroupsEqual([], []).ShouldBeTrue();
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, sameGroups).ShouldBeTrue();

		// グループ数違い
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, []).ShouldBeFalse();
		// カテゴリ名違い
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, [
			new TagRepositoryGroup("Other", [
				new TagRepositoryItem(tagA, "Alice", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		]).ShouldBeFalse();
		// タグ数違い
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 3)
			])
		]).ShouldBeFalse();
		// タグ名違い
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice2", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		]).ShouldBeFalse();
		// 使用数違い
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagA, "Alice", 4),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		]).ShouldBeFalse();
		// 別 ITagModel インスタンス
		TagRepositoryViewModel.AreGroupsEqual(baseGroups, [
			new TagRepositoryGroup("People", [
				new TagRepositoryItem(tagAOther, "Alice", 3),
				new TagRepositoryItem(tagB, "Bob", 1)
			])
		]).ShouldBeFalse();
	}

	private static ITagCategoryModel CreateCategory(int? id, string name) {
		var category = new Mock<ITagCategoryModel>();
		category.SetupGet(x => x.TagCategoryId).Returns(id);
		category.SetupGet(x => x.TagCategoryName).Returns(name);
		return category.Object;
	}

	private static ITagModel CreateTag(int id, string name, ITagCategoryModel category, int usageCount) {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(id);
		tag.SetupGet(x => x.TagName).Returns(name);
		tag.SetupGet(x => x.TagCategory).Returns(category);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(usageCount));
		tag.SetupGet(x => x.Romaji).Returns(string.Empty);
		tag.SetupGet(x => x.TagAliases).Returns([]);
		return tag.Object;
	}
}