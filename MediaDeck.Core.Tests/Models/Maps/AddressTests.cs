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
	/// 住所要素が <see cref="PositionAddress.SequenceNumber"/> 昇順（0 が最上位）で階層化され、
	/// 除外種別（postcode / country_code）がスキップされることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_OrdersAddressesAscendingBySequenceNumber() {
		var position = new Position {
			Latitude = 35.68,
			Longitude = 139.76,
			IsAcquired = true,
			Addresses = [
				new PositionAddress { SequenceNumber = 2, Type = "locality", Name = "千代田区" },
				new PositionAddress { SequenceNumber = 0, Type = "country", Name = "日本" },
				new PositionAddress { SequenceNumber = 3, Type = "postcode", Name = "100-0005" },
				new PositionAddress { SequenceNumber = 1, Type = "region", Name = "東京都" },
			],
			MediaItems = []
		};

		var root = new Address([position]);

		var country = root.Children.ShouldHaveSingleItem();
		country.Type.ShouldBe("country");
		country.Name.ShouldBe("日本");

		var region = country.Children.ShouldHaveSingleItem();
		region.Type.ShouldBe("region");
		region.Name.ShouldBe("東京都");
		region.Parent.ShouldBe(country);

		var locality = region.Children.ShouldHaveSingleItem();
		locality.Type.ShouldBe("locality");
		locality.Name.ShouldBe("千代田区");
		locality.Parent.ShouldBe(region);
		locality.Children.ShouldBeEmpty();
	}

	/// <summary>
	/// 同一座標に同じ <see cref="PositionAddress.Type"/> が複数階層あっても欠落せずツリー構築されることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_AllowsDuplicateAddressTypesInHierarchy() {
		var position = new Position {
			Latitude = 40.758,
			Longitude = -73.9855,
			IsAcquired = true,
			Addresses = [
				new PositionAddress { SequenceNumber = 0, Type = "country", Name = "United States" },
				new PositionAddress { SequenceNumber = 1, Type = "locality", Name = "Manhattan" },
				new PositionAddress { SequenceNumber = 2, Type = "locality", Name = "New York" },
			],
			MediaItems = []
		};

		var root = new Address([position]);

		var country = root.Children.ShouldHaveSingleItem();
		country.Type.ShouldBe("country");
		country.Name.ShouldBe("United States");

		var firstLocality = country.Children.ShouldHaveSingleItem();
		firstLocality.Type.ShouldBe("locality");
		firstLocality.Name.ShouldBe("Manhattan");
		firstLocality.Parent.ShouldBe(country);

		var secondLocality = firstLocality.Children.ShouldHaveSingleItem();
		secondLocality.Type.ShouldBe("locality");
		secondLocality.Name.ShouldBe("New York");
		secondLocality.Parent.ShouldBe(firstLocality);
		secondLocality.Children.ShouldBeEmpty();
	}

	/// <summary>
	/// 住所のない座標のデータを作ります。
	/// </summary>
	/// <param name="latitude">緯度</param>
	/// <param name="longitude">経度</param>
	/// <param name="isAcquired">住所の取得を試みたかどうか</param>
	/// <returns>座標のデータ</returns>
	private static Position CreatePosition(double latitude, double longitude, bool isAcquired) {
		return new Position { Latitude = latitude, Longitude = longitude, IsAcquired = isAcquired, Addresses = [], MediaItems = [] };
	}
}