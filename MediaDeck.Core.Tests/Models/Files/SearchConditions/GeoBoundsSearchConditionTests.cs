using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="GeoBoundsSearchCondition"/> のテスト。
/// </summary>
public class GeoBoundsSearchConditionTests {
	/// <summary>
	/// 経度を -180〜180 に正規化できることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, 0)]
	[InlineData(180, 180)]
	[InlineData(-180, -180)]
	[InlineData(190, -170)]
	[InlineData(-190, 170)]
	[InlineData(540, -180)]
	[InlineData(370, 10)]
	public void NormalizeLongitude_ReturnsValueInRange(double longitude, double expected) {
		GeoBoundsSearchCondition.NormalizeLongitude(longitude).ShouldBe(expected, 1e-9);
	}

	/// <summary>
	/// 表示範囲の中の位置情報だけが一致することを検証します。
	/// </summary>
	[Fact]
	public void WherePredicate_MatchesItemsInsideBounds() {
		var condition = new GeoBoundsSearchCondition { North = 36, South = 35, West = 139, East = 140 };
		var predicate = condition.WherePredicate!.Compile();

		predicate(CreateItem(35.5, 139.5)).ShouldBeTrue();
		predicate(CreateItem(36, 140)).ShouldBeTrue();
		predicate(CreateItem(34.9, 139.5)).ShouldBeFalse();
		predicate(CreateItem(35.5, 140.1)).ShouldBeFalse();
		predicate(CreateItem(null, null)).ShouldBeFalse();
	}

	/// <summary>
	/// 日付変更線をまたぐ範囲（西端が東端より大きい、または東端が 180 を超える）を扱えることを検証します。
	/// </summary>
	[Theory]
	[InlineData(170, -170)]
	[InlineData(170, 190)]
	[InlineData(-190, -170)]
	public void WherePredicate_HandlesDateLine(double west, double east) {
		var condition = new GeoBoundsSearchCondition { North = 10, South = -10, West = west, East = east };
		var predicate = condition.WherePredicate!.Compile();

		predicate(CreateItem(0, 175)).ShouldBeTrue();
		predicate(CreateItem(0, -175)).ShouldBeTrue();
		predicate(CreateItem(0, 180)).ShouldBeTrue();
		predicate(CreateItem(0, 0)).ShouldBeFalse();
		predicate(CreateItem(0, 160)).ShouldBeFalse();
		predicate(CreateItem(0, -160)).ShouldBeFalse();
	}

	/// <summary>
	/// 範囲の幅が 360 度以上の場合は経度で絞り込まないことを検証します。
	/// </summary>
	[Fact]
	public void WherePredicate_IgnoresLongitudeWhenWholeWorldVisible() {
		var condition = new GeoBoundsSearchCondition { North = 80, South = -80, West = -300, East = 300 };
		var predicate = condition.WherePredicate!.Compile();

		predicate(CreateItem(0, 0)).ShouldBeTrue();
		predicate(CreateItem(0, 179)).ShouldBeTrue();
		predicate(CreateItem(85, 0)).ShouldBeFalse();
	}

	/// <summary>
	/// 除外の条件に切り替えても範囲の値を引き継ぐことを検証します。
	/// </summary>
	[Fact]
	public void WithExcluded_KeepsBounds() {
		var condition = new GeoBoundsSearchCondition { North = 1, South = 2, West = 3, East = 4 };

		var excluded = (GeoBoundsSearchCondition)condition.WithExcluded(true);

		excluded.IsExcluded.ShouldBeTrue();
		excluded.North.ShouldBe(1);
		excluded.South.ShouldBe(2);
		excluded.West.ShouldBe(3);
		excluded.East.ShouldBe(4);
		excluded.DisplayText.ShouldStartWith("NOT ");
	}

	/// <summary>
	/// 表示用の文言が「地図の範囲」の種類になることを検証します。
	/// </summary>
	[Fact]
	public void DisplayHelper_FormatsAsGeoBounds() {
		var condition = new GeoBoundsSearchCondition { North = 36, South = 35, West = 139, East = 140 };

		var display = SearchConditionDisplayHelper.Format(condition, new StubStringProvider());

		display.Kind.ShouldBe(SearchConditionKind.GeoBounds);
		display.Value.ShouldBe("35.5, 139.5");
	}

	private static MediaItem CreateItem(double? latitude, double? longitude) {
		return new MediaItem {
			FilePath = "a.jpg",
			DirectoryPath = "dir",
			Description = "",
			MediaType = MediaType.Image,
			IsUnderFolderGroup = false,
			Latitude = latitude,
			Longitude = longitude
		};
	}
}