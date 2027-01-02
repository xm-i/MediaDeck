namespace MediaDeck.Composition.Enum;

/// <summary>
/// 地図ビューで表示する地図タイルの種類。設定ファイルには番号で保存する。
/// </summary>
public enum MapStyle {
	/// <summary>
	/// OpenStreetMap を常に標準の明るい配色で表示する（既定）。
	/// </summary>
	OsmStandard = 0,

	/// <summary>
	/// OpenStreetMap を常にダーク調の配色で表示する。
	/// </summary>
	OsmDark = 1,

	/// <summary>
	/// OpenStreetMap を彩度を抑えた淡色（モノクロ調）で表示する。
	/// </summary>
	OsmMuted = 2,

	/// <summary>
	/// OpenStreetMap をアプリのテーマに合わせて表示する。ライト時は標準、ダーク時はダーク。
	/// </summary>
	Auto = 3,

	/// <summary>
	/// OpenTopoMap の地形図を表示する。
	/// </summary>
	OpenTopoMap = 4,

	/// <summary>
	/// 国土地理院の地理院タイル（標準地図）を表示する。
	/// </summary>
	GsiStandard = 5,

	/// <summary>
	/// 国土地理院の地理院タイル（淡色地図）を表示する。
	/// </summary>
	GsiPale = 6,

	/// <summary>
	/// 国土地理院の地理院タイル（航空写真）を表示する。
	/// </summary>
	GsiPhoto = 7,
}