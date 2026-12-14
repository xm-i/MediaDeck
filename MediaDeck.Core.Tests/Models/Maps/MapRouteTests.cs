using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Core.Models.Maps;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MapRoute"/> のテスト。
/// </summary>
public class MapRouteTests {
	/// <summary>
	/// 撮影日時の順（無い場合は作成日時）に並べ、位置情報の無いものを除くことを検証します。
	/// </summary>
	[Fact]
	public void Order_SortsByTakenTimeThenCreationTime() {
		var withoutTaken = CreateModel("b.jpg", null, new DateTime(2024, 1, 2), true);
		var taken = CreateModel("a.jpg", new DateTime(2024, 1, 3), new DateTime(2020, 1, 1), true);
		var earliest = CreateModel("c.jpg", new DateTime(2024, 1, 1), new DateTime(2025, 1, 1), true);
		var noLocation = CreateModel("d.jpg", new DateTime(2023, 1, 1), new DateTime(2023, 1, 1), false);

		var result = MapRoute.Order([withoutTaken, taken, earliest, noLocation]);

		result.ToArray().ShouldBe(new[] { earliest, withoutTaken, taken });
	}

	/// <summary>
	/// 日時が同じ場合はファイルパスの順に並べることを検証します。
	/// </summary>
	[Fact]
	public void Order_UsesFilePathForTies() {
		var time = new DateTime(2024, 5, 5);
		var second = CreateModel("b.jpg", time, time, true);
		var first = CreateModel("A.jpg", time, time, true);

		MapRoute.Order([second, first]).ToArray().ShouldBe(new[] { first, second });
	}

	private static IMediaItemModel CreateModel(string filePath, DateTime? takenTime, DateTime creationTime, bool hasLocation) {
		var model = new Mock<IMediaItemModel>();
		model.Setup(x => x.FilePath).Returns(filePath);
		model.Setup(x => x.TakenTime).Returns(takenTime);
		model.Setup(x => x.CreationTime).Returns(creationTime);
		model.Setup(x => x.Location).Returns(hasLocation ? new Mock<ILocation>().Object : null);
		return model.Object;
	}
}