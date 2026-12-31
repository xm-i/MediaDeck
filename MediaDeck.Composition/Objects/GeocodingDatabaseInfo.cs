namespace MediaDeck.Composition.Objects;

/// <summary>
/// 配布マニフェストに含まれる 1 パック分のオフライン逆ジオコーディング用データベース情報です。
/// </summary>
public sealed record GeocodingPackInfo {
	/// <summary>
	/// パック識別子（例: <c>world-standard</c>）。
	/// </summary>
	public required string Id {
		get;
		init;
	}

	/// <summary>
	/// 対象国コード（全世界の場合は <c>ALL</c>）。
	/// </summary>
	public required string Countries {
		get;
		init;
	}

	/// <summary>
	/// 対象行政区画の種別一覧（全種別の場合は <c>ALL</c>）。
	/// </summary>
	public required string Subtypes {
		get;
		init;
	}

	/// <summary>
	/// ポリゴン座標の量子化スケール。
	/// </summary>
	public required int CoordScale {
		get;
		init;
	}

	/// <summary>
	/// ポリゴン簡略化トレランスの倍率。
	/// </summary>
	public required double ToleranceScale {
		get;
		init;
	}

	/// <summary>
	/// ジオメトリ優先モード（例: <c>territorial</c>, <c>land</c>）。
	/// </summary>
	public required string GeometryMode {
		get;
		init;
	}

	/// <summary>
	/// 収録されている行政区画数。
	/// </summary>
	public required int DivisionsCount {
		get;
		init;
	}

	/// <summary>
	/// 収録されているポリゴン数。
	/// </summary>
	public required int PolygonsCount {
		get;
		init;
	}

	/// <summary>
	/// 圧縮形式（<c>zstd</c> または <c>none</c>）。
	/// </summary>
	public required string Compression {
		get;
		init;
	}

	/// <summary>
	/// 配布ファイル名（例: <c>geocoding-world-standard.db.zst</c>）。
	/// </summary>
	public required string FileName {
		get;
		init;
	}

	/// <summary>
	/// ダウンロードファイルのバイトサイズ。
	/// </summary>
	public required long DownloadBytes {
		get;
		init;
	}

	/// <summary>
	/// ダウンロードファイルの SHA-256 ハッシュ（小文字 16 進 64 文字）。
	/// </summary>
	public required string DownloadSha256 {
		get;
		init;
	}

	/// <summary>
	/// 展開後 SQLite ファイルのバイトサイズ。
	/// </summary>
	public required long UncompressedBytes {
		get;
		init;
	}

	/// <summary>
	/// 展開後 SQLite ファイルの SHA-256 ハッシュ（小文字 16 進 64 文字）。
	/// </summary>
	public required string UncompressedSha256 {
		get;
		init;
	}

	/// <summary>
	/// ダウンロード元 URL（HTTPS）。
	/// </summary>
	public required string Url {
		get;
		init;
	}
}

/// <summary>
/// 配布サーバーの <c>manifest.json</c> の内容を表します。
/// </summary>
public sealed record GeocodingManifest {
	/// <summary>
	/// スキーマバージョン（現在は <c>1</c>）。
	/// </summary>
	public required int SchemaVersion {
		get;
		init;
	}

	/// <summary>
	/// ジオメトリ形式（現在は <c>MDPG1</c>）。
	/// </summary>
	public required string GeometryFormat {
		get;
		init;
	}

	/// <summary>
	/// Overture Maps のリリース識別子。
	/// </summary>
	public required string OvertureRelease {
		get;
		init;
	}

	/// <summary>
	/// マニフェスト生成日時。
	/// </summary>
	public DateTimeOffset? GeneratedAt {
		get;
		init;
	}

	/// <summary>
	/// データのライセンス表記。
	/// </summary>
	public required string License {
		get;
		init;
	}

	/// <summary>
	/// 利用可能なパック一覧。
	/// </summary>
	public required IReadOnlyList<GeocodingPackInfo> Packs {
		get;
		init;
	}
}

/// <summary>
/// ローカルに配置されている <c>geocoding.db</c> のメタデータ情報です。
/// </summary>
public sealed record InstalledGeocodingDatabaseInfo {
	/// <summary>
	/// パック識別子。
	/// </summary>
	public required string PackId {
		get;
		init;
	}

	/// <summary>
	/// スキーマバージョン文字列。
	/// </summary>
	public required string SchemaVersion {
		get;
		init;
	}

	/// <summary>
	/// ジオメトリ形式文字列。
	/// </summary>
	public required string GeometryFormat {
		get;
		init;
	}

	/// <summary>
	/// Overture Maps のリリース識別子。
	/// </summary>
	public string? OvertureRelease {
		get;
		init;
	}

	/// <summary>
	/// DB 構築日時。
	/// </summary>
	public DateTimeOffset? BuiltAt {
		get;
		init;
	}

	/// <summary>
	/// 対象国コード。
	/// </summary>
	public string? Countries {
		get;
		init;
	}

	/// <summary>
	/// 対象行政区画の種別一覧。
	/// </summary>
	public string? Subtypes {
		get;
		init;
	}

	/// <summary>
	/// データのライセンス表記。
	/// </summary>
	public string? License {
		get;
		init;
	}

	/// <summary>
	/// 配置されている <c>geocoding.db</c> のファイルサイズ（バイト）。
	/// </summary>
	public required long FileSizeBytes {
		get;
		init;
	}

