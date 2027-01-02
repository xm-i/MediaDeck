using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 地図タイル画像に適用する色調変換の種類。
/// </summary>
public enum MapTileColorTransformMode {
	/// <summary>
	/// 変換せず、元のタイル画像をそのまま表示する。
	/// </summary>
	None = 0,

	/// <summary>
	/// ダークテーマに調和した暗色トーンへ変換する。
	/// </summary>
	Dark = 1,

	/// <summary>
	/// 彩度を抑えた淡色（モノクロ調）へ変換する。
	/// </summary>
	Muted = 2,
}

/// <summary>
/// タイル読み込み前に地図コントロールの背景へ敷く色調の種類。
/// </summary>
public enum MapCanvasTone {
	/// <summary>
	/// 明るい地図向けの背景色。
	/// </summary>
	Light = 0,

	/// <summary>
	/// 暗い地図および航空写真向けの背景色。
	/// </summary>
	Dark = 1,

	/// <summary>
	/// 淡色（モノクロ調）地図向けの背景色。
	/// </summary>
	Muted = 2,
}

/// <summary>
/// 地図左下に表示する出典・著作権リンクの情報。
/// </summary>
/// <param name="Text">表示テキスト。</param>
/// <param name="NavigateUri">遷移先 URL。</param>
public readonly record struct MapAttributionLink(string Text, string NavigateUri);

/// <summary>
/// 地図タイルの表示仕様。
/// </summary>
/// <param name="EffectiveStyle">テーマ解決後の実効スタイル。</param>
/// <param name="SourceName">タイルキャッシュの分離に使う識別名。</param>
/// <param name="UriTemplate">タイル画像の URL テンプレート。</param>
/// <param name="MaxZoomLevel">タイルサーバーの最大ズームレベル。</param>
/// <param name="ColorTransform">適用する色調変換。</param>
/// <param name="CanvasTone">地図背景の色調。</param>
public readonly record struct MapTileSpec(
	MapStyle EffectiveStyle,
	string SourceName,
	string UriTemplate,
	int MaxZoomLevel,
	MapTileColorTransformMode ColorTransform,
	MapCanvasTone CanvasTone);

/// <summary>
/// <see cref="MapStyle"/> ごとのタイル URL・キャッシュ区分・最大ズーム・色調・出典表記を解決するカタログ。
/// </summary>
public static class MapTileStyleCatalog {
	/// <summary>
	/// OpenStreetMap 標準タイルの URL テンプレート。
	/// </summary>
	public const string OsmUriTemplate = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

	/// <summary>
	/// OpenTopoMap 地形図タイルの URL テンプレート。
	/// </summary>
	public const string OpenTopoMapUriTemplate = "https://{s}.tile.opentopomap.org/{z}/{x}/{y}.png";

	/// <summary>
	/// 国土地理院 標準地図タイルの URL テンプレート。
	/// </summary>
	public const string GsiStandardUriTemplate = "https://cyberjapandata.gsi.go.jp/xyz/std/{z}/{x}/{y}.png";

	/// <summary>
	/// 国土地理院 淡色地図タイルの URL テンプレート。
	/// </summary>
	public const string GsiPaleUriTemplate = "https://cyberjapandata.gsi.go.jp/xyz/pale/{z}/{x}/{y}.png";

	/// <summary>
	/// 国土地理院 全国最新写真（シームレス）タイルの URL テンプレート。
	/// </summary>
	public const string GsiPhotoUriTemplate = "https://cyberjapandata.gsi.go.jp/xyz/seamlessphoto/{z}/{x}/{y}.jpg";

	/// <summary>
	/// OpenStreetMap の著作権表示ページ URL。
	/// </summary>
	public const string OsmCopyrightUri = "https://www.openstreetmap.org/copyright";

	/// <summary>
	/// OpenTopoMap の公式サイト URL。
	/// </summary>
	public const string OpenTopoMapUri = "https://opentopomap.org";

	/// <summary>
	/// 国土地理院 地理院タイル一覧ページ URL。
	/// </summary>
	public const string GsiTileListUri = "https://maps.gsi.go.jp/development/ichiran.html";

	/// <summary>
	/// NASA LP DAAC の公式サイト URL。
	/// </summary>
	public const string NasaLpDaacUri = "https://lpdaac.usgs.gov";

	/// <summary>
	/// 地理院タイルの出典表記に使うリソースキー。
	/// </summary>
	public const string GsiAttributionResourceKey = "MapViewer_Attribution_Gsi";

	/// <summary>
	/// 設定値と現在のテーマから実効 <see cref="MapStyle"/> を解決します。
	/// </summary>
	/// <param name="configuredStyle">設定された地図スタイル。</param>
	/// <param name="isDarkTheme">アプリがダークテーマ（非ハイコントラスト）の場合は <see langword="true"/>。</param>
	/// <returns>実効地図スタイル。</returns>
	public static MapStyle ResolveEffectiveStyle(MapStyle configuredStyle, bool isDarkTheme) {
		return configuredStyle switch {
			MapStyle.Auto => isDarkTheme ? MapStyle.OsmDark : MapStyle.OsmStandard,
			MapStyle.OsmDark => MapStyle.OsmDark,
			MapStyle.OsmMuted => MapStyle.OsmMuted,
			MapStyle.OpenTopoMap => MapStyle.OpenTopoMap,
			MapStyle.GsiStandard => MapStyle.GsiStandard,
			MapStyle.GsiPale => MapStyle.GsiPale,
			MapStyle.GsiPhoto => MapStyle.GsiPhoto,
			_ => MapStyle.OsmStandard,
		};
	}

