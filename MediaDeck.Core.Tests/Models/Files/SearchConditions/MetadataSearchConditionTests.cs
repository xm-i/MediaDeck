using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Store.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="MetadataSearchCondition"/> の検索クエリ生成・SQLite 変換・各種プロパティのテストクラスです。
/// </summary>
public class MetadataSearchConditionTests {
	/// <summary>
	/// 既定値と未確定状態の <see cref="MetadataSearchCondition.DisplayText"/> および <see cref="MetadataSearchCondition.WherePredicate"/> を確認します。
	/// </summary>
	[Fact]
	public void Unconfigured_ReturnsStubDisplayAndNullPredicate() {
		var condition = new MetadataSearchCondition();

		condition.IsConfigured.ShouldBeFalse();
		condition.DisplayText.ShouldBe("meta.");
		condition.WherePredicate.ShouldBeNull();
	}

	/// <summary>
	/// 値が空、または未対応の演算子の場合は <see cref="MetadataSearchCondition.WherePredicate"/> が <c>null</c> を返すことを確認します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.Contains, "")]
	[InlineData(SearchTypeComparison.Equal, "")]
	[InlineData(SearchTypeComparison.GreaterThan, "100")]
	[InlineData(SearchTypeComparison.LessThan, "100")]
	public void InvalidOrEmptyValue_ReturnsNullPredicate(SearchTypeComparison op, string value) {
		var condition = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = op,
			Value = value,
			IsConfigured = true,
		};

		condition.WherePredicate.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="MetadataSearchCondition.IsMatchForSuggest"/> が未確定スタブと確定条件の双方で期待どおり判定することを確認します。
	/// </summary>
	[Fact]
	public void IsMatchForSuggest_MatchesMetaPrefixAndQueries() {
		var stub = new MetadataSearchCondition();
		stub.IsMatchForSuggest("me").ShouldBeTrue();
		stub.IsMatchForSuggest("META.").ShouldBeTrue();
		stub.IsMatchForSuggest("meta.iso").ShouldBeTrue();
		stub.IsMatchForSuggest("tag").ShouldBeFalse();

		var configured = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "Canon",
			IsConfigured = true,
		};
		configured.IsMatchForSuggest("Canon").ShouldBeTrue();
		configured.IsMatchForSuggest("tag").ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="MetadataSearchCondition.DisplayText"/> と <see cref="MetadataSearchCondition.WithExcluded"/> の挙動を確認します。
	/// </summary>
	[Fact]
	public void DisplayTextAndWithExcluded_ReflectState() {
		var condition = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "Canon",
			IsConfigured = true,
		};

		condition.DisplayText.ShouldBe("meta.Exif IFD0/Make = Canon");

