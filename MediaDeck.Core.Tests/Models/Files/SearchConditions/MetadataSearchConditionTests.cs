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

	/// <summary>
	/// 全比較演算子に対して <see cref="MetadataSearchCondition.DisplayText"/> が正しい記号を返すことを確認します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.GreaterThan, ">")]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, ">=")]
	[InlineData(SearchTypeComparison.Equal, "=")]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "<=")]
	[InlineData(SearchTypeComparison.LessThan, "<")]
	[InlineData(SearchTypeComparison.Contains, "contains")]
	public void DisplayText_SupportsAllOperators(SearchTypeComparison op, string expectedSymbol) {
		var condition = new MetadataSearchCondition {
			Key = "Exif SubIFD/ISO Speed Ratings",
			Operator = op,
			Value = "800",
			IsConfigured = true,
		};

		condition.DisplayText.ShouldBe($"meta.Exif SubIFD/ISO Speed Ratings {expectedSymbol} 800");
	}

	/// <summary>
	/// 整数・F値・焦点距離・シャッター速度・FrameRate の大小/一致検索が SQLite 上で <c>PARSE_METADATA_NUMBER</c> と <c>json_each</c> に変換されて正しく絞り込めることを確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_NumericAndFormattedMetadata_CompareUsingCustomSqlFunction() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var setupDb = await dbFactory.CreateDbContextAsync()) {
			setupDb.MediaItems.AddRange(
				CreateMediaItem("fast_wide.jpg", [
					("Exif SubIFD/ISO Speed Ratings", "400"),
					("Exif SubIFD/F-Number", "f/2.8"),
					("Exif SubIFD/Focal Length", "24 mm"),
					("Exif SubIFD/Exposure Time", "1/250 sec"),
				]),
				CreateMediaItem("slow_tele.jpg", [
					("Exif SubIFD/ISO Speed Ratings", "1600"),
					("Exif SubIFD/F-Number", "f/5.6"),
					("Exif SubIFD/Focal Length", "105 mm"),
					("Exif SubIFD/Exposure Time", "0.5 sec"),
				]),
				CreateMediaItem("auto_video.mp4", [
					("Exif SubIFD/ISO Speed Ratings", "Auto"),
					("FrameRate", "59.94 fps"),
				]));
			await setupDb.SaveChangesAsync();
		}

		await using var db = await dbFactory.CreateDbContextAsync();

		// 整数（文字列比較だと "1600" < "800" になるが、数値比較なら 1600 >= 800 で一致する）
		var isoQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/ISO Speed Ratings",
			Operator = SearchTypeComparison.GreaterThanOrEqual,
			Value = "800",
			IsConfigured = true,
		}.WherePredicate!);
		var isoSql = isoQuery.ToQueryString();
		isoSql.ShouldContain("json_each", Case.Insensitive);
		isoSql.ShouldContain("PARSE_METADATA_NUMBER", Case.Insensitive);
		(await isoQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["slow_tele.jpg"]);

		// F値（f/2.8 <= 2.8）
		var fQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/F-Number",
			Operator = SearchTypeComparison.LessThanOrEqual,
			Value = "2.8",
			IsConfigured = true,
		}.WherePredicate!);
		(await fQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["fast_wide.jpg"]);

		// シャッター速度（1/100 sec = 0.01 未満 -> 1/250 sec = 0.004 のみヒット）
		var shutterQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/Exposure Time",
			Operator = SearchTypeComparison.LessThan,
			Value = "1/100",
			IsConfigured = true,
		}.WherePredicate!);
		(await shutterQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["fast_wide.jpg"]);

		// 小数（FrameRate > 30）
		var fpsQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "FrameRate",
			Operator = SearchTypeComparison.GreaterThan,
			Value = "30",
			IsConfigured = true,
		}.WherePredicate!);
		(await fpsQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["auto_video.mp4"]);

		// 焦点距離の一致（24 mm == 24）
		var focalQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/Focal Length",
			Operator = SearchTypeComparison.Equal,
			Value = "24",
			IsConfigured = true,
		}.WherePredicate!);
		(await focalQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["fast_wide.jpg"]);
	}

	/// <summary>
	/// 日時型メタデータ（Date/Time Original）の日付単位比較が SQLite 上で <c>PARSE_METADATA_DATE_TICKS</c> に変換されて動作することを確認します。
	/// </summary>
	[Fact]
	public async Task SqliteQuery_DateTimeMetadata_ComparesUsingCustomSqlFunction() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var setupDb = await dbFactory.CreateDbContextAsync()) {
			setupDb.MediaItems.AddRange(
				CreateMediaItem("day1.jpg", [("Exif SubIFD/Date/Time Original", "2024:05:01 10:00:00")]),
				CreateMediaItem("day2.jpg", [("Exif SubIFD/Date/Time Original", "2024:05:02 18:30:00")]),
				CreateMediaItem("invalid.jpg", [("Exif SubIFD/Date/Time Original", "0000:00:00 00:00:00")]));
			await setupDb.SaveChangesAsync();
		}

		await using var db = await dbFactory.CreateDbContextAsync();

		var equalDayQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/Date/Time Original",
			Operator = SearchTypeComparison.Equal,
			Value = "2024-05-01",
			IsConfigured = true,
		}.WherePredicate!);
		equalDayQuery.ToQueryString().ShouldContain("PARSE_METADATA_DATE_TICKS", Case.Insensitive);
		(await equalDayQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["day1.jpg"]);

		var afterDayQuery = db.MediaItems.Where(new MetadataSearchCondition {
			Key = "Exif SubIFD/Date/Time Original",
			Operator = SearchTypeComparison.GreaterThan,
			Value = "2024-05-01",
			IsConfigured = true,
		}.WherePredicate!);
		(await afterDayQuery.Select(m => m.FilePath).ToListAsync()).ShouldBe(["day2.jpg"]);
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