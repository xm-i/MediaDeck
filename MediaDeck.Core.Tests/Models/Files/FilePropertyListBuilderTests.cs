using System.Globalization;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FilePropertyListBuilder"/> の単体テスト。
/// </summary>
public sealed class FilePropertyListBuilderTests : IDisposable {
	private static readonly DateTime BaseTime = new(2026, 11, 2, 9, 12, 30);
	private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
	private readonly CultureInfo _originalUICulture = CultureInfo.CurrentUICulture;
	private readonly FilePropertyListBuilder _sut = new(new KeyAndArgsStringProvider());

	/// <summary>
	/// 書式が実行環境の地域設定に左右されないよう、カルチャを固定します。
	/// </summary>
	public FilePropertyListBuilderTests() {
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
	}

	/// <summary>
	/// カルチャを元に戻します。
	/// </summary>
	public void Dispose() {
		CultureInfo.CurrentCulture = this._originalCulture;
		CultureInfo.CurrentUICulture = this._originalUICulture;
	}

	/// <summary>
	/// 選択がない場合は空の一覧になることを検証します。
	/// </summary>
	[Fact]
	public void Build_NoFiles_ReturnsEmpty() {
		this._sut.Build([]).ShouldBeEmpty();
	}

	/// <summary>
	/// 1 件の場合は、値のある項目だけを決まった順にそのまま並べることを検証します。
	/// </summary>
	[Fact]
	public void Build_SingleFile_KeepsRecordedValues() {
		var file = CreateFile(fileSize: 1024, usageCount: 12, takenTime: BaseTime, lens: "Lens A", resolution: new ComparableSize(200, 100));
		file.SetupGet(x => x.CameraModel).Returns("Camera A");

		var result = this._sut.Build([file.Object]);

		result.Select(x => (x.Id, x.Title, x.Text)).ShouldBe([
			(DisplayItemIds.TakenTime, "Details_Property_TakenTime", "11/02/2026 09:12:30"),
			(DisplayItemIds.Camera, "Details_Property_Camera", "Camera A"),
			(DisplayItemIds.Lens, "Details_Property_Lens", "Lens A"),
			(DisplayItemIds.CreationTime, "Details_Property_CreationTime", "11/02/2026 09:12:30"),
			(DisplayItemIds.ModifiedTime, "Details_Property_ModifiedTime", "01/01/0001 00:00:00"),
			(DisplayItemIds.LastAccessTime, "Details_Property_LastAccessTime", "01/01/0001 00:00:00"),
			(DisplayItemIds.RegisteredTime, "Details_Property_RegisteredTime", "01/01/0001 00:00:00"),
			(DisplayItemIds.FileSize, "Details_Property_FileSize", "1.00 KB"),
			(DisplayItemIds.Resolution, "Details_Property_Resolution", "200×100"),
			(DisplayItemIds.UsageCount, "Details_Property_UsageCount", "12"),
		]);
		result.Where(x => x.Description is not null).Select(x => x.Description).ShouldBe(["Details_Property_UsageCount_ToolTip"]);
	}

	/// <summary>
	/// 動画は再生時間、PDF はページ数、アーカイブはファイル数を、秒より細かい値を省いて表示することを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Video, 83.9, null, DisplayItemIds.Duration, "SearchProperty_Duration", "1:23")]
	[InlineData(MediaType.Pdf, null, 1234, DisplayItemIds.FileCount, "Metadata_Key_PageCount", "1,234")]
	[InlineData(MediaType.Archive, null, 5, DisplayItemIds.FileCount, "Details_Property_ArchiveFileCount", "5")]
	public void Build_SingleFile_AddsDurationOrFileCount(MediaType mediaType, double? duration, int? fileCount, string id, string title, string text) {
		var result = this.Build(CreateFile(mediaType: mediaType, duration: duration, fileCount: fileCount));

		result.Where(x => x.Id is DisplayItemIds.Duration or DisplayItemIds.FileCount)
			.Select(x => (x.Id, x.Title, x.Text))
			.ShouldBe([(id, title, text)]);
	}

