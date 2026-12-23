using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Statistics;
using MediaDeck.ViewModels.Tools;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="StatisticsViewModel"/> の行の組み立てを検証します。
/// </summary>
public sealed class StatisticsViewModelTests {
	private static readonly LibraryStatistics Statistics = new(
		TotalCount: 10,
		TotalFileSize: 3072,
		MediaTypes: [new MediaTypeStatistics(MediaType.Image, 8, 2048), new MediaTypeStatistics(MediaType.Video, 2, 1024)],
		TakenYears: [new YearStatistics(2024, 6), new YearStatistics(2023, 3)],
		NoTakenTimeCount: 1,
		TopTags: [new TagUsageStatistics(7, "cat", 4)],
		UntaggedCount: 5,
		UnratedCount: 0,
		MissingCount: 2);

	/// <summary>
	/// 種類別の行は種類名・件数・容量を持ち、その種類で検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildMediaTypeRows_SearchByMediaType() {
		var rows = StatisticsViewModel.BuildMediaTypeRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["Group_MediaType_Image", "Group_MediaType_Video"]);
		rows[0].Ratio.ShouldBe(1);
		rows[1].Ratio.ShouldBe(0.25);
		rows[0].DetailText.ShouldNotBeEmpty();
		var condition = rows[1].SearchConditions.Single().ShouldBeOfType<PropertySearchCondition>();
		condition.PropertyName.ShouldBe("MediaType");
		condition.Value.ShouldBe("Video");
		condition.IsConfigured.ShouldBeTrue();
	}

	/// <summary>
	/// 撮影年の行はその年の範囲で検索し、撮影日時なしの行は検索しないことを検証します。
	/// </summary>
	[Fact]
	public void BuildYearRows_SearchByYearRange() {
		var rows = StatisticsViewModel.BuildYearRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["2024", "2023", "Statistics_NoTakenTime"]);
		var conditions = rows[0].SearchConditions.Cast<PropertySearchCondition>().ToArray();
		conditions.Select(x => (x.PropertyName, x.Operator, x.Value)).ShouldBe([
			("TakenTime", SearchTypeComparison.GreaterThanOrEqual, "2024-01-01"),
			("TakenTime", SearchTypeComparison.LessThan, "2025-01-01"),
		]);
		conditions.ShouldAllBe(x => x.WherePredicate != null);
		rows[2].CanSearch.ShouldBeFalse();
	}

	/// <summary>
	/// タグの行はそのタグで検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildTagRows_SearchByTag() {
		var tagCondition = new Mock<ISearchCondition>().Object;
		var requested = new List<int>();

		var rows = StatisticsViewModel.BuildTagRows(Statistics, id => {
			requested.Add(id);
			return tagCondition;
		});

		rows.Single().Label.ShouldBe("cat");
		rows.Single().SearchConditions.ShouldBe([tagCondition]);
		requested.ShouldBe([7]);
	}

	/// <summary>
	/// 整理状況の行がタグなし・評価なし・ファイルなしの条件で検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildCleanupRows_SearchByCleanupConditions() {
		var rows = StatisticsViewModel.BuildCleanupRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["Statistics_Untagged", "Statistics_Unrated", "Statistics_Missing"]);
		rows.Select(x => x.Ratio).ShouldBe([0.5, 0d, 0.2]);
		rows.SelectMany(x => x.SearchConditions).Cast<PropertySearchCondition>()
			.Select(x => (x.PropertyName, x.Operator, x.Value))
			.ShouldBe([
				("TagCount", SearchTypeComparison.Equal, "0"),
				("Rate", SearchTypeComparison.LessThan, "1"),
				("IsExists", SearchTypeComparison.Equal, "False"),
			]);
		rows.SelectMany(x => x.SearchConditions).ShouldAllBe(x => x.WherePredicate != null);
	}

	/// <summary>
	/// 評価なしの行の条件が、評価が -1（未評価の既定値）と 0 のアイテムに一致し、評価済みのアイテムには一致しないことを検証します（#376）。
	/// </summary>
	/// <param name="rate">評価</param>
	/// <param name="expected">一致するかどうか</param>
	[Theory]
	[InlineData(-1, true)]
	[InlineData(0, true)]
	[InlineData(1, false)]
	[InlineData(5, false)]
	public void BuildCleanupRows_UnratedConditionMatchesUnratedItemsOnly(int rate, bool expected) {
		var row = StatisticsViewModel.BuildCleanupRows(Statistics, new StubStringProvider()).Single(x => x.Label == "Statistics_Unrated");

		var predicate = row.SearchConditions.Single().WherePredicate.ShouldNotBeNull().Compile();

		predicate(TestMediaItems.Create(1, configure: x => x.Rate = rate)).ShouldBe(expected);
	}
}