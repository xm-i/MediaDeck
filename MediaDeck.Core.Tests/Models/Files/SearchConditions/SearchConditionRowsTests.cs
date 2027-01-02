using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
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

	/// <summary>
	/// フォルダ条件は置かれた行の中だけで AND 評価され、行同士が OR で結ばれることを検証します。
	/// </summary>
	[Fact]
	public void Where_FolderCondition_EvaluatesPerRowOnly() {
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
			new FolderSearchCondition { FolderPath = "/b" },
			new StubCondition("dog", m => m.FilePath.Contains("dog")),
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg", "/b/dog.jpg"], ignoreOrder: true);
	}

	/// <summary>
	/// 1 行目にフォルダ条件だけがあり、2 行目に単語条件がある場合に、どちらかの行に一致するアイテムが返ることを検証します。
	/// </summary>
	[Fact]
	public void Where_RowWithOnlyFolder_OrOtherRow_MatchesEitherRow() {
		var items = new[] {
			CreateMediaItem("/a", "cat.jpg"),
			CreateMediaItem("/a", "dog.jpg"),
			CreateMediaItem("/b", "cat.jpg"),
			CreateMediaItem("/b", "dog.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new FolderSearchCondition { FolderPath = "/a" },
			new OrSeparatorSearchCondition(),
			new StubCondition("dog", m => m.FilePath.Contains("dog")),
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg", "/a/dog.jpg", "/b/dog.jpg"], ignoreOrder: true);
	}

	/// <summary>
	/// 異なるフォルダを OR 行で並べたときに、両フォルダのアイテムが返ることを検証します。
	/// </summary>
	[Fact]
	public void Where_MultipleFolderRows_MatchesAnyFolder() {
		var items = new[] {
			CreateMediaItem("/a", "cat.jpg"),
			CreateMediaItem("/b", "dog.jpg"),
			CreateMediaItem("/c", "bird.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new FolderSearchCondition { FolderPath = "/a" },
			new OrSeparatorSearchCondition(),
			new FolderSearchCondition { FolderPath = "/b" },
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg", "/b/dog.jpg"], ignoreOrder: true);
	}

	/// <summary>
	/// アルバム条件とフォルダ条件を別の OR 行に置いたときに、それぞれが独立した行として評価されることを検証します。
	/// </summary>
	[Fact]
	public void Where_AlbumAndFolderInDifferentRows_MatchesEither() {
		var albumA = new Album { AlbumId = 1, Path = "AlbumA" };
		var itemInAlbum = CreateMediaItem("/other", "in_album.jpg");
		itemInAlbum.MediaItemAlbums = [new MediaItemAlbum { Album = albumA, MediaItem = itemInAlbum }];
		var itemInFolder = CreateMediaItem("/b", "in_folder.jpg");
		itemInFolder.MediaItemAlbums = [];
		var itemNone = CreateMediaItem("/other", "none.jpg");
		itemNone.MediaItemAlbums = [];

		var conditions = new ISearchCondition[] {
			new AlbumSearchCondition { AlbumPath = "AlbumA" },
			new OrSeparatorSearchCondition(),
			new FolderSearchCondition { FolderPath = "/b" },
		};

		Apply([itemInAlbum, itemInFolder, itemNone], conditions).Select(x => x.FilePath)
			.ShouldBe(["/other/in_album.jpg", "/b/in_folder.jpg"], ignoreOrder: true);
	}

	/// <summary>
	/// 空行や WherePredicate が null の行が含まれていても、有効な条件のある行だけで絞り込まれることを検証します。
	/// </summary>
	[Fact]
	public void Where_EmptyOrNullPredicateRows_AreIgnored() {
		var items = new[] {
			CreateMediaItem("/a", "cat.jpg"),
			CreateMediaItem("/b", "dog.jpg"),
		};
		var conditions = new ISearchCondition[] {
			new OrSeparatorSearchCondition(),
			new FolderSearchCondition { FolderPath = "/a" },
			new OrSeparatorSearchCondition(),
		};

		Apply(items, conditions).Select(x => x.FilePath).ShouldBe(["/a/cat.jpg"], ignoreOrder: true);
	}

	/// <summary>
	/// ReplaceInRow が行内の既存条件を元の位置で置き換え、無ければ行末尾に追加することを検証します。
	/// </summary>
	[Fact]
	public void ReplaceInRow_ReplacesExistingAtSamePositionOrAppendsToRow() {
		var f1 = new FolderSearchCondition { FolderPath = "/a" };
		var f2 = new FolderSearchCondition { FolderPath = "/b" };
		var w1 = new WordSearchCondition { Word = "cat" };
		var w2 = new WordSearchCondition { Word = "dog" };
		var replacement = new FolderSearchCondition { FolderPath = "/c" };
		var list = new List<ISearchCondition> { w1, f1, new OrSeparatorSearchCondition(), f2, w2 };

		SearchConditionRows.ReplaceInRow(list, 0, x => x is FolderSearchCondition, replacement);

		var rows = SearchConditionRows.Split(list);
		rows[0].ShouldBe([w1, replacement]);
		rows[1].ShouldBe([f2, w2]);

		var appended = new FolderSearchCondition { FolderPath = "/d" };
		var noFolderList = new List<ISearchCondition> { w1, new OrSeparatorSearchCondition(), w2 };
		SearchConditionRows.ReplaceInRow(noFolderList, 1, x => x is FolderSearchCondition, appended);
		SearchConditionRows.Split(noFolderList)[1].ShouldBe([w2, appended]);
	}

	/// <summary>
	/// ApplyToTarget が指定行・新規行・全行に対して正しく適用し、全行適用時は行ごとに別インスタンスを生成することを検証します。
	/// </summary>
	[Fact]
	public void ApplyToTarget_AppliesToRowNewRowAndAllRowsWithDistinctInstances() {
		var w1 = new WordSearchCondition { Word = "cat" };
		var w2 = new WordSearchCondition { Word = "dog" };
		var list = new List<ISearchCondition> { w1, new OrSeparatorSearchCondition(), w2 };

		SearchConditionRows.ApplyToTarget(
			list,
			SearchConditionRowTarget.ForAllRows(3),
			x => x is FolderSearchCondition,
			() => new FolderSearchCondition { FolderPath = "/a" });

		var rows = SearchConditionRows.Split(list);
		rows.Count.ShouldBe(3);
		var f0 = rows[0].OfType<FolderSearchCondition>().ShouldHaveSingleItem();
		var f1 = rows[1].OfType<FolderSearchCondition>().ShouldHaveSingleItem();
		var f2 = rows[2].OfType<FolderSearchCondition>().ShouldHaveSingleItem();
		ReferenceEquals(f0, f1).ShouldBeFalse();
		ReferenceEquals(f1, f2).ShouldBeFalse();

		SearchConditionRows.ApplyToTarget(
			list,
			SearchConditionRowTarget.ForNewRow(),
			x => x is FolderSearchCondition,
			() => new FolderSearchCondition { FolderPath = "/b" });

		SearchConditionRows.GetRowCount(list).ShouldBe(4);
		SearchConditionRows.Split(list)[3].OfType<FolderSearchCondition>().ShouldHaveSingleItem().FolderPath.ShouldBe("/b");
	}

	/// <summary>
	/// RemoveRow が指定行内のフォルダ・アルバム条件も含めて行ごと削除することを検証します。
	/// </summary>
	[Fact]
	public void RemoveRow_RemovesAllConditionsInTargetRowIncludingFolder() {
		var w1 = new WordSearchCondition { Word = "cat" };
		var f2 = new FolderSearchCondition { FolderPath = "/b" };
		var w2 = new WordSearchCondition { Word = "dog" };
		var list = new List<ISearchCondition> { w1, new OrSeparatorSearchCondition(), f2, w2 };

		SearchConditionRows.RemoveRow(list, 1);

		list.ShouldHaveSingleItem().ShouldBe(w1);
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

	/// <summary>
	/// 空・OR 区切りのみ・未確定スタブのみの場合に HasSaveableConditions が false を返すことを検証します。
	/// </summary>
	[Fact]
	public void HasSaveableConditions_ReturnsFalse_WhenEmptyOrOnlySeparatorsOrUnconfiguredStubs() {
		SearchConditionRows.HasSaveableConditions([]).ShouldBeFalse();
		SearchConditionRows.HasSaveableConditions([new OrSeparatorSearchCondition()]).ShouldBeFalse();
		SearchConditionRows.HasSaveableConditions([
			new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false },
			new OrSeparatorSearchCondition(),
			new MetadataSearchCondition { IsConfigured = false },
		]).ShouldBeFalse();
	}

	/// <summary>
	/// 確定済みの検索条件やフォルダ条件が含まれる場合に HasSaveableConditions が true を返すことを検証します。
	/// </summary>
	[Fact]
	public void HasSaveableConditions_ReturnsTrue_WhenSaveableConditionExists() {
		SearchConditionRows.HasSaveableConditions([
			new FolderSearchCondition { FolderPath = Path.Combine("media", "photos") },
		]).ShouldBeTrue();
		SearchConditionRows.HasSaveableConditions([
			new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false },
			new WordSearchCondition { Word = "cat" },
		]).ShouldBeTrue();
		SearchConditionRows.HasSaveableConditions([
			new PropertySearchCondition { PropertyName = "Rate", Operator = MediaDeck.Composition.Enum.SearchTypeComparison.Equal, Value = "5", IsConfigured = true },
		]).ShouldBeTrue();
		SearchConditionRows.HasSaveableConditions([
			new MetadataSearchCondition { Key = "Camera", Operator = MediaDeck.Composition.Enum.SearchTypeComparison.Contains, Value = "Sony", IsConfigured = true },
		]).ShouldBeTrue();
	}

	/// <summary>
	/// CreateSaveableSnapshot が複数行の OR 構造を保持しつつ、未確定スタブと不要な OR 区切りを取り除くことを検証します。
	/// </summary>
	[Fact]
	public void CreateSaveableSnapshot_PreservesOrStructureAndRemovesUnconfiguredStubs() {
		var cat = new WordSearchCondition { Word = "cat" };
		var dog = new WordSearchCondition { Word = "dog" };
		var unconfiguredProperty = new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false };
		var unconfiguredMetadata = new MetadataSearchCondition { IsConfigured = false };

		var snapshot = SearchConditionRows.CreateSaveableSnapshot([
			unconfiguredProperty,
			new OrSeparatorSearchCondition(),
			cat,
			new OrSeparatorSearchCondition(),
			unconfiguredMetadata,
			new OrSeparatorSearchCondition(),
			dog,
			new OrSeparatorSearchCondition(),
		]);

		snapshot.Count.ShouldBe(3);
		snapshot[0].ShouldBeSameAs(cat);
		snapshot[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		snapshot[2].ShouldBeSameAs(dog);
	}

	/// <summary>
	/// 未確定スタブと OR 区切りしかない場合に CreateSaveableSnapshot が空リストを返すことを検証します。
	/// </summary>
	[Fact]
	public void CreateSaveableSnapshot_ReturnsEmpty_WhenOnlyUnconfiguredStubsAndSeparators() {
		var snapshot = SearchConditionRows.CreateSaveableSnapshot([
			new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false },
			new OrSeparatorSearchCondition(),
			new MetadataSearchCondition { IsConfigured = false },
		]);

		snapshot.ShouldBeEmpty();
	}

	/// <summary>
	/// 値を選んだとき、追加先がなければ OR の行も含めて今の条件をすべて外し、選んだ値だけにすることを検証します。
	/// </summary>
	[Fact]
	public void ApplyValue_WithoutTarget_LeavesOnlySelectedValue() {
		List<ISearchCondition> conditions = [
			new FolderSearchCondition { FolderPath = "photos" },
			new WordSearchCondition { Word = "a" },
			new OrSeparatorSearchCondition(),
			new WordSearchCondition { Word = "b" },
		];

		SearchConditionRows.ApplyValue(conditions, null, () => [new WordSearchCondition { Word = "c" }]);

		conditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("c");
	}

	/// <summary>
	/// 値を足すとき、指定した行だけに足し、同じ条件がある行には足さないことを検証します。
	/// 全行に足すときは、行ごとに別のインスタンスを使います。
	/// </summary>
	[Fact]
	public void ApplyValue_WithTarget_AddsWithoutDuplicates() {
		List<ISearchCondition> conditions = [
			new WordSearchCondition { Word = "a" },
			new OrSeparatorSearchCondition(),
			new WordSearchCondition { Word = "b" },
		];

		SearchConditionRows.ApplyValue(conditions, SearchConditionRowTarget.ForRow(1), () => [new WordSearchCondition { Word = "c" }]);
		ToText(conditions).ShouldBe("a|bc");

		SearchConditionRows.ApplyValue(conditions, SearchConditionRowTarget.ForAllRows(), () => [new WordSearchCondition { Word = "c" }]);
		ToText(conditions).ShouldBe("ac|bc");
		conditions.OfType<WordSearchCondition>().Where(x => x.Word == "c").Distinct(ReferenceEqualityComparer.Instance).Count().ShouldBe(2);

		SearchConditionRows.ApplyValue(conditions, SearchConditionRowTarget.ForNewRow(), () => [new WordSearchCondition { Word = "d" }]);
		ToText(conditions).ShouldBe("ac|bc|d");
	}

	/// <summary>
	/// フォルダかアルバムを足すと行の中のフォルダかアルバムと、場所を足すと行の中の場所と入れ替わり、ほかの条件は残ることを検証します。
	/// </summary>
	[Fact]
	public void ApplyValue_WithTarget_SwapsFolderAlbumAndAddressInRow() {
		var word = new WordSearchCondition { Word = "a" };
		var otherRowFolder = new FolderSearchCondition { FolderPath = "other" };
		var album = new AlbumSearchCondition { AlbumPath = "Travel" };
		var tokyo = new AddressSearchCondition { Address = new Address { Name = "東京" } };
		var osaka = new AddressSearchCondition { Address = new Address { Name = "大阪" } };
		List<ISearchCondition> conditions = [
			new FolderSearchCondition { FolderPath = "photos" },
			tokyo,
			word,
			new OrSeparatorSearchCondition(),
			otherRowFolder,
		];

		SearchConditionRows.ApplyValue(conditions, SearchConditionRowTarget.FirstRow, () => [album]);
		SearchConditionRows.ApplyValue(conditions, SearchConditionRowTarget.FirstRow, () => [osaka]);

		var rows = SearchConditionRows.Split(conditions);
		rows[0].ShouldBe([album, osaka, word]);
		rows[1].ShouldBe([otherRowFolder]);
	}

	/// <summary>
	/// 条件の並びを、ワードを英字、OR 区切りを「|」にした文字列にします。
	/// </summary>
	/// <param name="conditions">ワードの条件と OR 区切りだけの並び。</param>
	/// <returns>並びを表す文字列。</returns>
	private static string ToText(IEnumerable<ISearchCondition> conditions) {
		return string.Concat(conditions.Select(x => x is WordSearchCondition word ? word.Word : "|"));
	}

	/// <summary>
	/// 同じ条件が重なったときに、1 つの行の中では条件を、複数の行の間では行を 1 つだけ残すことを検証します。
	/// 条件の並び順だけが違う行も同じ行とみなし、重なりのない並びはそのまま残します。
	/// </summary>
	/// <param name="input">条件の並び。英字が条件、「|」が OR 区切り</param>
	/// <param name="expected">重なりを取り除いた後の並び</param>
	[Theory]
	[InlineData("ab|c", "ab|c")]
	[InlineData("aba", "ab")]
	[InlineData("a|b|a", "a|b")]
	[InlineData("ab|ba|c", "ab|c")]
	[InlineData("ab|a", "ab|a")]
	public void RemoveDuplicates_KeepsFirstOfSameConditions(string input, string expected) {
		List<ISearchCondition> conditions = [
			.. input.Select(x => x == '|' ? (ISearchCondition)new OrSeparatorSearchCondition() : new WordSearchCondition { Word = x.ToString() })
		];

		SearchConditionRows.RemoveDuplicates(conditions);

		ToText(conditions).ShouldBe(expected);
	}
}