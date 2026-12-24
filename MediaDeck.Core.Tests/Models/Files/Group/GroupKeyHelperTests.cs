using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files.Group;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Group;

/// <summary>
/// <see cref="GroupKeyHelper"/> の単体テスト。
/// </summary>
public sealed class GroupKeyHelperTests {
	private readonly IStringProvider _stringProvider = new FormatAwareStubStringProvider();

	[Fact]
	public void GetGroupDescriptor_CreationTime_ClassifiesAllRelativeBuckets() {
		// 週の始まりが日曜日の地域設定で検証する
		using var _ = new TestCultureScope("en-US");
		// 2026-12-16 (水) を基準日とする (DayOfWeek = 3 -> ThisWeekStart = 12/13, LastWeekStart = 12/06, ThisMonth = 12/01, LastMonth = 11/01)
		var referenceDate = new DateTime(2026, 12, 16);

		this.AssertDateBucket(new DateTime(2026, 12, 17, 0, 0, 0), referenceDate, "date:future", "Group_Date_Future");
		this.AssertDateBucket(new DateTime(2026, 12, 16, 23, 59, 59), referenceDate, "date:today", "Group_Date_Today");
		this.AssertDateBucket(new DateTime(2026, 12, 15, 12, 0, 0), referenceDate, "date:yesterday", "Group_Date_Yesterday");
		this.AssertDateBucket(new DateTime(2026, 12, 13, 0, 0, 0), referenceDate, "date:thisweek", "Group_Date_ThisWeek");
		this.AssertDateBucket(new DateTime(2026, 12, 6, 0, 0, 0), referenceDate, "date:lastweek", "Group_Date_LastWeek");
		this.AssertDateBucket(new DateTime(2026, 12, 1, 0, 0, 0), referenceDate, "date:thismonth", "Group_Date_ThisMonth");
		this.AssertDateBucket(new DateTime(2026, 11, 1, 0, 0, 0), referenceDate, "date:lastmonth", "Group_Date_LastMonth");
		this.AssertDateBucket(new DateTime(2026, 10, 31, 23, 59, 59), referenceDate, "date:2026-10", "Group_Date_YearMonthFormat:2026,10");
	}

	[Fact]
	public void GetGroupDescriptor_CreationTime_HandlesMonthBoundaryInsideWeek() {
		using var _ = new TestCultureScope("en-US");
		// 2026-05-01 (金) -> ThisWeekStart = 04/26, LastWeekStart = 04/19, ThisMonthStart = 05/01, LastMonthStart = 04/01
		var referenceDate = new DateTime(2026, 5, 1);

		this.AssertDateBucket(new DateTime(2026, 5, 1, 9, 0, 0), referenceDate, "date:today", "Group_Date_Today");
		this.AssertDateBucket(new DateTime(2026, 4, 30, 15, 0, 0), referenceDate, "date:yesterday", "Group_Date_Yesterday");
		this.AssertDateBucket(new DateTime(2026, 4, 27, 10, 0, 0), referenceDate, "date:thisweek", "Group_Date_ThisWeek");
		this.AssertDateBucket(new DateTime(2026, 4, 20, 10, 0, 0), referenceDate, "date:lastweek", "Group_Date_LastWeek");
		this.AssertDateBucket(new DateTime(2026, 4, 5, 10, 0, 0), referenceDate, "date:lastmonth", "Group_Date_LastMonth");
		this.AssertDateBucket(new DateTime(2026, 3, 25, 10, 0, 0), referenceDate, "date:2026-03", "Group_Date_YearMonthFormat:2026,3");
	}