	/// <summary>
	/// 複数選択時は、再生時間とページ数・ファイル数を、値のあるファイルだけで合計と範囲にまとめることを検証します。
	/// </summary>
	[Fact]
	public void Build_MultipleFiles_SummarizesDurationAndFileCount() {
		var result = this.Build(
			CreateFile(mediaType: MediaType.Image),
			CreateFile(mediaType: MediaType.Video, duration: 60),
			CreateFile(mediaType: MediaType.Video, duration: 90),
			CreateFile(mediaType: MediaType.Pdf, fileCount: 10),
			CreateFile(mediaType: MediaType.Pdf, fileCount: 30),
			CreateFile(mediaType: MediaType.Archive, fileCount: 7));

		var duration = result.Single(x => x.Id == DisplayItemIds.Duration);
		duration.Text.ShouldBe("Details_Summary_TotalFormat(2:30)");
		duration.SubText.ShouldBe("Details_Summary_RangeFormat(1:00|1:30)");
		result.Where(x => x.Id == DisplayItemIds.FileCount).Select(x => (x.Title, x.Text, x.SubText)).ShouldBe([
			("Metadata_Key_PageCount", "Details_Summary_TotalFormat(40)", "Details_Summary_RangeFormat(10|30)"),
			("Details_Property_ArchiveFileCount", "Details_Summary_TotalFormat(7)", null),
		]);
	}

	/// <summary>
	/// ファイルサイズは合計と範囲、使用回数は合計と平均になることを検証します。
	/// </summary>
	[Fact]
	public void Build_MultipleFiles_SummarizesSizeAndUsageCount() {
		var result = this.Build(CreateFile(fileSize: 1024, usageCount: 1), CreateFile(fileSize: 3072, usageCount: 4));

		var size = Find(result, "FileSize");
		size.Text.ShouldBe("Details_Summary_TotalFormat(4.00 KB)");
		size.SubText.ShouldBe("Details_Summary_RangeFormat(1.00 KB|3.00 KB)");
		var usage = Find(result, "UsageCount");
		usage.Text.ShouldBe("Details_Summary_UsageTotalFormat(5)");
		usage.SubText.ShouldBe("Details_Summary_UsageAverageFormat(2.5)");
	}

	/// <summary>
	/// サイズがすべて同じ場合は、合計だけを表示して範囲を省くことを検証します。
	/// </summary>
	[Fact]
	public void Build_SameFileSize_OmitsRange() {
		var size = Find(this.Build(CreateFile(fileSize: 1024), CreateFile(fileSize: 1024)), "FileSize");

		size.Text.ShouldBe("Details_Summary_TotalFormat(2.00 KB)");
		size.SubText.ShouldBeNull();
	}

	/// <summary>
	/// 日時が最も古いものから最も新しいものまでの範囲になり、同じ日なら日付を繰り返さないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, "11/02/2026 09:12:30")]
	[InlineData(10, "11/02/2026 09:12")]
	[InlineData(3600, "Details_Summary_RangeFormat(11/02/2026 09:12|10:12)")]
	[InlineData(86400, "Details_Summary_RangeFormat(11/02/2026 09:12|11/03/2026 09:12)")]
	public void Build_MultipleFiles_SummarizesDates(int secondsLater, string expected) {
		// 並び順に関係なく範囲を求めることも確かめるため、新しいほうを先に置く
		var result = this.Build(CreateFile(creationTime: BaseTime.AddSeconds(secondsLater)), CreateFile(creationTime: BaseTime));

		var property = Find(result, "CreationTime");
		property.Text.ShouldBe(expected);
		property.SubText.ShouldBeNull();
	}