	/// <summary>
	/// 現在のアプリバージョンと互換性があるかどうか（<c>schema_version == "1"</c> かつ <c>geometry_format == "MDPG1"</c>）。
	/// </summary>
	public bool IsCompatible {
		get {
			return string.Equals(this.SchemaVersion, "1", StringComparison.Ordinal)
				&& string.Equals(this.GeometryFormat, "MDPG1", StringComparison.Ordinal);
		}
	}
}

/// <summary>
/// 地理データベースの取得・展開・配置の進行段階です。
/// </summary>
public enum GeocodingDatabaseTransferStage {
	/// <summary>
	/// 待機中。
	/// </summary>
	Idle,

	/// <summary>
	/// マニフェストを取得中。
	/// </summary>
	FetchingManifest,

	/// <summary>
	/// パックをダウンロード中。
	/// </summary>
	Downloading,

	/// <summary>
	/// ダウンロードしたファイルのサイズと SHA-256 を検証中。
	/// </summary>
	VerifyingDownload,

	/// <summary>
	/// パックを展開中。
	/// </summary>
	Decompressing,

	/// <summary>
	/// 展開後のデータベースを検証中。
	/// </summary>
	VerifyingDatabase,

	/// <summary>
	/// データベースを配置・差し替え中。
	/// </summary>
	Installing,

	/// <summary>
	/// 配置完了。
	/// </summary>
	Completed,

	/// <summary>
	/// キャンセル済み。
	/// </summary>
	Canceled,

	/// <summary>
	/// 失敗。
	/// </summary>
	Failed,
}

/// <summary>
/// 地理データベースの取得・展開・配置の進捗情報です。
/// </summary>
/// <param name="Stage">現在の段階。</param>
/// <param name="ProcessedBytes">処理済みバイト数。</param>
/// <param name="TotalBytes">合計バイト数（不明時は 0）。</param>
public sealed record GeocodingDatabaseProgress(
	GeocodingDatabaseTransferStage Stage,
	long ProcessedBytes = 0,
	long TotalBytes = 0) {
	/// <summary>
	/// 待機状態を表す進捗情報。
	/// </summary>
	public static GeocodingDatabaseProgress Idle {
		get;
	} = new(GeocodingDatabaseTransferStage.Idle);

	/// <summary>
	/// 0.0〜1.0 の範囲にクランプされた進捗率。
	/// </summary>
	public double ProgressRatio {
		get {
			return this.TotalBytes > 0
				? Math.Clamp((double)this.ProcessedBytes / this.TotalBytes, 0.0, 1.0)
				: 0.0;
		}
	}
}

/// <summary>
/// 地理データベースの取得・展開・配置に失敗した理由です。
/// </summary>
public enum GeocodingDatabaseFailureReason {
	/// <summary>
	/// 失敗していない。
	/// </summary>
	None,

	/// <summary>
	/// ネットワーク通信またはタイムアウトに失敗した。
	/// </summary>
	Network,

	/// <summary>
	/// マニフェストまたはパック指定が不正。
	/// </summary>
	InvalidManifest,

	/// <summary>
	/// ファイルサイズまたは SHA-256 ハッシュが一致しない。
	/// </summary>
	HashMismatch,

	/// <summary>
	/// 圧縮ファイルの展開に失敗した。
	/// </summary>
	DecompressionFailed,

	/// <summary>
	/// 展開後ファイルが有効な地理データベースではない。
	/// </summary>
	InvalidDatabase,

	/// <summary>
	/// ディスクの空き容量が足りない。
	/// </summary>
	DiskFull,

	/// <summary>
	/// 保存先または一時フォルダへのアクセスが拒否された。
	/// </summary>
	AccessDenied,

	/// <summary>
	/// その他の理由。
	/// </summary>
	Unknown,
}

/// <summary>
/// マニフェスト取得の結果です。
/// </summary>
/// <param name="IsSuccess">取得および検証に成功したかどうか。</param>
/// <param name="Manifest">取得したマニフェスト（成功時のみ）。</param>
/// <param name="FailureReason">失敗理由（失敗時のみ）。</param>
/// <param name="ErrorMessage">詳細エラーメッセージ（ログ・診断用）。</param>
public sealed record GeocodingManifestFetchResult(
	bool IsSuccess,
	GeocodingManifest? Manifest = null,
	GeocodingDatabaseFailureReason FailureReason = GeocodingDatabaseFailureReason.None,
	string? ErrorMessage = null);

/// <summary>
/// 地理データベースのダウンロードおよび配置処理の結果ステータスです。
/// </summary>
public enum GeocodingDatabaseInstallStatus {
	/// <summary>
	/// ダウンロード・検証・配置が完了した。
	/// </summary>
	Installed,

	/// <summary>
	/// キャンセルされた。
	/// </summary>
	Canceled,

	/// <summary>
	/// 別のダウンロードまたは削除処理が進行中のため開始しなかった。
	/// </summary>
	AlreadyInProgress,

	/// <summary>
	/// エラーにより失敗した。
	/// </summary>
	Failed,
}

/// <summary>
/// 地理データベースのダウンロードおよび配置処理の結果です。
/// </summary>
/// <param name="Status">処理結果ステータス。</param>
/// <param name="InstalledInfo">配置後のデータベース情報（成功時のみ）。</param>
/// <param name="FailureReason">失敗理由（失敗時のみ）。</param>
/// <param name="ErrorMessage">詳細エラーメッセージ（ログ・診断用）。</param>
public sealed record GeocodingDatabaseInstallResult(
	GeocodingDatabaseInstallStatus Status,
	InstalledGeocodingDatabaseInfo? InstalledInfo = null,
	GeocodingDatabaseFailureReason FailureReason = GeocodingDatabaseFailureReason.None,
	string? ErrorMessage = null);