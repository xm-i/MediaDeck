using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Maps;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MapTileStyleCatalog"/> の単体テスト。
/// </summary>
public sealed class MapTileStyleCatalogTests {
	/// <summary>
	/// <see cref="MapStyle.Auto"/> と定義外の数値が現在のテーマに応じて解決され、明示スタイルはテーマに左右されないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(MapStyle.Auto, false, MapStyle.OsmStandard)]
	[InlineData(MapStyle.Auto, true, MapStyle.OsmDark)]
	[InlineData((MapStyle)99, false, MapStyle.OsmStandard)]
	[InlineData((MapStyle)99, true, MapStyle.OsmStandard)]
	[InlineData((MapStyle)(-1), false, MapStyle.OsmStandard)]
	[InlineData((MapStyle)(-1), true, MapStyle.OsmStandard)]
	[InlineData(MapStyle.OsmStandard, true, MapStyle.OsmStandard)]
	[InlineData(MapStyle.OsmDark, false, MapStyle.OsmDark)]
	[InlineData(MapStyle.OsmMuted, true, MapStyle.OsmMuted)]
	[InlineData(MapStyle.OpenTopoMap, true, MapStyle.OpenTopoMap)]
	[InlineData(MapStyle.GsiStandard, true, MapStyle.GsiStandard)]
	[InlineData(MapStyle.GsiPale, true, MapStyle.GsiPale)]
	[InlineData(MapStyle.GsiPhoto, false, MapStyle.GsiPhoto)]
	public void ResolveEffectiveStyle_ResolvesThemeAndFallbacks(MapStyle configured, bool isDarkTheme, MapStyle expected) {
		MapTileStyleCatalog.ResolveEffectiveStyle(configured, isDarkTheme).ShouldBe(expected);
	}

	/// <summary>
	/// 全 8 種のスタイルに対して、キャッシュ識別名・URL テンプレート・最大ズーム・色調変換・背景色調が正しく返ることを検証します。
	/// </summary>
	[Fact]
	public void GetTileSpec_ReturnsExpectedSpecsForAllStyles() {
		var autoLight = MapTileStyleCatalog.GetTileSpec(MapStyle.Auto, isDarkTheme: false);
		autoLight.ShouldBe(new MapTileSpec(MapStyle.OsmStandard, "OpenStreetMap", MapTileStyleCatalog.OsmUriTemplate, 19, MapTileColorTransformMode.None, MapCanvasTone.Light));

		var autoDark = MapTileStyleCatalog.GetTileSpec(MapStyle.Auto, isDarkTheme: true);
		autoDark.ShouldBe(new MapTileSpec(MapStyle.OsmDark, "OpenStreetMap", MapTileStyleCatalog.OsmUriTemplate, 19, MapTileColorTransformMode.Dark, MapCanvasTone.Dark));

		var osmStandard = MapTileStyleCatalog.GetTileSpec(MapStyle.OsmStandard, isDarkTheme: true);
		osmStandard.ShouldBe(new MapTileSpec(MapStyle.OsmStandard, "OpenStreetMap", MapTileStyleCatalog.OsmUriTemplate, 19, MapTileColorTransformMode.None, MapCanvasTone.Light));

		var osmDark = MapTileStyleCatalog.GetTileSpec(MapStyle.OsmDark, isDarkTheme: false);
		osmDark.ShouldBe(new MapTileSpec(MapStyle.OsmDark, "OpenStreetMap", MapTileStyleCatalog.OsmUriTemplate, 19, MapTileColorTransformMode.Dark, MapCanvasTone.Dark));

		var osmMuted = MapTileStyleCatalog.GetTileSpec(MapStyle.OsmMuted, isDarkTheme: false);
		osmMuted.ShouldBe(new MapTileSpec(MapStyle.OsmMuted, "OpenStreetMap", MapTileStyleCatalog.OsmUriTemplate, 19, MapTileColorTransformMode.Muted, MapCanvasTone.Muted));

		var topo = MapTileStyleCatalog.GetTileSpec(MapStyle.OpenTopoMap, isDarkTheme: false);
		topo.ShouldBe(new MapTileSpec(MapStyle.OpenTopoMap, "OpenTopoMap", MapTileStyleCatalog.OpenTopoMapUriTemplate, 17, MapTileColorTransformMode.None, MapCanvasTone.Light));

		var gsiStd = MapTileStyleCatalog.GetTileSpec(MapStyle.GsiStandard, isDarkTheme: false);
		gsiStd.ShouldBe(new MapTileSpec(MapStyle.GsiStandard, "GsiStandard", MapTileStyleCatalog.GsiStandardUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Light));

		var gsiPale = MapTileStyleCatalog.GetTileSpec(MapStyle.GsiPale, isDarkTheme: false);
		gsiPale.ShouldBe(new MapTileSpec(MapStyle.GsiPale, "GsiPale", MapTileStyleCatalog.GsiPaleUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Light));

		var gsiPhoto = MapTileStyleCatalog.GetTileSpec(MapStyle.GsiPhoto, isDarkTheme: false);
		gsiPhoto.ShouldBe(new MapTileSpec(MapStyle.GsiPhoto, "GsiPhoto", MapTileStyleCatalog.GsiPhotoUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Dark));
	}