	/// <summary>
	/// 一部のファイルだけに撮影日時がある場合は、記録のない件数を添えることを検証します。
	/// </summary>
	[Fact]
	public void Build_PartiallyMissingDate_ShowsNotRecordedCount() {
		var result = this.Build(CreateFile(takenTime: BaseTime), CreateFile(), CreateFile());

		Find(result, "TakenTime").SubText.ShouldBe("Details_Summary_NotRecordedCountFormat(2)");
	}

	/// <summary>
	/// どのファイルにも記録がない項目は表示しないことを検証します。
	/// </summary>
	[Fact]
	public void Build_NothingRecorded_OmitsProperty() {
		var titles = this.Build(CreateFile(), CreateFile()).Select(x => x.Title).ToArray();

		titles.ShouldNotContain("Details_Property_TakenTime");
		titles.ShouldNotContain("Details_Property_Lens");
		titles.ShouldNotContain("Details_Property_Camera");
		titles.ShouldNotContain("Details_Property_Resolution");
		titles.ShouldNotContain("SearchProperty_Duration");
		titles.ShouldNotContain("Details_Property_ArchiveFileCount");
	}

	/// <summary>
	/// 全ファイルが同じ値なら値だけを表示することを検証します。
	/// </summary>
	[Fact]
	public void Build_SameValue_ShowsValueOnly() {
		var lens = Find(this.Build(CreateFile(lens: "A"), CreateFile(lens: "A")), "Lens");

		lens.Text.ShouldBe("A");
		lens.Breakdown.ShouldBeEmpty();
	}

	/// <summary>
	/// 一部のファイルにしか記録がない場合は、値が 1 種類でも全件共通のように見せないことを検証します。
	/// </summary>
	[Fact]
	public void Build_PartiallyMissingValue_ShowsNotRecordedRow() {
		var lens = Find(this.Build(CreateFile(), CreateFile(lens: "A"), CreateFile(lens: "")), "Lens");

		lens.Text.ShouldBeNull();
		Rows(lens).ShouldBe([("A", "Common_ItemCountFormat(1)"), ("Details_Summary_NotRecorded", "Common_ItemCountFormat(2)")]);
	}

	/// <summary>
	/// 解像度を件数の多い順に並べ、面積が同じでも縦横が違えば分けることを検証します。
	/// </summary>
	[Fact]
	public void Build_Resolutions_AreOrderedByCount() {
		var result = this.Build(
			CreateFile(resolution: new ComparableSize(200, 100)),
			CreateFile(resolution: new ComparableSize(100, 200)),
			CreateFile(resolution: new ComparableSize(100, 200)));

		Rows(Find(result, "Resolution")).ShouldBe([("100×200", "Common_ItemCountFormat(2)"), ("200×100", "Common_ItemCountFormat(1)")]);
	}

	/// <summary>
	/// 種類が多い場合だけ、4 種類目以降をまとめることを検証します。
	/// </summary>
	[Theory]
	[InlineData(4, new[] { "L0", "L1", "L2", "L3" })]
	[InlineData(5, new[] { "L0", "L1", "L2", "Details_Summary_OtherKindsFormat(2)" })]
	public void Build_ManyKinds_CollapsesRest(int kinds, string[] expected) {
		var files = Enumerable.Range(0, kinds).Select(i => CreateFile(lens: $"L{i}")).ToArray();

		Rows(Find(this.Build(files), "Lens")).Select(x => x.Label).ShouldBe(expected);
	}

