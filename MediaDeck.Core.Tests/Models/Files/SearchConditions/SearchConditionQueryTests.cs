using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// 検索条件を実際の SQLite に対して実行し、一致するファイルを検証するテスト。
/// NULL の扱いや LIKE の一致規則は、式をメモリ上で評価しても再現できないためデータベースで確かめる。
/// </summary>
public sealed class SearchConditionQueryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 単語の除外条件が、場所の名前を持たないファイルまで結果から消さないことを検証します。
	/// </summary>
	[Fact]
	public async Task Word_Excluded_KeepsItemsWithoutPosition() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, "/a/cat.jpg"),
			TestMediaItems.Create(2, "/a/dog.jpg"),
			TestMediaItems.Create(3, "/a/bird.jpg", configure: x => x.Position = CreatePosition(1, "Cat Street")),
			TestMediaItems.Create(4, "/a/fish.jpg", configure: x => x.Position = CreatePosition(2, null)));

		var ids = await this.SearchAsync(new WordSearchCondition { Word = "cat", IsExcluded = true });

		ids.ShouldBe([2, 4]);
	}

	/// <summary>
	/// 評価の比較演算子が、境界の値を正しく含む・含まないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.GreaterThan, new long[] { 4, 5 })]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, new long[] { 3, 4, 5 })]
	[InlineData(SearchTypeComparison.Equal, new long[] { 3 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, new long[] { 1, 2, 3 })]
	[InlineData(SearchTypeComparison.LessThan, new long[] { 1, 2 })]
	public async Task Property_Rate_ComparesAtBoundary(SearchTypeComparison comparison, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			[.. Enumerable.Range(1, 5).Select(i => TestMediaItems.Create(i, configure: x => x.Rate = i))]);

		var ids = await this.SearchAsync(Property("Rate", comparison, "3"));

		ids.ShouldBe(expected);
	}

	/// <summary>
	/// 評価を 0（未評価）と比べたとき、-1（未評価の既定値）と 0 のファイルがどちらも 0 として扱われることを検証します。
	/// フィルターの結果（<c>FilterQueryTests.RateZero_TreatsStoredMinusOneAsUnrated</c>）と同じになります。
	/// </summary>
	/// <param name="comparison">比較演算子</param>
	/// <param name="value">比べる値</param>
	/// <param name="expected">一致するファイルの ID</param>
	[Theory]
	[InlineData(SearchTypeComparison.Equal, "0", new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "0", new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.LessThan, "0", new long[] { })]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, "0", new long[] { 1, 2, 3 })]
	[InlineData(SearchTypeComparison.GreaterThan, "0", new long[] { 3 })]
	[InlineData(SearchTypeComparison.Equal, "-1", new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.LessThan, "1", new long[] { 1, 2 })]
	public async Task Property_RateZero_TreatsStoredMinusOneAsUnrated(SearchTypeComparison comparison, string value, long[] expected) {
		await this.SeedUnratedItemsAsync();

		var ids = await this.SearchAsync(Property("Rate", comparison, value));

		ids.ShouldBe(expected);
	}

	/// <summary>
	/// 「評価 = 0」を除外にすると、評価を付けたファイルだけが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Property_RateZero_Excluded_KeepsRatedItemsOnly() {
		await this.SeedUnratedItemsAsync();

		var ids = await this.SearchAsync(Property("Rate", SearchTypeComparison.Equal, "0").WithExcluded(true));

		ids.ShouldBe([3]);
	}

	/// <summary>
	/// 撮影日時の条件は撮影日時がないファイルに一致せず、除外にすると撮影日時がないファイルも残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Property_TakenTime_TreatsMissingValueAsNotMatched() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.TakenTime = new DateTime(2025, 12, 31, 23, 59, 59)),
			TestMediaItems.Create(2, configure: x => x.TakenTime = new DateTime(2026, 1, 1)),
			TestMediaItems.Create(3));
		var condition = Property("TakenTime", SearchTypeComparison.GreaterThanOrEqual, "2026-01-01");

		(await this.SearchAsync(condition)).ShouldBe([2]);
		(await this.SearchAsync(condition.WithExcluded(true))).ShouldBe([1, 3]);
	}

	/// <summary>
	/// 時刻のない日付の条件が、その日の始まりから終わりまでとして比べられることを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.Equal, "2024-05-01", new long[] { 2, 3 })]
	[InlineData(SearchTypeComparison.GreaterThan, "2024-05-01", new long[] { 4 })]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, "2024-05-01", new long[] { 2, 3, 4 })]
	[InlineData(SearchTypeComparison.LessThan, "2024-05-01", new long[] { 1 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "2024-05-01", new long[] { 1, 2, 3 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "9999-12-31", new long[] { 1, 2, 3, 4 })]
	// 時刻がある場合は、その日時ちょうどと比べる
	[InlineData(SearchTypeComparison.GreaterThan, "2024-05-01 00:00:00", new long[] { 3, 4 })]
	[InlineData(SearchTypeComparison.Equal, "2024-05-01 13:00:00", new long[] { 3 })]
	public async Task Property_Date_ComparesWholeDay(SearchTypeComparison comparison, string value, long[] expected) {
		DateTime[] times = [new(2024, 4, 30, 23, 59, 59), new(2024, 5, 1), new(2024, 5, 1, 13, 0, 0), new(2024, 5, 2)];
		await TestMediaItems.SeedAsync(this._dbFactory, [.. times.Select((time, i) => TestMediaItems.Create(i + 1, configure: x => {
			x.CreationTime = time;
			x.TakenTime = time;
		}))]);

		(await this.SearchAsync(Property("CreationTime", comparison, value))).ShouldBe(expected);
		(await this.SearchAsync(Property("TakenTime", comparison, value))).ShouldBe(expected);
	}

	/// <summary>
	/// 最終閲覧日時の条件は開いた記録がないファイルに一致せず、除外にすると残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Property_LastViewedTime_TreatsMissingValueAsNotMatched() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.LastViewedTime = new DateTime(2025, 12, 31, 23, 59, 59)),
			TestMediaItems.Create(2, configure: x => x.LastViewedTime = new DateTime(2026, 1, 1)),
			TestMediaItems.Create(3));
		var condition = Property("LastViewedTime", SearchTypeComparison.GreaterThanOrEqual, "2026-01-01");

		(await this.SearchAsync(condition)).ShouldBe([2]);
		(await this.SearchAsync(condition.WithExcluded(true))).ShouldBe([1, 3]);
	}

	/// <summary>
	/// 再生時間の除外条件で、動画以外と長さが不明な動画が結果に残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Property_DurationExcluded_KeepsItemsWithoutDuration() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile { Duration = 120 }),
			TestMediaItems.Create(2, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile { Duration = 10 }),
			TestMediaItems.Create(3, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile()),
			TestMediaItems.Create(4));

		var ids = await this.SearchAsync(Property("Duration", SearchTypeComparison.GreaterThanOrEqual, "60").WithExcluded(true));

		ids.ShouldBe([2, 3, 4]);
	}

	/// <summary>
	/// 1 秒未満を切り捨てて「1:30」と表示される動画が、「1:30」の条件で同じ長さとして扱われることを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.Equal, "1:30", new long[] { 2, 3 })]
	[InlineData(SearchTypeComparison.GreaterThan, "1:30", new long[] { 4 })]
	[InlineData(SearchTypeComparison.GreaterThanOrEqual, "1:30", new long[] { 2, 3, 4 })]
	[InlineData(SearchTypeComparison.LessThan, "1:30", new long[] { 1 })]
	[InlineData(SearchTypeComparison.LessThanOrEqual, "1:30", new long[] { 1, 2, 3 })]
	[InlineData(SearchTypeComparison.GreaterThan, "90.2", new long[] { 3, 4 })]
	public async Task Property_Duration_ComparesAsDisplayed(SearchTypeComparison comparison, string value, long[] expected) {
		double[] durations = [89.9, 90, 90.52, 91];
		await TestMediaItems.SeedAsync(this._dbFactory, [.. durations.Select((duration, i) =>
			TestMediaItems.Create(i + 1, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile { Duration = duration }))]);

		(await this.SearchAsync(Property("Duration", comparison, value))).ShouldBe(expected);
	}

	/// <summary>
	/// 単位付きのサイズの等号が、画面に同じ値で表示されるファイルに一致することを検証します。
	/// </summary>
	[Theory]
	[InlineData(SearchTypeComparison.Equal, "1.5 MB", new long[] { 1, 2 })]
	[InlineData(SearchTypeComparison.Equal, "1572864", new long[] { 1 })]
	[InlineData(SearchTypeComparison.GreaterThan, "1.5 MB", new long[] { 2, 3 })]
	public async Task Property_FileSize_EqualsDisplayedSize(SearchTypeComparison comparison, string value, long[] expected) {
		long[] sizes = [1572864, 1572900, 1583350];
		await TestMediaItems.SeedAsync(this._dbFactory, [.. sizes.Select((size, i) => TestMediaItems.Create(i + 1, configure: x => x.FileSize = size))]);

		(await this.SearchAsync(Property("FileSize", comparison, value))).ShouldBe(expected);
	}

	/// <summary>
	/// 縦横比が小数で計算され、高さが不明なファイルでも 0 除算にならないことを検証します。
	/// </summary>
	[Fact]
	public async Task Property_AspectRatio_UsesFractionAndHandlesZeroHeight() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => (x.Width, x.Height) = (1600, 900)),
			TestMediaItems.Create(2, configure: x => (x.Width, x.Height) = (1000, 1000)),
			TestMediaItems.Create(3, configure: x => (x.Width, x.Height) = (900, 1600)),
			TestMediaItems.Create(4, configure: x => (x.Width, x.Height) = (900, 0)));

		(await this.SearchAsync(Property("AspectRatio", SearchTypeComparison.GreaterThan, "1.5"))).ShouldBe([1]);
		(await this.SearchAsync(Property("AspectRatio", SearchTypeComparison.LessThan, "1"))).ShouldBe([3, 4]);
		// 16:9 は 1.777… のため、小数 2 桁で入力しても一致させる
		(await this.SearchAsync(Property("AspectRatio", SearchTypeComparison.Equal, "1.78"))).ShouldBe([1]);
		(await this.SearchAsync(Property("AspectRatio", SearchTypeComparison.Equal, "1.8"))).ShouldBeEmpty();
	}

	/// <summary>
	/// 文字列の部分一致で、LIKE のワイルドカードにあたる文字がそのままの文字として扱われることを検証します。
	/// </summary>
	[Theory]
	[InlineData("100%", new long[] { 1 })]
	[InlineData("a_b", new long[] { 3 })]
	public async Task Property_Description_TreatsWildcardsLiterally(string value, long[] expected) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Description = "100% wool"),
			TestMediaItems.Create(2, configure: x => x.Description = "1000 sheep"),
			TestMediaItems.Create(3, configure: x => x.Description = "a_b"),
			TestMediaItems.Create(4, configure: x => x.Description = "axb"));

		var ids = await this.SearchAsync(Property("Description", SearchTypeComparison.Contains, value));

		ids.ShouldBe(expected);
	}

	/// <summary>
	/// タグ数・アルバム数が 0 件のファイルも条件に一致することを検証します。
	/// </summary>
	[Fact]
	public async Task Property_TagCountAndAlbumCount_MatchZero() {
		await this.SeedTagsAsync(1, 2);
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1),
			TestMediaItems.Create(2, configure: x => x.MediaItemTags = [new MediaItemTag { TagId = 1 }]),
			TestMediaItems.Create(3, configure: x => {
				x.MediaItemTags = [new MediaItemTag { TagId = 1 }, new MediaItemTag { TagId = 2 }];
				x.MediaItemAlbums = [new MediaItemAlbum { Album = new Album { Path = "trip" } }];
			}));

		(await this.SearchAsync(Property("TagCount", SearchTypeComparison.Equal, "0"))).ShouldBe([1]);
		(await this.SearchAsync(Property("TagCount", SearchTypeComparison.GreaterThanOrEqual, "2"))).ShouldBe([3]);
		(await this.SearchAsync(Property("AlbumCount", SearchTypeComparison.Equal, "0"))).ShouldBe([1, 2]);
	}

	/// <summary>
	/// サブフォルダを含む条件が、名前の先頭が同じだけの別フォルダや、ワイルドカード文字に一致する別フォルダを含まないことを検証します。
	/// </summary>
	[Fact]
	public async Task Folder_IncludeSubDirectories_ExcludesSimilarlyNamedFolders() {
		var target = JoinPath("media", "a_1%");
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, JoinPath("media", "a_1%", "1.jpg")),
			TestMediaItems.Create(2, JoinPath("media", "a_1%", "sub", "deep", "2.jpg")),
			TestMediaItems.Create(3, JoinPath("media", "a_1%b", "3.jpg")),
			TestMediaItems.Create(4, JoinPath("media", "ax10", "sub", "4.jpg")),
			TestMediaItems.Create(5, JoinPath("media", "5.jpg")));

		(await this.SearchAsync(new FolderSearchCondition { FolderPath = target, IncludeSubDirectories = true })).ShouldBe([1, 2]);
		(await this.SearchAsync(new FolderSearchCondition { FolderPath = target })).ShouldBe([1]);
	}

	/// <summary>
	/// ドライブ直下のフォルダ（末尾が区切り文字で終わるパス）でも、サブフォルダのファイルが見つかることを検証します。
	/// </summary>
	[Fact]
	public async Task Folder_IncludeSubDirectories_FindsDescendantsOfRoot() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, JoinPath("1.jpg")),
			TestMediaItems.Create(2, JoinPath("sub", "2.jpg")));

		var ids = await this.SearchAsync(new FolderSearchCondition { FolderPath = JoinPath(), IncludeSubDirectories = true });

		ids.ShouldBe([1, 2]);
	}

	/// <summary>
	/// フォルダツリーで選んだドライブ（末尾に区切り文字がない <c>D:</c>）の条件が、直下のファイルと配下のファイルに一致することを検証します。
	/// </summary>
	[Fact]
	public async Task Folder_DriveWithoutSeparator_FindsFilesInDriveRoot() {
		var drive = $"D:{Path.DirectorySeparatorChar}";
		var root = TestMediaItems.Create(1, $"{drive}1.jpg");
		root.DirectoryPath = drive;
		var child = TestMediaItems.Create(2, $"{drive}sub{Path.DirectorySeparatorChar}2.jpg");
		child.DirectoryPath = $"{drive}sub";
		await TestMediaItems.SeedAsync(this._dbFactory, root, child);

		(await this.SearchAsync(new FolderSearchCondition { FolderPath = "D:", IncludeSubDirectories = true })).ShouldBe([1, 2]);
		(await this.SearchAsync(new FolderSearchCondition { FolderPath = "D:" })).ShouldBe([1]);
	}

	/// <summary>
	/// サブアルバムを含む条件が、名前の先頭が同じだけの別アルバムを含まないことを検証します。
	/// </summary>
	[Fact]
	public async Task Album_IncludeSubAlbums_ExcludesSimilarlyNamedAlbums() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			CreateAlbumItem(1, "trip_1"),
			CreateAlbumItem(2, "trip_1/2026/spring"),
			CreateAlbumItem(3, "trip_10"),
			CreateAlbumItem(4, "tripx1/2026"),
			TestMediaItems.Create(5));

		(await this.SearchAsync(new AlbumSearchCondition { AlbumPath = "trip_1", IncludeSubAlbums = true })).ShouldBe([1, 2]);
		(await this.SearchAsync(new AlbumSearchCondition { AlbumPath = "trip_1" })).ShouldBe([1]);
	}

	/// <summary>
	/// 親のタグの条件が子孫タグのファイルに一致し、除外にするとタグのないファイルが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Tag_MatchesDescendantsAndExcludesThem() {
		await this.SeedTagsAsync(1, 2, 3);
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.MediaItemTags = [new MediaItemTag { TagId = 1 }]),
			TestMediaItems.Create(2, configure: x => x.MediaItemTags = [new MediaItemTag { TagId = 2 }, new MediaItemTag { TagId = 3 }]),
			TestMediaItems.Create(3, configure: x => x.MediaItemTags = [new MediaItemTag { TagId = 3 }]),
			TestMediaItems.Create(4));
		var condition = CreateTagCondition(1, 1, 2);

		(await this.SearchAsync(condition)).ShouldBe([1, 2]);
		(await this.SearchAsync(condition.WithExcluded(true))).ShouldBe([3, 4]);
	}

	/// <summary>
	/// 住所の条件が、同じ名前の市でも上位の地域が違うファイルに一致しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Address_MatchesWholeHierarchy() {
		var tokyoFuchu = CreatePosition(1, "Fuchu, Tokyo", acquired: true, ("state", "Tokyo"), ("city", "Fuchu"));
		var hiroshimaFuchu = CreatePosition(2, "Fuchu, Hiroshima", acquired: true, ("state", "Hiroshima"), ("city", "Fuchu"));
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Position = tokyoFuchu),
			TestMediaItems.Create(2, configure: x => x.Position = hiroshimaFuchu),
			TestMediaItems.Create(3));
		var root = new Address([tokyoFuchu, hiroshimaFuchu]);
		var tokyo = root.Children.Single(x => x.Name == "Tokyo");
		var fuchuInTokyo = tokyo.Children.Single();

		(await this.SearchAsync(new AddressSearchCondition { Address = tokyo })).ShouldBe([1]);
		(await this.SearchAsync(new AddressSearchCondition { Address = fuchuInTokyo })).ShouldBe([1]);
		(await this.SearchAsync(new AddressSearchCondition { Address = fuchuInTokyo, IsExcluded = true })).ShouldBe([2, 3]);
	}

	/// <summary>
	/// 同一座標に同じ種別（<c>locality</c> 等）の住所が複数階層ある場合でも、階層ごとに正しく検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task Address_MatchesHierarchyWithDuplicateTypes() {
		var manhattan = CreatePosition(1, "New York, Manhattan", acquired: true, ("country", "United States"), ("locality", "Manhattan"), ("locality", "New York"));
		var brooklyn = CreatePosition(2, "New York, Brooklyn", acquired: true, ("country", "United States"), ("locality", "Brooklyn"), ("locality", "New York"));
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Position = manhattan),
			TestMediaItems.Create(2, configure: x => x.Position = brooklyn),
			TestMediaItems.Create(3));
		var root = new Address([manhattan, brooklyn]);
		var us = root.Children.Single();
		var manhattanNode = us.Children.Single(x => x.Name == "Manhattan");
		var newYorkInManhattan = manhattanNode.Children.Single();
		var brooklynNode = us.Children.Single(x => x.Name == "Brooklyn");

		(await this.SearchAsync(new AddressSearchCondition { Address = manhattanNode })).ShouldBe([1]);
		(await this.SearchAsync(new AddressSearchCondition { Address = newYorkInManhattan })).ShouldBe([1]);
		(await this.SearchAsync(new AddressSearchCondition { Address = brooklynNode })).ShouldBe([2]);
	}

	/// <summary>
	/// 住所が未取得の座標と、取得できなかった座標を区別して検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task Address_DistinguishesNotAcquiredAndFailed() {
		var acquired = CreatePosition(1, "Tokyo", acquired: true, ("state", "Tokyo"));
		var notAcquired = CreatePosition(2, null);
		var failed = CreatePosition(3, null, acquired: true);
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Position = acquired),
			TestMediaItems.Create(2, configure: x => x.Position = notAcquired),
			TestMediaItems.Create(3, configure: x => x.Position = failed),
			TestMediaItems.Create(4));
		var root = new Address([acquired, notAcquired, failed]);

		(await this.SearchAsync(new AddressSearchCondition { Address = root.Children.Single(x => x.IsYet) })).ShouldBe([2]);
		(await this.SearchAsync(new AddressSearchCondition { Address = root.Children.Single(x => x.IsFailure) })).ShouldBe([3]);
	}

	/// <summary>
	/// 行の中は AND、行同士は OR で結ばれ、除外は置かれた行の中だけに効くことを検証します。
	/// </summary>
	[Fact]
	public async Task Rows_CombineTagRatePeriodAndExtension() {
		await this.SeedTagsAsync(1);
		await TestMediaItems.SeedAsync(this._dbFactory,
			Create(1, "/m/1.jpg", 5, 2026, tagged: true),
			Create(2, "/m/2.png", 5, 2026, tagged: true),
			Create(3, "/m/3.jpg", 2, 2026, tagged: true),
			Create(4, "/m/4.jpg", 5, 2024, tagged: true),
			Create(5, "/m/5.jpg", 5, 2026, tagged: false),
			Create(6, "/m/6.png", 0, 2020, tagged: false));

		var ids = await this.SearchAsync(
			CreateTagCondition(1, 1),
			Property("Rate", SearchTypeComparison.GreaterThanOrEqual, "4"),
			Property("CreationTime", SearchTypeComparison.GreaterThanOrEqual, "2026-01-01"),
			new WordSearchCondition { Word = ".png", IsExcluded = true },
			new OrSeparatorSearchCondition(),
			new WordSearchCondition { Word = ".png" },
			CreateTagCondition(1, 1).WithExcluded(true));

		ids.ShouldBe([1, 6]);

		static MediaItem Create(long id, string path, int rate, int year, bool tagged) {
			return TestMediaItems.Create(id, path, configure: x => {
				x.Rate = rate;
				x.CreationTime = new DateTime(year, 6, 1);
				x.MediaItemTags = tagged ? [new MediaItemTag { TagId = 1 }] : [];
			});
		}
	}

	private async Task<long[]> SearchAsync(params ISearchCondition[] conditions) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.Where(conditions).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}

	/// <summary>
	/// 未評価のファイル（-1 と 0）と、評価が 1 のファイルを登録します。
	/// </summary>
	private async Task SeedUnratedItemsAsync() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Rate = -1),
			TestMediaItems.Create(2, configure: x => x.Rate = 0),
			TestMediaItems.Create(3, configure: x => x.Rate = 1));
	}

	private async Task SeedTagsAsync(params int[] tagIds) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.Tags.AddRange(tagIds.Select(id => new Tag { TagId = id, TagName = $"tag{id}", Detail = string.Empty }));
		await db.SaveChangesAsync();
	}

	private static PropertySearchCondition Property(string name, SearchTypeComparison comparison, string value) {
		return new PropertySearchCondition { PropertyName = name, Operator = comparison, Value = value, IsConfigured = true };
	}

	private static TagSearchCondition CreateTagCondition(int tagId, params int[] selfAndDescendantIds) {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.GetSelfAndDescendantTagIds(tagId)).Returns([.. selfAndDescendantIds]);
		return new TagSearchCondition(tagsManager.Object) { TagId = tagId };
	}

	private static MediaItem CreateAlbumItem(long id, string albumPath) {
		return TestMediaItems.Create(id, configure: x => x.MediaItemAlbums = [new MediaItemAlbum { Album = new Album { Path = albumPath } }]);
	}

	/// <summary>
	/// 場所のレコードを作ります。
	/// </summary>
	/// <param name="coordinate">緯度・経度に使う値</param>
	/// <param name="displayName">場所の表示名</param>
	/// <param name="acquired">住所を取得済みかどうか</param>
	/// <param name="addresses">住所の要素（広域から順に並べる）</param>
	/// <returns>場所のレコード</returns>
	private static Position CreatePosition(double coordinate, string? displayName, bool acquired = false, params (string Type, string Name)[] addresses) {
		return new Position {
			Latitude = coordinate,
			Longitude = coordinate,
			DisplayName = displayName,
			IsAcquired = acquired,
			Addresses = [.. addresses.Select((x, i) => new PositionAddress { Type = x.Type, Name = x.Name, SequenceNumber = i })],
			MediaItems = [],
		};
	}

	/// <summary>
	/// 実行している OS のルートからのパスを作ります。
	/// </summary>
	/// <param name="segments">ルートより下のパスの要素</param>
	/// <returns>パス</returns>
	private static string JoinPath(params string[] segments) {
		var root = OperatingSystem.IsWindows() ? @"C:\" : "/";
		return Path.Combine([root, .. segments]);
	}
}