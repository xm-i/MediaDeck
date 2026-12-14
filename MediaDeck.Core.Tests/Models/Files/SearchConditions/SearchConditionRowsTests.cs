using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
///     <see cref="SearchConditionRows"/> のテストクラスです。
/// </summary>
public class SearchConditionRowsTests {
	private static MediaItem CreateMediaItem(string directory, string fileName, int rate = 0) {
		return new MediaItem {
			MediaType = MediaType.Image,
			DirectoryPath = directory,
			FilePath = $"{directory}/{fileName}",
			Description = "",
			IsUnderFolderGroup = false,
			Rate = rate
		};
	}

	/// <summary>
	///     メモリ上で評価できる除外可能な条件のスタブです。
	/// </summary>
	private sealed class StubCondition(string name, Expression<Func<MediaItem, bool>> predicate) : IExcludableSearchCondition {
		public bool IsExcluded {
			get; init;
		}

		public Expression<Func<MediaItem, bool>>? WherePredicate {
			get {
				return predicate;
			}
		}

		public string DisplayText {
			get {
				return name;
			}
		}

		public bool IsMatchForSuggest(string searchWord) {
			return false;
		}

		public IExcludableSearchCondition WithExcluded(bool isExcluded) {
			return new StubCondition(name, predicate) { IsExcluded = isExcluded };
		}
	}

	private static List<MediaItem> Apply(IEnumerable<MediaItem> items, IEnumerable<ISearchCondition> conditions) {
		return items.AsQueryable().Where(conditions).ToList();
	}

	[Fact]
	public void Split_SeparatesRowsBySeparator() {
		var a = new StubCondition("a", m => true);
		var b = new StubCondition("b", m => true);
		var rows = SearchConditionRows.Split([a, new OrSeparatorSearchCondition(), b]);

		rows.Count.ShouldBe(2);
		rows[0].Single().ShouldBe(a);
		rows[1].Single().ShouldBe(b);
	}

	[Fact]
	public void Split_WithoutSeparator_ReturnsOneRow() {
		SearchConditionRows.Split([]).Count.ShouldBe(1);
	}

	[Fact]
	public void Normalize_RemovesLeadingTrailingAndConsecutiveSeparators() {
		var a = new StubCondition("a", m => true);
		var b = new StubCondition("b", m => true);
		var list = new List<ISearchCondition> {
			new OrSeparatorSearchCondition(),
			a,
			new OrSeparatorSearchCondition(),
			new OrSeparatorSearchCondition(),
			b,
			new OrSeparatorSearchCondition(),
		};

		SearchConditionRows.Normalize(list).ShouldBeTrue();

		list.Count.ShouldBe(3);
		list[0].ShouldBe(a);
		list[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		list[2].ShouldBe(b);
	}

	[Fact]
	public void AddToRow_AppendsToSpecifiedRow() {
		var a = new StubCondition("a", m => true);
		var b = new StubCondition("b", m => true);
		var c = new StubCondition("c", m => true);
		var list = new List<ISearchCondition> { a, new OrSeparatorSearchCondition(), b };

		SearchConditionRows.AddToRow(list, 0, c);

		list.IndexOf(c).ShouldBe(1);
		list[2].ShouldBeOfType<OrSeparatorSearchCondition>();
	}

	[Fact]
	public void AddToRow_AddsSeparatorForNewRow() {
		var a = new StubCondition("a", m => true);
		var b = new StubCondition("b", m => true);
		var list = new List<ISearchCondition> { a };

		SearchConditionRows.AddToRow(list, 1, b);

		list.Count.ShouldBe(3);
		list[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		list[2].ShouldBe(b);
	}

	[Fact]
	public void FirstRow_ReturnsOnlyConditionsBeforeSeparator() {
		var a = new StubCondition("a", m => true);
		var b = new StubCondition("b", m => true);

		SearchConditionRows.FirstRow([a, new OrSeparatorSearchCondition(), b], _ => true).Single().ShouldBe(a);
	}

	[Fact]
	public void BuildPredicate_ReturnsNullWithoutConditions() {
		SearchConditionRows.BuildPredicate([]).ShouldBeNull();
	}

	[Fact]
	public void Where_OrRows_MatchesEitherRow() {
		var items = new[] {
			CreateMediaItem("/test", "cat.jpg", rate: 5),
			CreateMediaItem("/test", "dog.jpg", rate: 1),
			CreateMediaItem("/test", "bird.jpg", rate: 5),
		};
		var conditions = new ISearchCondition[] {
			new StubCondition("cat", m => m.FilePath.Contains("cat")),
			new StubCondition("rate", m => m.Rate == 5),
			new OrSeparatorSearchCondition(),
			new StubCondition("dog", m => m.FilePath.Contains("dog")),
		};

		var result = Apply(items, conditions);

		result.Select(x => x.FilePath).ShouldBe(["/test/cat.jpg", "/test/dog.jpg"], ignoreOrder: true);
	}

	[Fact]
	public void Where_ExcludedCondition_RemovesMatches() {
		var items = new[] {
			CreateMediaItem("/test", "cat.jpg"),
			CreateMediaItem("/test", "dog.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new StubCondition("cat", m => m.FilePath.Contains("cat")) { IsExcluded = true },
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/test/dog.jpg"], ignoreOrder: true);
	}

	[Fact]
	public void Where_FolderCondition_AppliesToAllRows() {
		var items = new[] {
			CreateMediaItem("/a", "cat.jpg"),
			CreateMediaItem("/a", "dog.jpg"),
			CreateMediaItem("/b", "cat.jpg"),
			CreateMediaItem("/b", "dog.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new FolderSearchCondition { FolderPath = "/a" },
			new StubCondition("cat", m => m.FilePath.Contains("cat")),
			new OrSeparatorSearchCondition(),
			new StubCondition("dog", m => m.FilePath.Contains("dog")),
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg", "/a/dog.jpg"], ignoreOrder: true);
	}

	[Fact]
	public void Where_RowWithOnlyFolder_MatchesEverythingInFolder() {
		var items = new[] {
			CreateMediaItem("/a", "cat.jpg"),
			CreateMediaItem("/a", "dog.jpg"),
			CreateMediaItem("/b", "dog.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new FolderSearchCondition { FolderPath = "/a" },
			new OrSeparatorSearchCondition(),
			new StubCondition("dog", m => m.FilePath.Contains("dog")),
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg", "/a/dog.jpg"], ignoreOrder: true);
	}

	[Fact]
	public void WordSearchCondition_WithExcluded_KeepsWord() {
		var word = new WordSearchCondition { Word = "cat" };

		var excluded = word.WithExcluded(true).ShouldBeOfType<WordSearchCondition>();

		excluded.Word.ShouldBe("cat");
		excluded.IsExcluded.ShouldBeTrue();
		excluded.DisplayText.ShouldBe("NOT Word=cat");
		word.IsExcluded.ShouldBeFalse();
	}
}