	/// <summary>
	/// 単一選択時の全項目から、期待される検索条件を生成できることを検証します。
	/// </summary>
	[Fact]
	public void Build_SingleFile_PopulatesSearchConditionsForAllItems() {
		var file = CreateFile(fileSize: 2048, usageCount: 7, takenTime: BaseTime, lens: "Lens A", resolution: new ComparableSize(640, 480));
		file.SetupGet(x => x.CameraMake).Returns("Canon");
		file.SetupGet(x => x.CameraModel).Returns("EOS R6");
		var video = CreateFile(mediaType: MediaType.Video, duration: 83.9);
		var pdf = CreateFile(mediaType: MediaType.Pdf, fileCount: 15);

		var properties = this.Build(file);
		properties.ShouldAllBe(x => x.CanSearch);

		var taken = properties.Single(x => x.Id == DisplayItemIds.TakenTime)
			.CreateSearchConditions!(DetailDateSearchPrecision.Month);
		taken.Count.ShouldBe(2);

		var camera = properties.Single(x => x.Id == DisplayItemIds.Camera)
			.CreateSearchConditions!(DetailDateSearchPrecision.Day)
			.ShouldHaveSingleItem()
			.ShouldBeOfType<PropertySearchCondition>();
		(camera.PropertyName, camera.Value).ShouldBe(("CameraModel", "EOS R6"));

		var resolution = properties.Single(x => x.Id == DisplayItemIds.Resolution)
			.CreateSearchConditions!(DetailDateSearchPrecision.Day);
		resolution.OfType<PropertySearchCondition>().Select(x => (x.PropertyName, x.Value)).ShouldBe([("Width", "640"), ("Height", "480")]);

		var duration = this.Build(video).Single(x => x.Id == DisplayItemIds.Duration);
		duration.CanSearch.ShouldBeTrue();
		duration.CreateSearchConditions!(DetailDateSearchPrecision.Day)
			.ShouldHaveSingleItem()
			.ShouldBeOfType<PropertySearchCondition>()
			.Value.ShouldBe("1:23");

		var fileCount = this.Build(pdf).Single(x => x.Id == DisplayItemIds.FileCount);
		fileCount.CanSearch.ShouldBeTrue();
		fileCount.CreateSearchConditions!(DetailDateSearchPrecision.Day).Count.ShouldBe(2);
	}

	/// <summary>
	/// 複数選択時に、合計系と範囲のある日時は検索不可になり、同一日時・同一カメラ/レンズ/解像度と内訳の値行だけ検索できることを検証します。
	/// </summary>
	[Fact]
	public void Build_MultipleFiles_PopulatesSearchConditionsOnlyWhereUnambiguous() {
		var files = Enumerable.Range(0, 5)
			.Select(i => CreateFile(
				fileSize: 1024,
				usageCount: i + 1,
				creationTime: BaseTime,
				takenTime: i == 0 ? BaseTime : null,
				lens: $"L{i}",
				resolution: new ComparableSize(100, 100),
				mediaType: MediaType.Video,
				duration: 60))
			.ToArray();

		var properties = this.Build(files);

		// 合計系と欠損・範囲のある日時は本体から検索不可
		properties.Single(x => x.Id == DisplayItemIds.FileSize).CanSearch.ShouldBeFalse();
		properties.Single(x => x.Id == DisplayItemIds.UsageCount).CanSearch.ShouldBeFalse();
		properties.Single(x => x.Id == DisplayItemIds.Duration).CanSearch.ShouldBeFalse();
		properties.Single(x => x.Id == DisplayItemIds.TakenTime).CanSearch.ShouldBeFalse();

		// 全件同一日時と全件同一解像度は本体から検索可
		properties.Single(x => x.Id == DisplayItemIds.CreationTime).CanSearch.ShouldBeTrue();
		properties.Single(x => x.Id == DisplayItemIds.Resolution).CanSearch.ShouldBeTrue();

		// 内訳行は値行のみ検索可、「ほか N 種類」行は検索不可
		var lensBreakdown = Find(properties, "Lens").Breakdown;
		lensBreakdown.Take(3).ShouldAllBe(x => x.CanSearch && x.IsValue);
		lensBreakdown[^1].CanSearch.ShouldBeFalse();
		lensBreakdown[^1].IsValue.ShouldBeFalse();

		// 記録なし行も検索不可
		var partialMissing = this.Build(CreateFile(lens: "A"), CreateFile());
		var partialBreakdown = Find(partialMissing, "Lens").Breakdown;
		partialBreakdown[0].CanSearch.ShouldBeTrue();
		partialBreakdown[1].CanSearch.ShouldBeFalse();
		partialBreakdown.Select(x => x.IsValue).ShouldBe([true, false]);
	}