	/// <summary>
	/// ズームレベルに応じた出典表記の段階値が正しく返ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(2.0, 0)]
	[InlineData(8.99, 0)]
	[InlineData(9.0, 1)]
	[InlineData(13.99, 1)]
	[InlineData(14.0, 2)]
	[InlineData(19.0, 2)]
	public void GetZoomAttributionTier_ReturnsExpectedTier(double zoomLevel, int expectedTier) {
		MapTileStyleCatalog.GetZoomAttributionTier(zoomLevel).ShouldBe(expectedTier);
	}

	/// <summary>
	/// スタイルとズームレベルに応じた出典リンクが正しく返り、文字列プロバイダー未指定時はキー名がそのまま返ることを検証します。
	/// </summary>
	[Fact]
	public void GetAttributionLinks_ReturnsExpectedLinksByStyleAndZoom() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(MapTileStyleCatalog.GsiAttributionResourceKey)).Returns("GSI Attribution");

		var osm = MapTileStyleCatalog.GetAttributionLinks(MapStyle.OsmStandard, 12, stringProvider.Object);
		osm.Primary.ShouldBe(new MapAttributionLink("© OpenStreetMap contributors", MapTileStyleCatalog.OsmCopyrightUri));
		osm.Secondary.ShouldBeNull();

		var topo = MapTileStyleCatalog.GetAttributionLinks(MapStyle.OpenTopoMap, 12, stringProvider.Object);
		topo.Primary.ShouldBe(new MapAttributionLink("Map data: © OpenStreetMap contributors, SRTM", MapTileStyleCatalog.OsmCopyrightUri));
		topo.Secondary.ShouldBe(new MapAttributionLink("Map style: © OpenTopoMap (CC-BY-SA)", MapTileStyleCatalog.OpenTopoMapUri));

		var gsiStdLow = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiStandard, 8.9, stringProvider.Object);
		gsiStdLow.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiStdLow.Secondary.ShouldBe(new MapAttributionLink("Shoreline: VMAP0 (NIMA/USGS)", MapTileStyleCatalog.GsiTileListUri));

		var gsiStdHigh = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiStandard, 9.0, stringProvider.Object);
		gsiStdHigh.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiStdHigh.Secondary.ShouldBeNull();

		var gsiPaleLow = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiPale, 8.0, null);
		gsiPaleLow.Primary.ShouldBe(new MapAttributionLink(MapTileStyleCatalog.GsiAttributionResourceKey, MapTileStyleCatalog.GsiTileListUri));
		gsiPaleLow.Secondary.ShouldBe(new MapAttributionLink("Shoreline: VMAP0 (NIMA/USGS)", MapTileStyleCatalog.GsiTileListUri));

		var gsiPaleHigh = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiPale, 12.0, stringProvider.Object);
		gsiPaleHigh.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiPaleHigh.Secondary.ShouldBeNull();

		var gsiPhotoLow = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiPhoto, 8.5, stringProvider.Object);
		gsiPhotoLow.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiPhotoLow.Secondary.ShouldBe(new MapAttributionLink("NASA LP DAAC / USGS", MapTileStyleCatalog.NasaLpDaacUri));

		var gsiPhotoMid = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiPhoto, 12.0, stringProvider.Object);
		gsiPhotoMid.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiPhotoMid.Secondary.ShouldBe(new MapAttributionLink("Landsat8 (GSI, TSIC, GEO Grid/AIST), GEBCO", MapTileStyleCatalog.GsiTileListUri));

		var gsiPhotoHigh = MapTileStyleCatalog.GetAttributionLinks(MapStyle.GsiPhoto, 14.0, stringProvider.Object);
		gsiPhotoHigh.Primary.ShouldBe(new MapAttributionLink("GSI Attribution", MapTileStyleCatalog.GsiTileListUri));
		gsiPhotoHigh.Secondary.ShouldBeNull();
	}
}