		var excluded = condition.WithExcluded(true).ShouldBeOfType<MetadataSearchCondition>();
		excluded.Key.ShouldBe("Exif IFD0/Make");
		excluded.Operator.ShouldBe(SearchTypeComparison.Equal);
		excluded.Value.ShouldBe("Canon");
		excluded.IsConfigured.ShouldBeTrue();
		excluded.IsExcluded.ShouldBeTrue();
		excluded.DisplayText.ShouldBe("NOT meta.Exif IFD0/Make = Canon");
	}

	/// <summary>
	/// キー指定の「含む」「一致」が SQLite 上で <c>json_each</c> を含む SQL に変換され、大文字小文字を区別せず検索できることを確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_KeySpecified_ContainsAndEqual_TranslateToJsonEach() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedSampleItemsAsync(dbFactory);

		await using var db = await dbFactory.CreateDbContextAsync();

		// 含む検索（大文字小文字無視）
		var contains = new MetadataSearchCondition {
			Key = "exif ifd0/make",
			Operator = SearchTypeComparison.Contains,
			Value = "can",
			IsConfigured = true,
		};
		var containsPredicate = contains.WherePredicate.ShouldNotBeNull();
		var containsQuery = db.MediaItems.Where(containsPredicate);
		containsQuery.ToQueryString().ShouldContain("json_each", Case.Insensitive);

		var containsResults = await containsQuery.Select(m => m.FilePath).ToListAsync();
		containsResults.ShouldBe(["canon.jpg"]);

		// 一致検索（大文字小文字無視、部分一致はヒットしない）
		var equalPartial = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "Can",
			IsConfigured = true,
		};
		var partialResults = await db.MediaItems.Where(equalPartial.WherePredicate!).Select(m => m.FilePath).ToListAsync();
		partialResults.ShouldBeEmpty();

		var equalExact = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "canon",
			IsConfigured = true,
		};
		var equalResults = await db.MediaItems.Where(equalExact.WherePredicate!).Select(m => m.FilePath).ToListAsync();
		equalResults.ShouldBe(["canon.jpg"]);
	}

	/// <summary>
	/// キーが空欄の場合にすべてのキーを対象として検索でき、Metadata が null の行は一致しないことを確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_EmptyKey_SearchesAllKeysAndSkipsNullMetadata() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedSampleItemsAsync(dbFactory);

		await using var db = await dbFactory.CreateDbContextAsync();
		var condition = new MetadataSearchCondition {
			Key = string.Empty,
			Operator = SearchTypeComparison.Contains,
			Value = "Photoshop",
			IsConfigured = true,
		};
		var query = db.MediaItems.Where(condition.WherePredicate!);
		query.ToQueryString().ShouldContain("json_each", Case.Insensitive);

		var results = await query.Select(m => m.FilePath).OrderBy(x => x).ToListAsync();
		results.ShouldBe(["canon.jpg", "nikon.jpg"]);
	}

	/// <summary>
	/// <c>%</c> や <c>_</c> や <c>\</c> を含む値が LIKE のワイルドカードとして解釈されず、リテラルとして検索されることを確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_EscapesLikeWildcards() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var setupDb = await dbFactory.CreateDbContextAsync()) {
			setupDb.MediaItems.AddRange(
				CreateMediaItem("literal.jpg", [("Exif IFD0/Software", "App_100%\\v1")]),
				CreateMediaItem("other.jpg", [("Exif IFD0/Software", "AppX1000\\v1")]));
			await setupDb.SaveChangesAsync();
		}

		await using var db = await dbFactory.CreateDbContextAsync();
		var condition = new MetadataSearchCondition {
			Key = "Exif IFD0/Software",
			Operator = SearchTypeComparison.Contains,
			Value = "_100%\\",
			IsConfigured = true,
		};

		var results = await db.MediaItems.Where(condition.WherePredicate!).Select(m => m.FilePath).ToListAsync();
		results.ShouldBe(["literal.jpg"]);
	}

	/// <summary>
	/// 除外（NOT）条件および OR 行と組み合わせた <see cref="SearchConditionRows.BuildPredicate"/> の動作を確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_ExcludedAndOrRow_WorkWithBuildPredicate() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedSampleItemsAsync(dbFactory);

		await using var db = await dbFactory.CreateDbContextAsync();

		// 1行目: Canon を除外（Metadata == null の null.jpg も一致しないため結果に含まれる）
		var excluded = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "Canon",
			IsConfigured = true,
			IsExcluded = true,
		};
		var excludedPredicate = SearchConditionRows.BuildPredicate([excluded]).ShouldNotBeNull();
		var excludedResults = await db.MediaItems.Where(excludedPredicate).Select(m => m.FilePath).OrderBy(x => x).ToListAsync();
		excludedResults.ShouldBe(["nikon.jpg", "null.jpg"]);

		// OR 行: Canon または Sony
		ISearchCondition[] orConditions = [
			new MetadataSearchCondition { Key = "Exif IFD0/Make", Operator = SearchTypeComparison.Equal, Value = "Canon", IsConfigured = true },
			new OrSeparatorSearchCondition(),
			new MetadataSearchCondition { Key = "Exif IFD0/Software", Operator = SearchTypeComparison.Contains, Value = "Capture", IsConfigured = true },
		];
		var orPredicate = SearchConditionRows.BuildPredicate(orConditions).ShouldNotBeNull();
		var orResults = await db.MediaItems.Where(orPredicate).Select(m => m.FilePath).OrderBy(x => x).ToListAsync();
		orResults.ShouldBe(["canon.jpg", "nikon.jpg"]);
	}

	/// <summary>
	/// <see cref="SearchConditionSerializer"/> で <see cref="MetadataSearchCondition"/> を JSON シリアライズ・デシリアライズできることを確認します。
	/// </summary>
	[Fact]
	public void Serializer_RoundTripsMetadataSearchCondition() {
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		using var provider = services.BuildServiceProvider();
		var serializer = new SearchConditionSerializer(
			provider.GetRequiredService<IServiceScopeFactory>(),
			NullLogger<SearchConditionSerializer>.Instance);

		var original = new MetadataSearchCondition {
			Key = "Exif IFD0/Make",
			Operator = SearchTypeComparison.Equal,
			Value = "Canon",
			IsConfigured = true,
			IsExcluded = true,
		};

		var json = serializer.Serialize([original]);
		var restored = serializer.Deserialize(json).Single().ShouldBeOfType<MetadataSearchCondition>();

		restored.Key.ShouldBe("Exif IFD0/Make");
		restored.Operator.ShouldBe(SearchTypeComparison.Equal);
		restored.Value.ShouldBe("Canon");
		restored.IsConfigured.ShouldBeTrue();
		restored.IsExcluded.ShouldBeTrue();
	}

	private static async Task SeedSampleItemsAsync(SqliteTestDbFactory dbFactory) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(
			CreateMediaItem("canon.jpg", [
				("Exif IFD0/Make", "Canon"),
				("Exif IFD0/Software", "Adobe Photoshop 25.0"),
			]),
			CreateMediaItem("nikon.jpg", [
				("Exif IFD0/Make", "NIKON CORPORATION"),
				("Exif IFD0/Software", "Capture NX / Photoshop"),
			]),
			CreateMediaItem("null.jpg", null));
		await db.SaveChangesAsync();
	}

	private static MediaItem CreateMediaItem(string filePath, (string Key, string Value)[]? entries) {
		return new MediaItem {
			FilePath = filePath,
			MediaType = MediaType.Image,
			DirectoryPath = "dir",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Metadata = entries is null
				? null
				: new MediaMetadata {
					Entries = entries.Select(x => new MediaMetadataEntry { Key = x.Key, Value = x.Value }).ToList(),
				},
		};
	}
}