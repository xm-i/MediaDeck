using System.Globalization;
using MediaDeck.Common.Objects;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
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
	/// 1 件の場合は、値のある項目をそのまま並べ、末尾に使用回数を加えることを検証します。
	/// </summary>
	[Fact]
	public void Build_SingleFile_KeepsValuesAndAppendsUsageCount() {
		var file = CreateFile(usageCount: 12);
		file.SetupGet(x => x.Properties).Returns([new TitleValuePair<string>("Size", "1 MB"), new TitleValuePair<string>("Resolution", "")]);

		var result = this._sut.Build([file.Object]);

		result.Select(x => (x.Title, x.Text)).ShouldBe([("Size", "1 MB"), ("Details_Property_UsageCount", "12")]);
		result.Select(x => x.Description).ShouldBe([null, "Details_Property_UsageCount_ToolTip"]);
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
		ComparableSize? resolution = null) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.FileSize).Returns(fileSize);
		file.SetupGet(x => x.UsageCount).Returns(usageCount);
		file.SetupGet(x => x.CreationTime).Returns(creationTime ?? BaseTime);
		file.SetupGet(x => x.TakenTime).Returns(takenTime);
		file.SetupGet(x => x.LensModel).Returns(lens);
		file.SetupGet(x => x.Resolution).Returns(resolution);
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