	/// <summary>
	/// 複数選択のカメラで同じ機種名に統合される場合は機種名で検索でき、機種有無が混在する場合は検索不可になることを検証します。
	/// </summary>
	[Fact]
	public void Build_MultipleFiles_CameraSearchHandlesNormalizationAndAmbiguity() {
		var nikonWithMake = CreateFile();
		nikonWithMake.SetupGet(x => x.CameraMake).Returns("NIKON CORPORATION");
		nikonWithMake.SetupGet(x => x.CameraModel).Returns("NIKON D50");
		var nikonModelOnly = CreateFile();
		nikonModelOnly.SetupGet(x => x.CameraModel).Returns("NIKON D50");

		var sameModel = Find(this.Build(nikonWithMake, nikonModelOnly), "Camera");
		sameModel.CanSearch.ShouldBeTrue();
		sameModel.CreateSearchConditions!(DetailDateSearchPrecision.Day)
			.ShouldHaveSingleItem()
			.ShouldBeOfType<PropertySearchCondition>()
			.PropertyName.ShouldBe("CameraModel");

		// 機種名ありとメーカー名のみが同じ表示名になった場合は検索不可
		var makeOnly = CreateFile();
		makeOnly.SetupGet(x => x.CameraMake).Returns("NIKON D50");
		var ambiguous = Find(this.Build(nikonModelOnly, makeOnly), "Camera");
		ambiguous.CanSearch.ShouldBeFalse();
	}

	private FileProperty[] Build(params Mock<IMediaItemModel>[] files) {
		return this._sut.Build([.. files.Select(x => x.Object)]);
	}

	private static FileProperty Find(FileProperty[] properties, string name) {
		return properties.Single(x => x.Title == $"Details_Property_{name}");
	}

	private static (string Label, string CountText)[] Rows(FileProperty property) {
		return [.. property.Breakdown.Select(x => (x.Label, x.CountText))];
	}

	private static Mock<IMediaItemModel> CreateFile(
		long fileSize = 0,
		int usageCount = 0,
		DateTime? creationTime = null,
		DateTime? takenTime = null,
		string? lens = null,
		ComparableSize? resolution = null,
		MediaType mediaType = MediaType.Image,
		double? duration = null,
		int? fileCount = null) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.FileSize).Returns(fileSize);
		file.SetupGet(x => x.UsageCount).Returns(usageCount);
		file.SetupGet(x => x.CreationTime).Returns(creationTime ?? BaseTime);
		file.SetupGet(x => x.TakenTime).Returns(takenTime);
		file.SetupGet(x => x.LensModel).Returns(lens);
		file.SetupGet(x => x.Resolution).Returns(resolution);
		file.SetupGet(x => x.MediaType).Returns(mediaType);
		file.SetupGet(x => x.Duration).Returns(duration);
		file.SetupGet(x => x.FileCount).Returns(fileCount);
		return file;
	}

	/// <summary>
	/// 使ったキーと引数を確かめられるよう、「キー(引数|引数)」を返すスタブ。
	/// </summary>
	private sealed class KeyAndArgsStringProvider : IStringProvider {
		/// <inheritdoc />
		public string GetString(string key) {
			return key;
		}

		/// <inheritdoc />
		public string GetString(string key, params object?[] args) {
			return $"{key}({string.Join('|', args)})";
		}

		/// <inheritdoc />
		public string GetPluralString(string baseKey, long count, params object?[] args) {
			return this.GetString(baseKey, args);
		}
	}
}