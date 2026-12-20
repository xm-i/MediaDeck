using MediaDeck.Composition.Interfaces.Primitives;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="GpsLocationExtensions"/> の単体テスト。
/// </summary>
public sealed class GpsLocationExtensionsTests {
	/// <summary>
	/// 座標の表示は地域設定にかかわらず小数点を「.」、区切りを「, 」にすることを検証します。
	/// </summary>
	/// <param name="culture">地域設定</param>
	[Theory]
	[InlineData("en-US")]
	[InlineData("de-DE")]
	[InlineData("ru-RU")]
	public void ToCoordinateText_UsesInvariantFormat(string culture) {
		using var _ = new TestCultureScope(culture);
		var location = Mock.Of<IGpsLocation>(x => x.Latitude == 35.6812362 && x.Longitude == -139.7671248);

		location.ToCoordinateText().ShouldBe("35.681236, -139.767125");
	}
}