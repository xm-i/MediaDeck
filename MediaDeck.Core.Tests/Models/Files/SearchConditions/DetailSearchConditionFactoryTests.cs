using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="DetailSearchConditionFactory"/> の条件生成と SQLite クエリ実行のテストクラスです。
/// </summary>
public sealed class DetailSearchConditionFactoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 日時 6 粒度（および未定義 enum のフォールバック）が SQLite 上で期待どおりに絞り込めることを検証します。
	/// </summary>
	/// <param name="precision">粒度</param>
	/// <param name="expectedIds">一致が期待されるメディア ID</param>
	[Theory]
	[InlineData(DetailDateSearchPrecision.Year, new long[] { 1, 2, 3, 4, 5, 6, 7 })]
	[InlineData(DetailDateSearchPrecision.Month, new long[] { 2, 3, 4, 5, 6 })]
	[InlineData(DetailDateSearchPrecision.Day, new long[] { 3, 4, 5, 6 })]
	[InlineData(DetailDateSearchPrecision.Hour, new long[] { 4, 5, 6 })]
	[InlineData(DetailDateSearchPrecision.Minute, new long[] { 5, 6 })]
	[InlineData(DetailDateSearchPrecision.Second, new long[] { 6 })]
	[InlineData((DetailDateSearchPrecision)999, new long[] { 3, 4, 5, 6 })]
	public async Task CreateDatePropertyConditions_AllPrecisions_QueryAgainstSqlite(DetailDateSearchPrecision precision, long[] expectedIds) {
		var target = new DateTime(2024, 2, 29, 14, 30, 45, 500);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.CreationTime = new DateTime(2024, 1, 15, 0, 0, 0)),
			TestMediaItems.Create(2, configure: x => x.CreationTime = new DateTime(2024, 2, 28, 23, 59, 59)),
			TestMediaItems.Create(3, configure: x => x.CreationTime = new DateTime(2024, 2, 29, 13, 59, 59)),
			TestMediaItems.Create(4, configure: x => x.CreationTime = new DateTime(2024, 2, 29, 14, 29, 59)),
			TestMediaItems.Create(5, configure: x => x.CreationTime = new DateTime(2024, 2, 29, 14, 30, 44, 999)),
			TestMediaItems.Create(6, configure: x => x.CreationTime = new DateTime(2024, 2, 29, 14, 30, 45, 999)),
			TestMediaItems.Create(7, configure: x => x.CreationTime = new DateTime(2024, 3, 1, 0, 0, 0)),
			TestMediaItems.Create(8, configure: x => x.CreationTime = new DateTime(2025, 1, 1, 0, 0, 0)));

		var conditions = DetailSearchConditionFactory.CreateDatePropertyConditions(nameof(MediaItem.CreationTime), target, precision);

		conditions.ShouldNotBeEmpty();
		(await this.SearchAsync(conditions)).ShouldBe(expectedIds);
	}

	/// <summary>
	/// <c>9999-12-31 23:59:59</c> の境界で例外を起こさず条件を生成できることを検証します。
	/// </summary>
	/// <param name="precision">粒度</param>
	[Theory]
	[InlineData(DetailDateSearchPrecision.Year)]
	[InlineData(DetailDateSearchPrecision.Month)]
	[InlineData(DetailDateSearchPrecision.Day)]
	[InlineData(DetailDateSearchPrecision.Hour)]
	[InlineData(DetailDateSearchPrecision.Minute)]
	[InlineData(DetailDateSearchPrecision.Second)]
	public async Task CreateDatePropertyConditions_MaxDateBoundary_DoesNotOverflowAndMatches(DetailDateSearchPrecision precision) {
		var maxSecond = new DateTime(9999, 12, 31, 23, 59, 59);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.CreationTime = maxSecond),
			TestMediaItems.Create(2, configure: x => x.CreationTime = new DateTime(2024, 1, 1)));

		var conditions = DetailSearchConditionFactory.CreateDatePropertyConditions(nameof(MediaItem.CreationTime), maxSecond, precision);

		(await this.SearchAsync(conditions)).ShouldBe([1]);
	}

	/// <summary>
	/// カメラ・レンズ・解像度・ファイルサイズ・再生時間・ページ数/ファイル数・使用回数・説明・フォルダ・評価の条件生成と SQLite クエリを検証します。
	/// </summary>
	[Fact]
	public async Task BuiltInPropertyFactories_GenerateExpectedConditionsAndQuerySqlite() {
		var dirA = Path.Combine("library", "album");
		var dirSub = Path.Combine(dirA, "sub");
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, Path.Combine(dirA, "a.jpg"), MediaType.Image, configure: x => {
				x.DirectoryPath = dirA;
				x.CameraMake = "Canon";
				x.CameraModel = "EOS R6";
				x.LensModel = "RF 50mm";
				x.Width = 1920;
				x.Height = 1080;
				x.FileSize = (long)Math.Round(1.501 * 1024 * 1024);
				x.UsageCount = 5;
				x.Description = "  Sunset  ";
				x.Rate = -1;
			}),
			TestMediaItems.Create(2, Path.Combine(dirSub, "b.jpg"), MediaType.Image, configure: x => {
				x.DirectoryPath = dirSub;
				x.CameraMake = "Sony";
				x.Width = 1920;
				x.Height = 1200;
				x.FileSize = 3 * 1024 * 1024;
				x.UsageCount = 2;
				x.Description = "Sunset";
				x.Rate = 0;
			}),
			TestMediaItems.Create(3, Path.Combine(dirA, "c.mp4"), MediaType.Video, configure: x => {
				x.DirectoryPath = dirA;
				x.VideoFile = new VideoFile { Duration = 90.8 };
				x.Rate = 4;
			}),
			TestMediaItems.Create(4, Path.Combine(dirA, "d.pdf"), MediaType.Pdf, configure: x => {
				x.DirectoryPath = dirA;
				x.Metadata = new MediaMetadata { Entries = [new() { Key = "PageCount", Value = "12" }] };
			}),
			TestMediaItems.Create(5, Path.Combine(dirA, "e.zip"), MediaType.Archive, configure: x => {
				x.DirectoryPath = dirA;
				x.Metadata = new MediaMetadata { Entries = [new() { Key = "PageCount", Value = "12" }] };
			}));

		// カメラ（機種優先、無ければメーカー、両方空なら空）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateCameraConditions("Canon", " EOS R6 "))).ShouldBe([1]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateCameraConditions(" Sony ", " "))).ShouldBe([2]);
		DetailSearchConditionFactory.CreateCameraConditions(null, " ").ShouldBeEmpty();

		// レンズ
		(await this.SearchAsync(DetailSearchConditionFactory.CreateLensConditions(" RF 50mm "))).ShouldBe([1]);
		DetailSearchConditionFactory.CreateLensConditions("").ShouldBeEmpty();

		// 解像度（幅と高さの両方で一致）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateResolutionConditions(new ComparableSize(1920, 1080)))).ShouldBe([1]);
		DetailSearchConditionFactory.CreateResolutionConditions(new ComparableSize(0, 1080)).ShouldBeEmpty();

		// ファイルサイズ（表示丸め幅で一致）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateFileSizeConditions((long)Math.Round(1.50 * 1024 * 1024)))).ShouldBe([1]);

		// 再生時間（秒切り捨ての 1 秒幅で一致）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateDurationConditions(90.2))).ShouldBe([3]);
		DetailSearchConditionFactory.CreateDurationConditions(double.NaN).ShouldBeEmpty();
		DetailSearchConditionFactory.CreateDurationConditions(-1).ShouldBeEmpty();

		// ページ数/ファイル数（PDF と Archive が混ざらない）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateFileCountConditions(MediaType.Pdf, 12))).ShouldBe([4]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateFileCountConditions(MediaType.Archive, 12))).ShouldBe([5]);
		DetailSearchConditionFactory.CreateFileCountConditions(MediaType.Image, 12).ShouldBeEmpty();

		// 使用回数
		(await this.SearchAsync(DetailSearchConditionFactory.CreateUsageCountConditions(5))).ShouldBe([1]);

		// 説明文（Trim せず厳密一致）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateDescriptionConditions("  Sunset  "))).ShouldBe([1]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateDescriptionConditions("Sunset"))).ShouldBe([2]);
		DetailSearchConditionFactory.CreateDescriptionConditions("   ").ShouldBeEmpty();

		// フォルダ（サブフォルダを含めない）
		var folderConditions = DetailSearchConditionFactory.CreateFolderConditions(dirA);
		folderConditions.ShouldHaveSingleItem().ShouldBeOfType<FolderSearchCondition>().IncludeSubDirectories.ShouldBeFalse();
		(await this.SearchAsync(folderConditions)).ShouldBe([1, 3, 4, 5]);
		DetailSearchConditionFactory.CreateFolderConditions(" ").ShouldBeEmpty();

		// 評価（未評価 -1 と 0 を同一視）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateRateConditions(-1))).ShouldBe([1, 2, 4, 5]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateRateConditions(0))).ShouldBe([1, 2, 4, 5]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateRateConditions(4))).ShouldBe([3]);
	}

	/// <summary>
	/// メタデータのテキスト・数値・F値・シャッター速度・非数値・日時・日付のみ・不正日時の検索可否と SQLite クエリを検証します。
	/// </summary>
	[Fact]
	public async Task MetadataFactories_ValidateValuesAndQuerySqlite() {
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "Exif IFD0/Make", Value = "Canon" },
					new() { Key = "Exif SubIFD/F-Number", Value = "f/2.8" },
					new() { Key = "Exif SubIFD/Exposure Time", Value = "1/250 sec" },
					new() { Key = "Exif SubIFD/Date/Time Original", Value = "2024:05:01 12:34:56" },
					new() { Key = "GPS/GPS Date Stamp", Value = "2024:05:01" },
				],
			}),
			TestMediaItems.Create(2, configure: x => x.Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "Exif SubIFD/ISO Speed Ratings", Value = "Auto" },
					new() { Key = "Exif SubIFD/Date/Time Original", Value = "2024:05:01 12:34:59" },
					new() { Key = "GPS/GPS Date Stamp", Value = "2024:05:02" },
				],
			}),
			TestMediaItems.Create(3, configure: x => x.Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "Exif SubIFD/Date/Time Original", Value = "0000:00:00 00:00:00" },
				],
			}));

		// テキスト
		DetailSearchConditionFactory.CanSearchMetadata("Exif IFD0/Make", "Canon").ShouldBeTrue();
		(await this.SearchAsync(DetailSearchConditionFactory.CreateMetadataConditions("Exif IFD0/Make", "Canon", DetailDateSearchPrecision.Day))).ShouldBe([1]);

		// F値・シャッター速度
		DetailSearchConditionFactory.CanSearchMetadata("Exif SubIFD/F-Number", "f/2.8").ShouldBeTrue();
		(await this.SearchAsync(DetailSearchConditionFactory.CreateMetadataConditions("Exif SubIFD/F-Number", "f/2.8", DetailDateSearchPrecision.Day))).ShouldBe([1]);
		DetailSearchConditionFactory.CanSearchMetadata("Exif SubIFD/Exposure Time", "1/250 sec").ShouldBeTrue();
		(await this.SearchAsync(DetailSearchConditionFactory.CreateMetadataConditions("Exif SubIFD/Exposure Time", "1/250 sec", DetailDateSearchPrecision.Day))).ShouldBe([1]);

		// 非数値テキストの数値型キー・不正日時・空白は検索不可
		DetailSearchConditionFactory.CanSearchMetadata("Exif SubIFD/ISO Speed Ratings", "Auto").ShouldBeFalse();
		DetailSearchConditionFactory.CreateMetadataConditions("Exif SubIFD/ISO Speed Ratings", "Auto", DetailDateSearchPrecision.Day).ShouldBeEmpty();
		DetailSearchConditionFactory.CanSearchMetadata("Exif SubIFD/Date/Time Original", "0000:00:00 00:00:00").ShouldBeFalse();
		DetailSearchConditionFactory.CanSearchMetadata(" ", "value").ShouldBeFalse();
		DetailSearchConditionFactory.CanSearchMetadata("key", " ").ShouldBeFalse();

		// 日時（秒精度と分精度）
		(await this.SearchAsync(DetailSearchConditionFactory.CreateMetadataConditions("Exif SubIFD/Date/Time Original", "2024:05:01 12:34:56", DetailDateSearchPrecision.Second))).ShouldBe([1]);
		(await this.SearchAsync(DetailSearchConditionFactory.CreateMetadataConditions("Exif SubIFD/Date/Time Original", "2024:05:01 12:34:56", DetailDateSearchPrecision.Minute))).ShouldBe([1, 2]);

		// EXIF 日付のみ（コロンを含む "2024:05:01"）は Second 指定でも Day に丸められる
		var gpsConditions = DetailSearchConditionFactory.CreateMetadataConditions("GPS/GPS Date Stamp", "2024:05:01", DetailDateSearchPrecision.Second);
		var gpsCondition = gpsConditions.ShouldHaveSingleItem().ShouldBeOfType<MetadataSearchCondition>();
		gpsCondition.Operator.ShouldBe(SearchTypeComparison.Equal);
		gpsCondition.Value.ShouldBe("2024-05-01");
		(await this.SearchAsync(gpsConditions)).ShouldBe([1]);
	}

	/// <summary>
	/// SQLite の <c>LIKE</c> パターン長上限（50,000 バイト）以内の値のみ検索可能と判定され、
	/// 50,000 バイトちょうどで SQLite クエリが成功し、エスケープ後または UTF-8 換算で超えるキー・値は除外されることを検証します。
	/// </summary>
	[Fact]
	public async Task MetadataFactories_EnforceSqliteLikePatternByteLimit() {
		var exactLimitValue = new string('a', 50_000);
		var overLimitValue = new string('a', 50_001);
		var overLimitAfterEscape = new string('_', 25_001);
		var overLimitMultiByte = new string('あ', 16_667);
		var overLimitKey = new string('k', 50_001);

		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Metadata = new MediaMetadata {
				Entries = [new() { Key = "Workflow", Value = exactLimitValue }],
			}));

		// ちょうど 50,000 バイトは検索可能かつ SQLite で一致する
		DetailSearchConditionFactory.CanSearchMetadata("Workflow", exactLimitValue).ShouldBeTrue();
		var conditions = DetailSearchConditionFactory.CreateMetadataConditions("Workflow", exactLimitValue, DetailDateSearchPrecision.Day);
		(await this.SearchAsync(conditions)).ShouldBe([1]);

		// 上限超過（ASCII、エスケープ後、UTF-8 マルチバイト、キー超過）はいずれも検索不可
		DetailSearchConditionFactory.CanSearchMetadata("Workflow", overLimitValue).ShouldBeFalse();
		DetailSearchConditionFactory.CreateMetadataConditions("Workflow", overLimitValue, DetailDateSearchPrecision.Day).ShouldBeEmpty();
		DetailSearchConditionFactory.CanSearchMetadata("Workflow", overLimitAfterEscape).ShouldBeFalse();
		DetailSearchConditionFactory.CanSearchMetadata("Workflow", overLimitMultiByte).ShouldBeFalse();
		DetailSearchConditionFactory.CanSearchMetadata(overLimitKey, "value").ShouldBeFalse();
	}

	/// <summary>
	/// 現在のカルチャがカンマ小数点でもファイルサイズ検索条件がインバリアント表記で生成されることを検証します。
	/// </summary>
	[Fact]
	public void CreateFileSizeConditions_UsesInvariantFormat() {
		using var _ = new TestCultureScope("de-DE");
		var condition = DetailSearchConditionFactory.CreateFileSizeConditions(1536)
			.ShouldHaveSingleItem()
			.ShouldBeOfType<PropertySearchCondition>();
		condition.Value.ShouldBe(1.5.ToString("0.00", CultureInfo.InvariantCulture) + " KB");
	}

	private async Task<long[]> SearchAsync(IReadOnlyList<ISearchCondition> conditions) {
		var predicate = SearchConditionRows.BuildPredicate(conditions).ShouldNotBeNull();
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.Where(predicate).OrderBy(x => x.MediaItemId).Select(x => x.MediaItemId).ToArrayAsync();
	}
}