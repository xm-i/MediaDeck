using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// ローカルの地理データベース（<c>geocoding.db</c>）を使ってオフライン逆ジオコーディングを実行するサービスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IReverseGeocodingService))]
public sealed class ReverseGeocodingService : ServiceBase, IReverseGeocodingService {
	private const string ExpectedSchemaVersion = "1";
	private const string ExpectedGeometryFormat = "MDPG1";
	private const int DefaultCoordScale = 100_000;
	private const double DivisionCoordScale = 100_000.0;
	private const double DefaultFallbackRadiusDeg = 0.05;

	private readonly IAppPathProvider _appPathProvider;
	private readonly ILogger<ReverseGeocodingService> _logger;
	private readonly Lock _gate = new();
	private OpenedDatabase? _opened;
	private int _suspendDepth;

	/// <summary>
	/// <see cref="ReverseGeocodingService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public ReverseGeocodingService(
		IAppPathProvider appPathProvider,
		ILogger<ReverseGeocodingService> logger) {
		this._appPathProvider = appPathProvider;
		this._logger = logger;
	}

	/// <inheritdoc />
	public async Task<ReverseGeocodingResult?> ReverseGeocodeAsync(
		double latitude,
		double longitude,
		string? languageTag = null,
		CancellationToken cancellationToken = default) {
		if (!double.IsFinite(latitude) || latitude is < -90.0 or > 90.0 || !double.IsFinite(longitude)) {
			return null;
		}

		var normalizedLon = GeoBoundsSearchCondition.NormalizeLongitude(longitude);
		return await Task
			.Run(() => this.ReverseGeocodeCore(latitude, normalizedLon, languageTag, cancellationToken), cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public void ReleaseDatabaseConnection() {
		OpenedDatabase? toDispose;
		lock (this._gate) {
			toDispose = this._opened;
			this._opened = null;
		}
		toDispose?.Dispose();
	}

	/// <inheritdoc />
	public IDisposable SuspendDatabaseAccess() {
		OpenedDatabase? toDispose;
		lock (this._gate) {
			this._suspendDepth++;
			toDispose = this._opened;
			this._opened = null;
		}
		toDispose?.Dispose();
		return new DatabaseAccessSuspension(this);
	}

	/// <summary>
	/// アクセス抑止を 1 段階解除します。
	/// </summary>
	private void ResumeDatabaseAccess() {
		lock (this._gate) {
			if (this._suspendDepth > 0) {
				this._suspendDepth--;
			}
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.ReleaseDatabaseConnection();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 読み取り専用接続を排他制御しつつ逆ジオコーディングを実行します。
	/// </summary>
	private ReverseGeocodingResult? ReverseGeocodeCore(
		double latitude,
		double longitude,
		string? languageTag,
		CancellationToken cancellationToken) {
		lock (this._gate) {
			cancellationToken.ThrowIfCancellationRequested();
			if (this._suspendDepth > 0) {
				return null;
			}
			var db = this.EnsureOpenedDatabase();
			if (db is null) {
				return null;
			}

			try {
				var hitDivisions = this.FindContainingDivisions(db, latitude, longitude, cancellationToken);
				var isFallback = false;
				List<DivisionRow> hierarchy;

				if (hitDivisions.Count > 0) {
					hierarchy = this.BuildHierarchy(db.Connection, hitDivisions);
				} else {
					var nearest = this.FindNearestDivision(db, latitude, longitude, DefaultFallbackRadiusDeg);
					if (nearest is null) {
						return new ReverseGeocodingResult(null, [], false);
					}
					isFallback = true;
					hierarchy = this.BuildHierarchy(db.Connection, new Dictionary<long, DivisionRow> { [nearest.Id] = nearest });
				}

				hierarchy = FilterRedundantJapaneseCounty(hierarchy);
				var lang = GeocodingLanguageResolver.ResolveLanguage(languageTag);
				var addresses = new List<ReverseGeocodingAddress>(hierarchy.Count);
				foreach (var division in hierarchy) {
					cancellationToken.ThrowIfCancellationRequested();
					var name = ResolveLocalizedName(db.Connection, division, lang);
					if (!string.IsNullOrWhiteSpace(name)) {
						addresses.Add(new ReverseGeocodingAddress(division.Subtype, name));
					}
				}

				var displayName = GeocodingLanguageResolver.FormatDisplayName(addresses, lang);
				return new ReverseGeocodingResult(displayName, addresses, isFallback);
			} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
				throw;
			} catch (Exception ex) when (ex is SqliteException or IOException or InvalidDataException or UnauthorizedAccessException) {
				this._logger.LogWarning(ex, "地理データベースの検索に失敗したため逆ジオコーディングをスキップします: {Path}", db.FilePath);
				this.CloseOpenedDatabaseLocked();
				return null;
			}
		}
	}

	/// <summary>
	/// 現在の <c>geocoding.db</c> に対応する読み取り専用接続を返します。
	/// ファイルが未存在・破損・非対応スキーマの場合は <see langword="null"/> を返します。
	/// </summary>
	private OpenedDatabase? EnsureOpenedDatabase() {
		var dbPath = this._appPathProvider.GeocodingDatabaseFilePath;
		if (string.IsNullOrWhiteSpace(dbPath) || !File.Exists(dbPath)) {
			this.CloseOpenedDatabaseLocked();
			return null;
		}

		FileInfo fileInfo;
		try {
			fileInfo = new FileInfo(dbPath);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "地理データベースの情報を取得できませんでした: {Path}", dbPath);
			this.CloseOpenedDatabaseLocked();
			return null;
		}

		if (this._opened is { } existing
			&& string.Equals(existing.FilePath, fileInfo.FullName, StringComparison.OrdinalIgnoreCase)
			&& existing.LastWriteTimeUtc == fileInfo.LastWriteTimeUtc
			&& existing.FileLength == fileInfo.Length) {
			return existing;
		}

		this.CloseOpenedDatabaseLocked();

		try {
			var opened = OpenReadOnlyDatabase(fileInfo);
			this._opened = opened;
			return opened;
		} catch (Exception ex) when (ex is SqliteException or IOException or InvalidDataException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "地理データベースを開けませんでした: {Path}", fileInfo.FullName);
			return null;
		}
	}

	/// <summary>
	/// 指定ファイルの地理データベースを読み取り専用・非プールで開き、スキーマと形式を検証します。
	/// </summary>
	private static OpenedDatabase OpenReadOnlyDatabase(FileInfo fileInfo) {
		var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
			DataSource = fileInfo.FullName,
			Mode = SqliteOpenMode.ReadOnly,
			Pooling = false,
		}.ConnectionString);
		try {
			connection.Open();

			var meta = ReadMeta(connection);
			if (!meta.TryGetValue("schema_version", out var schemaVersion)
				|| !string.Equals(schemaVersion, ExpectedSchemaVersion, StringComparison.Ordinal)) {
				throw new InvalidDataException($"未対応の schema_version です: {schemaVersion ?? "(null)"}");
			}
			if (!meta.TryGetValue("geometry_format", out var geometryFormat)
				|| !string.Equals(geometryFormat, ExpectedGeometryFormat, StringComparison.Ordinal)) {
				throw new InvalidDataException($"未対応の geometry_format です: {geometryFormat ?? "(null)"}");
			}

			var coordScale = DefaultCoordScale;
			if (meta.TryGetValue("coord_scale", out var rawScale)) {
				if (!int.TryParse(rawScale, NumberStyles.Integer, CultureInfo.InvariantCulture, out coordScale) || coordScale <= 0) {
					throw new InvalidDataException($"不正な coord_scale です: {rawScale}");
				}
			}

			var hasPointsTable = TableExists(connection, "division_points_rtree");
			return new OpenedDatabase(connection, fileInfo.FullName, fileInfo.LastWriteTimeUtc, fileInfo.Length, coordScale, hasPointsTable);
		} catch {
			connection.Dispose();
			throw;
		}
	}

	/// <summary>
	/// <c>_gate</c> 保持中に現在の接続を閉じます。
	/// </summary>
	private void CloseOpenedDatabaseLocked() {
		var toDispose = this._opened;
		this._opened = null;
		toDispose?.Dispose();
	}

	/// <summary>
	/// R-Tree で候補を絞り込み、<c>MDPG1</c> 点包含判定に合格した行政区画一覧を返します。
	/// </summary>
	private Dictionary<long, DivisionRow> FindContainingDivisions(
		OpenedDatabase db,
		double latitude,
		double longitude,
		CancellationToken cancellationToken) {
		var hits = new Dictionary<long, DivisionRow>();
		using var cmd = db.Connection.CreateCommand();
		cmd.CommandText = """
			SELECT p.division_id, p.geom,
			       d.id, d.parent_id, s.name, d.subtype_rank,
			       d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
			FROM polygons_rtree r
			JOIN polygons p ON p.id = r.id
			JOIN divisions d ON d.id = p.division_id
			JOIN subtypes s ON s.rank = d.subtype_rank
			WHERE r.min_lon <= @lon AND r.max_lon >= @lon
			  AND r.min_lat <= @lat AND r.max_lat >= @lat
			ORDER BY p.id ASC
			""";
		cmd.Parameters.AddWithValue("@lon", longitude);
		cmd.Parameters.AddWithValue("@lat", latitude);

		using var reader = cmd.ExecuteReader();
		while (reader.Read()) {
			cancellationToken.ThrowIfCancellationRequested();
			var divisionId = reader.GetInt64(0);
			if (hits.ContainsKey(divisionId)) {
				continue;
			}
			var geomBlob = reader.GetFieldValue<byte[]>(1);
			if (Mdpg1Polygon.ContainsPoint(geomBlob, longitude, latitude, db.CoordScale)) {
				hits[divisionId] = ReadDivisionRow(reader, offset: 2);
			}
		}

		return hits;
	}

	/// <summary>
	/// ポリゴン外だった場合に、指定半径内の代表点から最も近い行政区画を探します。
	/// </summary>
	private DivisionRow? FindNearestDivision(OpenedDatabase db, double latitude, double longitude, double radiusDeg) {
		var minLon = longitude - radiusDeg;
		var maxLon = longitude + radiusDeg;
		var minLat = latitude - radiusDeg;
		var maxLat = latitude + radiusDeg;

		var candidates = new Dictionary<long, DivisionRow>();
		this.CollectNearestCandidates(db.Connection, isPointsTable: false, minLon, maxLon, minLat, maxLat, candidates);
		if (db.HasPointsTable) {
			this.CollectNearestCandidates(db.Connection, isPointsTable: true, minLon, maxLon, minLat, maxLat, candidates);
		}

		DivisionRow? best = null;
		var bestDistance = double.PositiveInfinity;
		var bestRank = -1;
		foreach (var candidate in candidates.Values) {
			if (candidate.Lat is not { } candLat || candidate.Lon is not { } candLon) {
				continue;
			}
			var distance = HaversineKm(latitude, longitude, candLat, candLon);
			if (distance < bestDistance || (Math.Abs(distance - bestDistance) < 1e-9 && candidate.SubtypeRank > bestRank)) {
				bestDistance = distance;
				best = candidate;
				bestRank = candidate.SubtypeRank;
			}
		}

		return best;
	}

	/// <summary>
	/// 近傍フォールバック候補を指定の R-Tree テーブルから収集します。
	/// </summary>
	private void CollectNearestCandidates(
		SqliteConnection connection,
		bool isPointsTable,
		double minLon,
		double maxLon,
		double minLat,
		double maxLat,
		Dictionary<long, DivisionRow> candidates) {
		using var cmd = connection.CreateCommand();
		cmd.CommandText = isPointsTable
			? """
				SELECT DISTINCT d.id, d.parent_id, s.name, d.subtype_rank,
				                d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
				FROM division_points_rtree r
				JOIN division_points pt ON pt.id = r.id
				JOIN divisions d ON d.id = pt.division_id
				JOIN subtypes s ON s.rank = d.subtype_rank
				WHERE r.min_lon <= @maxLon AND r.max_lon >= @minLon
				  AND r.min_lat <= @maxLat AND r.max_lat >= @minLat
				"""
			: """
				SELECT DISTINCT d.id, d.parent_id, s.name, d.subtype_rank,
				                d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
				FROM polygons_rtree r
				JOIN polygons p ON p.id = r.id
				JOIN divisions d ON d.id = p.division_id
				JOIN subtypes s ON s.rank = d.subtype_rank
				WHERE r.min_lon <= @maxLon AND r.max_lon >= @minLon
				  AND r.min_lat <= @maxLat AND r.max_lat >= @minLat
				""";
		cmd.Parameters.AddWithValue("@minLon", minLon);
		cmd.Parameters.AddWithValue("@maxLon", maxLon);
		cmd.Parameters.AddWithValue("@minLat", minLat);
		cmd.Parameters.AddWithValue("@maxLat", maxLat);

		using var reader = cmd.ExecuteReader();
		while (reader.Read()) {
			var row = ReadDivisionRow(reader, offset: 0);
			candidates[row.Id] = row;
		}
	}

	/// <summary>
	/// 最詳細ヒットから <c>parent_id</c> を遡って循環なく階層を統合し、広域から詳細の昇順で返します。
	/// </summary>
	private List<DivisionRow> BuildHierarchy(SqliteConnection connection, Dictionary<long, DivisionRow> hitDivisions) {
		var merged = new Dictionary<long, DivisionRow>(hitDivisions);
		var deepest = hitDivisions.Values
			.OrderByDescending(d => d.SubtypeRank)
			.ThenByDescending(d => d.Id)
			.First();

		var visited = new HashSet<long> { deepest.Id };
		var currentParentId = deepest.ParentId;
		while (currentParentId is { } parentId && visited.Add(parentId)) {
			if (!merged.TryGetValue(parentId, out var parentRow)) {
				parentRow = GetDivision(connection, parentId);
				if (parentRow is null) {
					break;
				}
				merged[parentId] = parentRow;
			}
			currentParentId = parentRow.ParentId;
		}

		return merged.Values
			.OrderBy(d => d.SubtypeRank)
			.ThenBy(d => d.Id)
			.ToList();
	}

	/// <summary>
	/// 日本の <c>county</c> はローマ字のみで <c>locality</c> と重複しているため、<c>locality</c> が同居している場合は除外します。
	/// </summary>
	private static List<DivisionRow> FilterRedundantJapaneseCounty(List<DivisionRow> hierarchy) {
		var hasJpLocality = hierarchy.Any(d =>
			string.Equals(d.CountryCode, "JP", StringComparison.OrdinalIgnoreCase)
			&& string.Equals(d.Subtype, "locality", StringComparison.Ordinal));
		if (!hasJpLocality) {
			return hierarchy;
		}

		return hierarchy
			.Where(d => !(string.Equals(d.CountryCode, "JP", StringComparison.OrdinalIgnoreCase)
				&& string.Equals(d.Subtype, "county", StringComparison.Ordinal)))
			.ToList();
	}

	/// <summary>
	/// 整数 ID から <c>divisions</c> 行を取得します。
	/// </summary>
	private static DivisionRow? GetDivision(SqliteConnection connection, long divisionId) {
		using var cmd = connection.CreateCommand();
		cmd.CommandText = """
			SELECT d.id, d.parent_id, s.name, d.subtype_rank,
			       d.country_code, d.primary_name, d.en_name, d.lat_e5, d.lon_e5
			FROM divisions d
			JOIN subtypes s ON s.rank = d.subtype_rank
			WHERE d.id = @id
			""";
		cmd.Parameters.AddWithValue("@id", divisionId);

		using var reader = cmd.ExecuteReader();
		return reader.Read() ? ReadDivisionRow(reader, offset: 0) : null;
	}

	/// <summary>
	/// 指定言語で行政区画の表示名を解決します（<c>division_names</c> → 主要言語なら <c>primary_name</c> → <c>en_name</c> → <c>primary_name</c>）。
	/// </summary>
	private static string ResolveLocalizedName(SqliteConnection connection, DivisionRow division, string lang) {
		using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT name FROM division_names WHERE division_id = @id AND lang = @lang LIMIT 1";
		cmd.Parameters.AddWithValue("@id", division.Id);
		cmd.Parameters.AddWithValue("@lang", lang);

		var localized = cmd.ExecuteScalar() as string;
		if (!string.IsNullOrEmpty(localized)) {
			return localized;
		}

		if (GeocodingLanguageResolver.IsPrimaryLanguageForCountry(division.CountryCode, lang)
			&& !string.IsNullOrEmpty(division.PrimaryName)) {
			return division.PrimaryName;
		}

		if (!string.IsNullOrEmpty(division.EnName)) {
			return division.EnName;
		}

		return division.PrimaryName;
	}

	/// <summary>
	/// <c>meta</c> テーブルの全キー・値を読み込みます。
	/// </summary>
	private static Dictionary<string, string> ReadMeta(SqliteConnection connection) {
		var result = new Dictionary<string, string>(StringComparer.Ordinal);
		using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT key, value FROM meta";
		using var reader = cmd.ExecuteReader();
		while (reader.Read()) {
			result[reader.GetString(0)] = reader.GetString(1);
		}
		return result;
	}

	/// <summary>
	/// 指定名のテーブルが存在するか確認します。
	/// </summary>
	private static bool TableExists(SqliteConnection connection, string tableName) {
		using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name LIMIT 1";
		cmd.Parameters.AddWithValue("@name", tableName);
		return cmd.ExecuteScalar() is not null;
	}

	/// <summary>
	/// リーダーの指定列オフセットから <see cref="DivisionRow"/> を読み取ります。
	/// </summary>
	private static DivisionRow ReadDivisionRow(SqliteDataReader reader, int offset) {
		return new DivisionRow(
			Id: reader.GetInt64(offset),
			ParentId: reader.IsDBNull(offset + 1) ? null : reader.GetInt64(offset + 1),
			Subtype: reader.GetString(offset + 2),
			SubtypeRank: reader.GetInt32(offset + 3),
			CountryCode: reader.IsDBNull(offset + 4) ? null : reader.GetString(offset + 4),
			PrimaryName: reader.GetString(offset + 5),
			EnName: reader.IsDBNull(offset + 6) ? null : reader.GetString(offset + 6),
			Lat: reader.IsDBNull(offset + 7) ? null : reader.GetInt64(offset + 7) / DivisionCoordScale,
			Lon: reader.IsDBNull(offset + 8) ? null : reader.GetInt64(offset + 8) / DivisionCoordScale);
	}

	/// <summary>
	/// 2 点間の大円距離（km）を返します。
	/// </summary>
	private static double HaversineKm(double lat1, double lon1, double lat2, double lon2) {
		const double rad = Math.PI / 180.0;
		var dLat = (lat2 - lat1) * rad;
		var dLon = (lon2 - lon1) * rad;
		var sinLat = Math.Sin(dLat / 2.0);
		var sinLon = Math.Sin(dLon / 2.0);
		var a = (sinLat * sinLat) + (Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * sinLon * sinLon);
		return 6371.0 * 2.0 * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
	}

	/// <summary>
	/// 開いている地理 DB 接続とファイル検証用メタデータを保持します。
	/// </summary>
	private sealed class OpenedDatabase(
		SqliteConnection connection,
		string filePath,
		DateTime lastWriteTimeUtc,
		long fileLength,
		int coordScale,
		bool hasPointsTable) : IDisposable {
		public SqliteConnection Connection {
			get;
		} = connection;

		public string FilePath {
			get;
		} = filePath;

		public DateTime LastWriteTimeUtc {
			get;
		} = lastWriteTimeUtc;

		public long FileLength {
			get;
		} = fileLength;

		public int CoordScale {
			get;
		} = coordScale;

		public bool HasPointsTable {
			get;
		} = hasPointsTable;

		/// <inheritdoc />
		public void Dispose() {
			this.Connection.Dispose();
		}
	}

	/// <summary>
	/// <see cref="SuspendDatabaseAccess"/> によるアクセス抑止のスコープを表します。
	/// </summary>
	private sealed class DatabaseAccessSuspension(ReverseGeocodingService owner) : IDisposable {
		private ReverseGeocodingService? _owner = owner;

		/// <inheritdoc />
		public void Dispose() {
			var target = Interlocked.Exchange(ref this._owner, null);
			target?.ResumeDatabaseAccess();
		}
	}

	/// <summary>
	/// <c>divisions</c> テーブルの 1 行。
	/// </summary>
	private sealed record DivisionRow(
		long Id,
		long? ParentId,
		string Subtype,
		int SubtypeRank,
		string? CountryCode,
		string PrimaryName,
		string? EnName,
		double? Lat,
		double? Lon);
}