	/// <summary>
	/// 設定値と現在のテーマに対応するタイル仕様を取得します。
	/// </summary>
	/// <param name="configuredStyle">設定された地図スタイル。</param>
	/// <param name="isDarkTheme">アプリがダークテーマ（非ハイコントラスト）の場合は <see langword="true"/>。</param>
	/// <returns>タイル仕様。</returns>
	public static MapTileSpec GetTileSpec(MapStyle configuredStyle, bool isDarkTheme) {
		var effective = ResolveEffectiveStyle(configuredStyle, isDarkTheme);
		return effective switch {
			MapStyle.OsmStandard => new MapTileSpec(effective, "OpenStreetMap", OsmUriTemplate, 19, MapTileColorTransformMode.None, MapCanvasTone.Light),
			MapStyle.OsmDark => new MapTileSpec(effective, "OpenStreetMap", OsmUriTemplate, 19, MapTileColorTransformMode.Dark, MapCanvasTone.Dark),
			MapStyle.OsmMuted => new MapTileSpec(effective, "OpenStreetMap", OsmUriTemplate, 19, MapTileColorTransformMode.Muted, MapCanvasTone.Muted),
			MapStyle.OpenTopoMap => new MapTileSpec(effective, "OpenTopoMap", OpenTopoMapUriTemplate, 17, MapTileColorTransformMode.None, MapCanvasTone.Light),
			MapStyle.GsiStandard => new MapTileSpec(effective, "GsiStandard", GsiStandardUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Light),
			MapStyle.GsiPale => new MapTileSpec(effective, "GsiPale", GsiPaleUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Light),
			MapStyle.GsiPhoto => new MapTileSpec(effective, "GsiPhoto", GsiPhotoUriTemplate, 18, MapTileColorTransformMode.None, MapCanvasTone.Dark),
			_ => new MapTileSpec(MapStyle.OsmStandard, "OpenStreetMap", OsmUriTemplate, 19, MapTileColorTransformMode.None, MapCanvasTone.Light),
		};
	}

	/// <summary>
	/// 出典表記の切り替えに使うズーム帯の段階値を返します。
	/// </summary>
	/// <param name="zoomLevel">現在のズームレベル。</param>
	/// <returns>9 未満は 0、14 未満は 1、14 以上は 2。</returns>
	public static int GetZoomAttributionTier(double zoomLevel) {
		if (zoomLevel < 9.0) {
			return 0;
		}
		if (zoomLevel < 14.0) {
			return 1;
		}
		return 2;
	}

	/// <summary>
	/// 実効スタイルとズームレベルに応じた出典・著作権リンクを取得します。
	/// </summary>
	/// <param name="effectiveStyle">実効地図スタイル。</param>
	/// <param name="zoomLevel">現在のズームレベル。</param>
	/// <param name="stringProvider">文字列プロバイダー（省略時はキー名をそのまま返す）。</param>
	/// <returns>主リンクと、必要な場合の副リンク。</returns>
	public static (MapAttributionLink Primary, MapAttributionLink? Secondary) GetAttributionLinks(
		MapStyle effectiveStyle,
		double zoomLevel,
		IStringProvider? stringProvider = null) {
		if (effectiveStyle == MapStyle.OpenTopoMap) {
			return (
				new MapAttributionLink("Map data: © OpenStreetMap contributors, SRTM", OsmCopyrightUri),
				new MapAttributionLink("Map style: © OpenTopoMap (CC-BY-SA)", OpenTopoMapUri));
		}

		if (effectiveStyle is MapStyle.GsiStandard or MapStyle.GsiPale) {
			var gsiText = stringProvider?.GetString(GsiAttributionResourceKey) ?? GsiAttributionResourceKey;
			var secondary = zoomLevel < 9.0
				? new MapAttributionLink("Shoreline: VMAP0 (NIMA/USGS)", GsiTileListUri)
				: (MapAttributionLink?)null;
			return (new MapAttributionLink(gsiText, GsiTileListUri), secondary);
		}

		if (effectiveStyle == MapStyle.GsiPhoto) {
			var gsiText = stringProvider?.GetString(GsiAttributionResourceKey) ?? GsiAttributionResourceKey;
			MapAttributionLink? secondary = zoomLevel < 9.0
				? new MapAttributionLink("NASA LP DAAC / USGS", NasaLpDaacUri)
				: zoomLevel < 14.0
					? new MapAttributionLink("Landsat8 (GSI, TSIC, GEO Grid/AIST), GEBCO", GsiTileListUri)
					: null;
			return (new MapAttributionLink(gsiText, GsiTileListUri), secondary);
		}

		return (new MapAttributionLink("© OpenStreetMap contributors", OsmCopyrightUri), null);
	}
}