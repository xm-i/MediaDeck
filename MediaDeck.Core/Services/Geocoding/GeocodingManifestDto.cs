using System.Text.Json.Serialization;

namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// 配布マニフェスト（<c>manifest.json</c>）の JSON DTO です。
/// </summary>
internal sealed record GeocodingManifestDto {
	/// <summary>
	/// スキーマバージョン。
	/// </summary>
	[JsonPropertyName("schemaVersion")]
	public int SchemaVersion {
		get;
		init;
	}

	/// <summary>
	/// ジオメトリ形式。
	/// </summary>
	[JsonPropertyName("geometryFormat")]
	public string? GeometryFormat {
		get;
		init;
	}

	/// <summary>
	/// Overture Maps のリリース識別子。
	/// </summary>
	[JsonPropertyName("overtureRelease")]
	public string? OvertureRelease {
		get;
		init;
	}

	/// <summary>
	/// マニフェスト生成日時文字列（ISO 8601）。
	/// </summary>
	[JsonPropertyName("generatedAt")]
	public string? GeneratedAt {
		get;
		init;
	}

	/// <summary>
	/// ライセンス表記。
	/// </summary>
	[JsonPropertyName("license")]
	public string? License {
		get;
		init;
	}

	/// <summary>
	/// 収録されているパック一覧。
	/// </summary>
	[JsonPropertyName("packs")]
	public List<GeocodingPackDto>? Packs {
		get;
		init;
	}
}

/// <summary>
/// 配布マニフェスト内の 1 パック分の JSON DTO です。
/// </summary>
internal sealed record GeocodingPackDto {
	/// <summary>
	/// パック識別子。
	/// </summary>
	[JsonPropertyName("id")]
	public string? Id {
		get;
		init;
	}

	/// <summary>
	/// 対象国コード。
	/// </summary>
	[JsonPropertyName("countries")]
	public string? Countries {
		get;
		init;
	}

	/// <summary>
	/// 対象行政区画種別一覧。
	/// </summary>
	[JsonPropertyName("subtypes")]
	public string? Subtypes {
		get;
		init;
	}

	/// <summary>
	/// ポリゴン座標の量子化スケール。
	/// </summary>
	[JsonPropertyName("coordScale")]
	public int? CoordScale {
		get;
		init;
	}

	/// <summary>
	/// ポリゴン簡略化トレランスの倍率。
	/// </summary>
	[JsonPropertyName("toleranceScale")]
	public double? ToleranceScale {
		get;
		init;
	}

	/// <summary>
	/// ジオメトリ優先モード。
	/// </summary>
	[JsonPropertyName("geometryMode")]
	public string? GeometryMode {
		get;
		init;
	}

	/// <summary>
	/// 行政区画数。
	/// </summary>
	[JsonPropertyName("divisionsCount")]
	public int DivisionsCount {
		get;
		init;
	}

	/// <summary>
	/// ポリゴン数。
	/// </summary>
	[JsonPropertyName("polygonsCount")]
	public int PolygonsCount {
		get;
		init;
	}

	/// <summary>
	/// 圧縮形式。
	/// </summary>
	[JsonPropertyName("compression")]
	public string? Compression {
		get;
		init;
	}

	/// <summary>
	/// 配布ファイル名。
	/// </summary>
	[JsonPropertyName("fileName")]
	public string? FileName {
		get;
		init;
	}

	/// <summary>
	/// ダウンロードファイルのバイトサイズ。
	/// </summary>
	[JsonPropertyName("downloadBytes")]
	public long DownloadBytes {
		get;
		init;
	}

	/// <summary>
	/// ダウンロードファイルの SHA-256 ハッシュ。
	/// </summary>
	[JsonPropertyName("downloadSha256")]
	public string? DownloadSha256 {
		get;
		init;
	}

	/// <summary>
	/// 展開後 SQLite ファイルのバイトサイズ。
	/// </summary>
	[JsonPropertyName("uncompressedBytes")]
	public long UncompressedBytes {
		get;
		init;
	}

	/// <summary>
	/// 展開後 SQLite ファイルの SHA-256 ハッシュ。
	/// </summary>
	[JsonPropertyName("uncompressedSha256")]
	public string? UncompressedSha256 {
		get;
		init;
	}

	/// <summary>
	/// ダウンロード URL。
	/// </summary>
	[JsonPropertyName("url")]
	public string? Url {
		get;
		init;
	}
}

/// <summary>
/// <see cref="GeocodingManifestDto"/> 用の JSON シリアライズコンテキストです。
/// </summary>
[JsonSerializable(typeof(GeocodingManifestDto))]
internal sealed partial class GeocodingManifestJsonSerializerContext : JsonSerializerContext {
}