	/// <summary>
	/// 週の始まりが月曜日の地域設定では、「今週」「先週」の境界が月曜日になることを検証します。
	/// </summary>
	[Fact]
	public void GetGroupDescriptor_CreationTime_UsesCultureFirstDayOfWeek() {
		using var _ = new TestCultureScope("de-DE");
		// 2026-12-16 (水) -> ThisWeekStart = 12/14 (月), LastWeekStart = 12/07 (月)
		var referenceDate = new DateTime(2026, 12, 16);

		this.AssertDateBucket(new DateTime(2026, 12, 14, 0, 0, 0), referenceDate, "date:thisweek", "Group_Date_ThisWeek");
		this.AssertDateBucket(new DateTime(2026, 12, 13, 23, 59, 59), referenceDate, "date:lastweek", "Group_Date_LastWeek");
		this.AssertDateBucket(new DateTime(2026, 12, 7, 0, 0, 0), referenceDate, "date:lastweek", "Group_Date_LastWeek");
		this.AssertDateBucket(new DateTime(2026, 12, 6, 23, 59, 59), referenceDate, "date:thismonth", "Group_Date_ThisMonth");
	}

	/// <summary>
	/// 週の最初の日が、週の始まりの曜日に応じて求められることを検証します。
	/// </summary>
	/// <param name="date">日付</param>
	/// <param name="firstDayOfWeek">週の始まりの曜日</param>
	/// <param name="expected">期待する週の最初の日</param>
	[Theory]
	[InlineData("2026-12-16", DayOfWeek.Sunday, "2026-12-13")]
	[InlineData("2026-12-16", DayOfWeek.Monday, "2026-12-14")]
	[InlineData("2026-12-13", DayOfWeek.Sunday, "2026-12-13")]
	[InlineData("2026-12-13", DayOfWeek.Monday, "2026-12-07")]
	[InlineData("2026-12-14", DayOfWeek.Monday, "2026-12-14")]
	[InlineData("2026-12-18", DayOfWeek.Saturday, "2026-12-12")]
	[InlineData("2026-12-19", DayOfWeek.Saturday, "2026-12-19")]
	public void GetWeekStart_ReturnsFirstDayOfWeek(string date, DayOfWeek firstDayOfWeek, string expected) {
		var parsed = DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
		GroupKeyHelper.GetWeekStart(parsed, firstDayOfWeek)
			.ShouldBe(DateTime.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
	}

	[Theory]
	[InlineData(0L, "size:0", "Group_FileSize_Empty")]
	[InlineData(1L, "size:1", "Group_FileSize_Under100KB")]
	[InlineData(102399L, "size:1", "Group_FileSize_Under100KB")]
	[InlineData(102400L, "size:2", "Group_FileSize_100KBTo1MB")]
	[InlineData(1048575L, "size:2", "Group_FileSize_100KBTo1MB")]
	[InlineData(1048576L, "size:3", "Group_FileSize_1MBTo10MB")]
	[InlineData(10485759L, "size:3", "Group_FileSize_1MBTo10MB")]
	[InlineData(10485760L, "size:4", "Group_FileSize_10MBTo50MB")]
	[InlineData(52428799L, "size:4", "Group_FileSize_10MBTo50MB")]
	[InlineData(52428800L, "size:5", "Group_FileSize_50MBTo100MB")]
	[InlineData(104857599L, "size:5", "Group_FileSize_50MBTo100MB")]
	[InlineData(104857600L, "size:6", "Group_FileSize_100MBTo500MB")]
	[InlineData(524287999L, "size:6", "Group_FileSize_100MBTo500MB")]
	[InlineData(524288000L, "size:7", "Group_FileSize_500MBTo1GB")]
	[InlineData(1073741823L, "size:7", "Group_FileSize_500MBTo1GB")]
	[InlineData(1073741824L, "size:8", "Group_FileSize_1GBTo5GB")]
	[InlineData(5368709119L, "size:8", "Group_FileSize_1GBTo5GB")]
	[InlineData(5368709120L, "size:9", "Group_FileSize_5GBTo10GB")]
	[InlineData(10737418239L, "size:9", "Group_FileSize_5GBTo10GB")]
	[InlineData(10737418240L, "size:10", "Group_FileSize_10GBTo20GB")]
	[InlineData(21474836479L, "size:10", "Group_FileSize_10GBTo20GB")]
	[InlineData(21474836480L, "size:11", "Group_FileSize_20GBTo30GB")]
	[InlineData(32212254719L, "size:11", "Group_FileSize_20GBTo30GB")]
	[InlineData(32212254720L, "size:12", "Group_FileSize_30GBTo40GB")]
	[InlineData(42949672959L, "size:12", "Group_FileSize_30GBTo40GB")]
	[InlineData(42949672960L, "size:13", "Group_FileSize_40GBTo50GB")]
	[InlineData(53687091199L, "size:13", "Group_FileSize_40GBTo50GB")]
	[InlineData(53687091200L, "size:14", "Group_FileSize_50GBPlus")]
	public void GetGroupDescriptor_FileSize_ClassifiesThresholdsCorrectly(long fileSize, string expectedId, string expectedName) {
		var item = CreateMockItem(fileSize: fileSize);
		var result = GroupKeyHelper.GetGroupDescriptor(item, GroupKey.FileSize, DateTime.Today, this._stringProvider);
		result.Id.ShouldBe(expectedId);
		result.DisplayName.ShouldBe(expectedName);
	}

	[Theory]
	[InlineData(0, 0, "res:0", "Group_Resolution_Unknown")]
	[InlineData(320, 240, "res:1", "Group_Resolution_Tiny")]
	[InlineData(640, 480, "res:2", "Group_Resolution_SD")]
	[InlineData(1280, 720, "res:3", "Group_Resolution_HD")]
	[InlineData(1920, 1080, "res:4", "Group_Resolution_FullHD")]
	[InlineData(2560, 1440, "res:5", "Group_Resolution_WQHD")]
	[InlineData(3840, 2160, "res:6", "Group_Resolution_4K")]
	[InlineData(7680, 4320, "res:7", "Group_Resolution_8K")]
	public void GetGroupDescriptor_Resolution_ClassifiesCorrectly(int width, int height, string expectedId, string expectedName) {
		var item = CreateMockItem(resolution: width > 0 ? new ComparableSize(width, height) : null);
		var result = GroupKeyHelper.GetGroupDescriptor(item, GroupKey.Resolution, DateTime.Today, this._stringProvider);
		result.Id.ShouldBe(expectedId);
		result.DisplayName.ShouldBe(expectedName);
	}

	[Theory]
	[InlineData(null, "duration:0", "Group_Duration_None", 0)]
	[InlineData(0d, "duration:0", "Group_Duration_None", 0)]
	[InlineData(-1d, "duration:0", "Group_Duration_None", 0)]
	[InlineData(0.5d, "duration:1", "Group_Duration_Under1Min", 1)]
	[InlineData(59.9d, "duration:1", "Group_Duration_Under1Min", 1)]
	[InlineData(60d, "duration:2", "Group_Duration_1MinTo5Min", 2)]
	[InlineData(299.9d, "duration:2", "Group_Duration_1MinTo5Min", 2)]
	[InlineData(300d, "duration:3", "Group_Duration_5MinTo10Min", 3)]
	[InlineData(599.9d, "duration:3", "Group_Duration_5MinTo10Min", 3)]
	[InlineData(600d, "duration:4", "Group_Duration_10MinTo30Min", 4)]
	[InlineData(1799.9d, "duration:4", "Group_Duration_10MinTo30Min", 4)]
	[InlineData(1800d, "duration:5", "Group_Duration_30MinTo1Hour", 5)]
	[InlineData(3599.9d, "duration:5", "Group_Duration_30MinTo1Hour", 5)]
	[InlineData(3600d, "duration:6", "Group_Duration_1HourTo2Hours", 6)]
	[InlineData(7199.9d, "duration:6", "Group_Duration_1HourTo2Hours", 6)]
	[InlineData(7200d, "duration:7", "Group_Duration_2HoursTo3Hours", 7)]
	[InlineData(10799.9d, "duration:7", "Group_Duration_2HoursTo3Hours", 7)]
	[InlineData(10800d, "duration:8", "Group_Duration_3HoursTo4Hours", 8)]
	[InlineData(14399.9d, "duration:8", "Group_Duration_3HoursTo4Hours", 8)]
	[InlineData(14400d, "duration:9", "Group_Duration_4HoursTo6Hours", 9)]
	[InlineData(21599.9d, "duration:9", "Group_Duration_4HoursTo6Hours", 9)]
	[InlineData(21600d, "duration:10", "Group_Duration_6HoursTo8Hours", 10)]
	[InlineData(28799.9d, "duration:10", "Group_Duration_6HoursTo8Hours", 10)]
	[InlineData(28800d, "duration:11", "Group_Duration_8HoursTo12Hours", 11)]
	[InlineData(43199.9d, "duration:11", "Group_Duration_8HoursTo12Hours", 11)]
	[InlineData(43200d, "duration:12", "Group_Duration_12HoursTo24Hours", 12)]
	[InlineData(86399.9d, "duration:12", "Group_Duration_12HoursTo24Hours", 12)]
	[InlineData(86400d, "duration:13", "Group_Duration_24HoursPlus", 13)]
	[InlineData(100000d, "duration:13", "Group_Duration_24HoursPlus", 13)]
	public void GetGroupDescriptor_Duration_ClassifiesThresholdsCorrectly(
		double? duration,
		string expectedId,
		string expectedName,
		int expectedRank) {
		var item = CreateMockItem(duration: duration);

		var result = GroupKeyHelper.GetGroupDescriptor(item, GroupKey.Duration, DateTime.Today, this._stringProvider);
		var sortKey = GroupKeyHelper.GetGroupSortKey(item, GroupKey.Duration, DateTime.Today);

		result.Id.ShouldBe(expectedId);
		result.DisplayName.ShouldBe(expectedName);
		sortKey.Number.ShouldBe(expectedRank);
		GroupKeyHelper.GetKeyIconGlyph(GroupKey.Duration).ShouldBe("\uE916");
	}

	/// <summary>
	/// 撮影日時の無いアイテムは「撮影日時なし」グループ（ランク 0）に、あるアイテムは撮影日時の年月グループに入ること。
	/// </summary>
	[Fact]
	public void GetGroupDescriptor_TakenTime_UsesTakenTimeAndNoneBucket() {
		var reference = new DateTime(2026, 12, 16);
		var missing = CreateMockItem(creationTime: new DateTime(2026, 12, 16));
		var taken = CreateMockItem(creationTime: new DateTime(2026, 12, 16), takenTime: new DateTime(2024, 5, 1));

		var missingDescriptor = GroupKeyHelper.GetGroupDescriptor(missing, GroupKey.TakenTime, reference, this._stringProvider);
		var takenDescriptor = GroupKeyHelper.GetGroupDescriptor(taken, GroupKey.TakenTime, reference, this._stringProvider);

		missingDescriptor.Id.ShouldBe("date:none");
		missingDescriptor.DisplayName.ShouldBe("Group_TakenTime_None");
		GroupKeyHelper.GetGroupSortKey(missing, GroupKey.TakenTime, reference).Number.ShouldBe(0);
		takenDescriptor.Id.ShouldBe("date:2024-05");
		GroupKeyHelper.GetGroupSortKey(taken, GroupKey.TakenTime, reference).Number.ShouldBe(202405);
		GroupKeyHelper.GetKeyIconGlyph(GroupKey.TakenTime).ShouldBe("\uE722");
	}

	[Fact]
	public void GetGroupDescriptor_Folder_IsCaseInsensitiveOnIdAndHandlesEmpty() {
		var item1 = CreateMockItem(filePath: @"C:\Photos\2026\a.jpg", directoryPath: @"C:\Photos\2026");
		var item2 = CreateMockItem(filePath: @"c:\photos\2026\b.jpg", directoryPath: @"c:\photos\2026");
		var emptyItem = CreateMockItem(filePath: "orphan.jpg", directoryPath: string.Empty);

		var d1 = GroupKeyHelper.GetGroupDescriptor(item1, GroupKey.Folder, DateTime.Today, this._stringProvider);
		var d2 = GroupKeyHelper.GetGroupDescriptor(item2, GroupKey.Folder, DateTime.Today, this._stringProvider);
		var dEmpty = GroupKeyHelper.GetGroupDescriptor(emptyItem, GroupKey.Folder, DateTime.Today, this._stringProvider);

		d1.Id.ShouldBe(d2.Id);
		d1.DisplayName.ShouldBe(@"C:\Photos\2026");
		dEmpty.Id.ShouldBe("folder:");
		dEmpty.DisplayName.ShouldBe("Group_Folder_Unknown");
	}

	[Fact]
	public void GetGroupDescriptor_Extension_HandlesCaseMultiDotNoExtensionAndFolderGroup() {
		var upper = CreateMockItem(filePath: @"C:\a\test.JPG", mediaType: MediaType.Image);
		var lower = CreateMockItem(filePath: @"C:\a\test2.jpg", mediaType: MediaType.Image);
		var multiDot = CreateMockItem(filePath: @"C:\a\archive.tar.gz", mediaType: MediaType.Archive);
		var noExt = CreateMockItem(filePath: @"C:\a\README", mediaType: MediaType.Unknown);
		var folderGroup = CreateMockItem(filePath: @"C:\a\folder.v1", mediaType: MediaType.FolderGroup);

		var rUpper = GroupKeyHelper.GetGroupDescriptor(upper, GroupKey.Extension, DateTime.Today, this._stringProvider);
		var rLower = GroupKeyHelper.GetGroupDescriptor(lower, GroupKey.Extension, DateTime.Today, this._stringProvider);
		var rMulti = GroupKeyHelper.GetGroupDescriptor(multiDot, GroupKey.Extension, DateTime.Today, this._stringProvider);
		var rNoExt = GroupKeyHelper.GetGroupDescriptor(noExt, GroupKey.Extension, DateTime.Today, this._stringProvider);
		var rFolder = GroupKeyHelper.GetGroupDescriptor(folderGroup, GroupKey.Extension, DateTime.Today, this._stringProvider);

		rUpper.Id.ShouldBe("ext:.jpg");
		rUpper.Id.ShouldBe(rLower.Id);
		rUpper.DisplayName.ShouldBe(".JPG");
		rMulti.Id.ShouldBe("ext:.gz");
		rNoExt.Id.ShouldBe("ext:");
		rNoExt.DisplayName.ShouldBe("Group_Extension_None");
		rFolder.Id.ShouldBe("ext:");
		rFolder.DisplayName.ShouldBe("Group_Extension_None");
	}

	[Fact]
	public void GetGroupDescriptor_Rate_ClassifiesUnratedAndStars() {
		var unrated = CreateMockItem(rate: 0);
		var rated = CreateMockItem(rate: 4);

		var dUnrated = GroupKeyHelper.GetGroupDescriptor(unrated, GroupKey.Rate, DateTime.Today, this._stringProvider);
		var dRated = GroupKeyHelper.GetGroupDescriptor(rated, GroupKey.Rate, DateTime.Today, this._stringProvider);

		dUnrated.Id.ShouldBe("rate:0");
		dUnrated.DisplayName.ShouldBe("Group_Rate_Unrated");
		dRated.Id.ShouldBe("rate:4");
		dRated.DisplayName.ShouldBe("Group_Rate_Stars:4");
	}

	[Fact]
	public void GetGroupDescriptor_Folder_SplitsFolderNameAndParent() {
		var item = CreateMockItem(filePath: @"C:\Users\admin\Pictures\2024\旅行\a.jpg", directoryPath: @"C:\Users\admin\Pictures\2024\旅行");

		var result = GroupKeyHelper.GetGroupDescriptor(item, GroupKey.Folder, DateTime.Today, this._stringProvider);

		result.DisplayName.ShouldBe(@"C:\Users\admin\Pictures\2024\旅行");
		result.ShortName.ShouldBe("旅行");
		result.Context.ShouldBe(@"C:\Users\admin\Pictures\2024");
	}

	[Theory]
	[InlineData(@"C:\photos", "photos", @"C:\")]
	[InlineData(@"C:\photos\", "photos", @"C:\")]
	[InlineData(@"D:\a\b", "b", @"D:\a")]
	[InlineData("/home/user/pics", "pics", "/home/user")]
	[InlineData("/pics", "pics", "/")]
	[InlineData(@"\\server\share\dir", "dir", @"\\server\share")]
	public void SplitFolderPath_ReturnsNameAndParent(string path, string expectedName, string expectedParent) {
		var (name, parent) = GroupKeyHelper.SplitFolderPath(path);

		name.ShouldBe(expectedName);
		parent.ShouldBe(expectedParent);
	}

	[Theory]
	[InlineData(@"C:\")]
	[InlineData("photos")]
	public void SplitFolderPath_WithoutParent_ReturnsPathAndNull(string path) {
		var (name, parent) = GroupKeyHelper.SplitFolderPath(path);

		name.ShouldBe(path);
		parent.ShouldBeNull();
	}

	private void AssertDateBucket(DateTime creationTime, DateTime referenceDate, string expectedId, string expectedDisplayName) {
		var item = CreateMockItem(creationTime: creationTime);
		var result = GroupKeyHelper.GetGroupDescriptor(item, GroupKey.CreationTime, referenceDate, this._stringProvider);
		result.Id.ShouldBe(expectedId);
		result.DisplayName.ShouldBe(expectedDisplayName);
	}

	private static IMediaItemModel CreateMockItem(
		string filePath = @"C:\media\file.jpg",
		string directoryPath = @"C:\media",
		MediaType mediaType = MediaType.Image,
		int rate = 0,
		long fileSize = 100,
		ComparableSize? resolution = null,
		double? duration = null,
		DateTime? creationTime = null,
		DateTime? takenTime = null) {
		var mock = new Mock<IMediaItemModel>();
		mock.SetupGet(x => x.FilePath).Returns(filePath);
		mock.SetupGet(x => x.DirectoryPath).Returns(directoryPath);
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		mock.SetupGet(x => x.Rate).Returns(rate);
		mock.SetupGet(x => x.FileSize).Returns(fileSize);
		mock.SetupGet(x => x.Resolution).Returns(resolution);
		mock.SetupGet(x => x.Duration).Returns(duration);
		mock.SetupGet(x => x.TakenTime).Returns(takenTime);
		mock.SetupGet(x => x.CreationTime).Returns(creationTime ?? new DateTime(2026, 1, 1));
		mock.SetupGet(x => x.ModifiedTime).Returns(creationTime ?? new DateTime(2026, 1, 1));
		mock.SetupGet(x => x.RegisteredTime).Returns(creationTime ?? new DateTime(2026, 1, 1));
		return mock.Object;
	}

	private sealed class FormatAwareStubStringProvider : IStringProvider {
		public string GetString(string key) {
			return key;
		}

		public string GetString(string key, params object?[] args) {
			return args.Length == 0 ? key : $"{key}:{string.Join(",", args)}";
		}

		public string GetPluralString(string baseKey, long count, params object?[] args) {
			var effectiveArgs = args is { Length: > 0 } ? args : [count];
			return $"{baseKey}:{string.Join(",", effectiveArgs)}";
		}
	}
}