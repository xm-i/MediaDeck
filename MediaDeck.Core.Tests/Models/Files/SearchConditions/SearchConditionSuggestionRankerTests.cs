using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Tags;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="SearchConditionSuggestionRanker"/> の単体テスト。
/// </summary>
public sealed class SearchConditionSuggestionRankerTests : IDisposable {
	private readonly List<TagModel> _tags = [];
	private readonly ITagsManager _tagsManager;
	private readonly Dictionary<string, long> _counts = [];

	/// <summary>
	/// <see cref="SearchConditionSuggestionRankerTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SearchConditionSuggestionRankerTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.FindTagById(It.IsAny<int>())).Returns<int>(id => this._tags.FirstOrDefault(x => x.TagId == id));
		this._tagsManager = tagsManager.Object;
	}

	/// <inheritdoc />
	public void Dispose() {
		foreach (var tag in this._tags) {
			foreach (var alias in tag.TagAliases) {
				alias.Dispose();
			}
			tag.Dispose();
		}
	}

	private TagSearchCondition Tag(string name, long count = 0, string? alias = null) {
		var tag = new TagModel { TagId = this._tags.Count + 1, TagName = name };
		if (alias != null) {
			tag.TagAliases = [new TagAliasModel { Alias = alias }];
		}
		this._tags.Add(tag);
		var condition = new TagSearchCondition(this._tagsManager) { TagId = tag.TagId };
		this._counts[condition.GetIdentity()] = count;
		return condition;
	}

	private FolderSearchCondition Folder(string path, long count = 0) {
		var condition = new FolderSearchCondition { FolderPath = path, IncludeSubDirectories = true };
		this._counts[condition.GetIdentity()] = count;
		return condition;
	}

	private static PropertySearchCondition Property(string name) {
		return new PropertySearchCondition { PropertyName = name };
	}

	private ISearchCondition[] Rank(string word, params ISearchCondition[] candidates) {
		return [.. SearchConditionSuggestionRanker
			.Rank(candidates, word, x => this._counts.TryGetValue(x.GetIdentity(), out var count) ? count : null, new StubStringProvider())
			.Select(x => x.Condition)];
	}

	/// <summary>
	/// 種類にかかわらず、完全一致・前方一致・途中で一致の順に並ぶことを確認します。
	/// </summary>
	[Fact]
	public void Rank_OrdersByMatchStrengthAcrossKinds() {
		var contains = this.Tag("my rate", 100);
		var prefix = this.Tag("rated", 1);
		var exactFolder = this.Folder("/photos/rate", 1);
		var exactProperty = Property("Rate");

		this.Rank("rate", contains, prefix, exactFolder, exactProperty).ShouldBe([exactProperty, exactFolder, prefix, contains]);
	}

	/// <summary>
	/// 一致の強さが同じものは、タグ・プロパティ・メタデータ・アルバム・フォルダの順に並ぶことを確認します。
	/// </summary>
	[Fact]
	public void Rank_OrdersByKindWithinSameStrength() {
		var folder = this.Folder("/photos/SearchToken_Kind_Metadata", 100);
		var album = new AlbumSearchCondition { AlbumPath = "Trip/SearchToken_Kind_Metadata" };
		var metadata = new MetadataSearchCondition();
		var tag = this.Tag("SearchToken_Kind_Metadata");

		this.Rank("SearchToken_Kind_Metadata", folder, album, metadata, tag).ShouldBe([tag, metadata, album, folder]);
	}

	/// <summary>
	/// 一致の強さと種類が同じものは、件数の多い順、件数も同じなら名前の順に並ぶことを確認します。
	/// </summary>
	[Fact]
	public void Rank_OrdersByCountThenName() {
		var few = this.Tag("cat few", 1);
		var sameB = this.Tag("cat b", 5);
		var sameA = this.Tag("cat a", 5);
		var many = this.Tag("cat many", 10);

		this.Rank("cat", few, sameB, sameA, many).ShouldBe([many, sameA, sameB, few]);
	}

	/// <summary>
	/// 別名との一致も、タグ名と同じ強さで並び、一致した別名が条件に入ることを確認します。
	/// </summary>
	[Fact]
	public void Rank_UsesAliasForStrength() {
		var contains = this.Tag("wild neko", 100);
		var alias = this.Tag("cat", 1, "neko");

		this.Rank("neko", contains, alias).ShouldBe([alias, contains]);
		alias.RepresentativeText.ShouldBe("neko");
	}

	/// <summary>
	/// 親のパスだけが一致するフォルダは、名前が一致するものより後ろに並ぶことを確認します。
	/// </summary>
	[Fact]
	public void Rank_PutsParentPathMatchesLast() {
		var child = this.Folder("/travel/2026", 100);
		var parent = this.Folder("/travel", 1);
		var contains = this.Tag("my travel", 1);

		this.Rank("travel", child, parent, contains).ShouldBe([parent, contains, child]);
	}

	/// <summary>
	/// 区切り文字を含む入力は、フォルダのパス全体と比べることを確認します。
	/// </summary>
	[Fact]
	public void Rank_ComparesWholePath_WhenWordHasSeparator() {
		var nested = this.Folder("/backup/photos/2026", 100);
		var target = this.Folder("/photos/2026", 1);

		this.Rank("/photos/2026", nested, target).ShouldBe([target, nested]);
	}

	/// <summary>
	/// 内部名の「prop.」だけに一致するプロパティは、最後に並ぶことを確認します。
	/// </summary>
	[Fact]
	public void Rank_PutsInternalPrefixMatchesLast() {
		var width = Property("Width");
		var filePath = Property("FilePath");
		var folder = this.Folder("/my photos");

		this.Rank("p", width, folder, filePath).ShouldBe([filePath, folder, width]);
	}

	/// <summary>
	/// 種類ごとに上限まで出し、「prop.」から入力したときだけプロパティをすべて出すことを確認します。
	/// </summary>
	[Fact]
	public void Rank_LimitsCountPerKind() {
		ISearchCondition[] candidates = [
			.. Enumerable.Range(0, 20).Select(x => this.Tag($"prop.tag{x}")),
			.. Enumerable.Range(0, 20).Select(x => this.Folder($"/prop.folder{x}")),
			.. Enumerable.Range(0, 20).Select(x => new AlbumSearchCondition { AlbumPath = $"prop.album{x}" }),
			.. Enumerable.Range(0, 20).Select(x => Property($"Property{x}")),
		];

		var limited = this.Rank("prop", candidates);
		limited.OfType<TagSearchCondition>().Count().ShouldBe(SearchConditionSuggestionRanker.MaxTags);
		limited.OfType<FolderSearchCondition>().Count().ShouldBe(SearchConditionSuggestionRanker.MaxFolders);
		limited.OfType<AlbumSearchCondition>().Count().ShouldBe(SearchConditionSuggestionRanker.MaxAlbums);
		limited.OfType<PropertySearchCondition>().Count().ShouldBe(SearchConditionSuggestionRanker.MaxProperties);

		this.Rank("prop.", candidates).OfType<PropertySearchCondition>().Select(x => x.PropertyName)
			.ShouldBe(Enumerable.Range(0, 20).Select(x => $"Property{x}"));
	}

	/// <summary>
	/// 空の入力と、削除されたタグでは候補を出さないことを確認します。
	/// </summary>
	[Fact]
	public void Rank_ReturnsEmpty_ForBlankWordOrDeletedTag() {
		this.Rank(" ", this.Tag("cat")).ShouldBeEmpty();
		this.Rank("cat", new TagSearchCondition(this._tagsManager) { TagId = 999 }).ShouldBeEmpty();
	}
}