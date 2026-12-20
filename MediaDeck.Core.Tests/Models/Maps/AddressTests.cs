using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Maps;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

public class AddressTests {
	[Fact]
	public void Constructor_EmptyPositions_HasNoChildren() {
		var address = new Address([]);
		address.Children.ShouldBeEmpty();
		address.Count.ShouldBe(0);
	}

	[Fact]
	public void Properties_CanBeSetAndRead() {
		var address = new Address([]) {
			Name = "Tokyo",
			Type = "city",
			IsYet = false,
			IsFailure = false
		};
		address.Name.ShouldBe("Tokyo");
		address.Type.ShouldBe("city");
		address.IsYet.ShouldBeFalse();
		address.IsFailure.ShouldBeFalse();
	}

	[Fact]
	public void Parent_DefaultIsNull() {
		var address = new Address([]);
		address.Parent.ShouldBeNull();
	}

	[Fact]
	public void Parent_CanBeSet() {
		var parent = new Address([]) { Name = "Japan" };
		var child = new Address([]) { Parent = parent, Name = "Tokyo" };
		child.Parent.ShouldBe(parent);
	}

	/// <summary>
	/// 住所が未取得・取得不可の座標は、名前のない要素にまとめ（表示名は表示する側で言語に合わせて決める）、
	/// その下の座標の名前は表示言語にかかわらず小数点を「.」にすることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_GroupsPositionsWithoutAddress_IntoUnnamedNodes() {
		using var _ = new TestCultureScope("de-DE");
		Position[] positions = [
			CreatePosition(35.5, 139.25, isAcquired: false),
			CreatePosition(-12.125, 45.75, isAcquired: true),
		];

		var root = new Address(positions);

		root.Children.Length.ShouldBe(2);
		var notAcquired = root.Children.Single(x => x.IsYet);
		notAcquired.Name.ShouldBeNull();
		notAcquired.IsFailure.ShouldBeFalse();
		notAcquired.Children.Single().Name.ShouldBe("35.5, 139.25");

		var unavailable = root.Children.Single(x => x.IsFailure);
		unavailable.Name.ShouldBeNull();
		unavailable.Children.Single().Name.ShouldBe("-12.125, 45.75");
		unavailable.Children.Single().Children.ShouldBeEmpty();
	}

	/// <summary>
	/// 住所のない座標のデータを作ります。
	/// </summary>
	/// <param name="latitude">緯度</param>
	/// <param name="longitude">経度</param>
	/// <param name="isAcquired">住所の取得を試みたかどうか</param>
	/// <returns>座標のデータ</returns>
	private static Position CreatePosition(double latitude, double longitude, bool isAcquired) {
		return new Position { Latitude = latitude, Longitude = longitude, IsAcquired = isAcquired, Addresses = [], NameDetails = [], MediaItems = [] };
	}
}