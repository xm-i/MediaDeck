using MediaDeck.Core.Services.Geocoding;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Geocoding;

/// <summary>
/// <see cref="ReverseGeocodingService"/> の単体テスト。
/// </summary>
public sealed class ReverseGeocodingServiceTests : IDisposable {
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly ReverseGeocodingService _sut;

	/// <summary>
	/// テスト用の一時ディレクトリとサービスを初期化します。
	/// </summary>
	public ReverseGeocodingServiceTests() {
		this._sut = new ReverseGeocodingService(this._pathProvider, NullLogger<ReverseGeocodingService>.Instance);
	}

	/// <summary>
	/// テストリソースと一時ディレクトリを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// <c>geocoding.db</c> 未配置時は <see langword="null"/> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReverseGeocodeAsync_WhenDatabaseMissing_ReturnsNull() {
		var result = await this._sut.ReverseGeocodeAsync(35.68, 139.76, "ja");
		result.ShouldBeNull();
	}

	/// <summary>
	/// 破損ファイルおよび非対応の <c>schema_version</c> では例外を投げず <see langword="null"/> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReverseGeocodeAsync_WhenDatabaseCorruptedOrWrongSchema_ReturnsNull() {
		await File.WriteAllTextAsync(this._pathProvider.GeocodingDatabaseFilePath, "not a sqlite db");
		(await this._sut.ReverseGeocodeAsync(35.68, 139.76, "ja")).ShouldBeNull();

		this.CreateTestDatabase(schemaVersion: "2", includePointsTable: false, _ => { });
		(await this._sut.ReverseGeocodeAsync(35.68, 139.76, "ja")).ShouldBeNull();
	}

	/// <summary>
	/// 不正な座標は <see langword="null"/> を返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(double.NaN, 139.76)]
	[InlineData(35.68, double.PositiveInfinity)]
	[InlineData(91.0, 139.76)]
	[InlineData(-91.0, 139.76)]
	public async Task ReverseGeocodeAsync_InvalidCoordinates_ReturnsNull(double lat, double lon) {
		this.CreateSampleJapanDatabase();
		(await this._sut.ReverseGeocodeAsync(lat, lon, "ja")).ShouldBeNull();
	}

	/// <summary>
	/// ポリゴン直接ヒット（穴除外含む）・11 言語名前解決・日本の冗長 <c>county</c> 除外・
	/// <c>locality</c> 不在時の <c>county</c> 保持・同一種別複数階層の保持を検証します。
	/// </summary>
	[Fact]
	public async Task ReverseGeocodeAsync_PolygonHit_ResolvesMultilingualHierarchyAndFiltersRedundantJpCounty() {
		this.CreateSampleJapanDatabase();

		// 1. 東京都千代田区（JP の county は locality が同居するため除外）
		var tokyoJa = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "ja")).ShouldNotBeNull();
		tokyoJa.IsFallback.ShouldBeFalse();
		tokyoJa.DisplayName.ShouldBe("日本 東京 千代田区");
		tokyoJa.Addresses.Select(x => (x.Type, x.Name)).ShouldBe([
			("country", "日本"),
			("region", "東京"),
			("locality", "千代田区"),
		]);

		var tokyoEn = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		tokyoEn.DisplayName.ShouldBe("Chiyoda, Tokyo, Japan");

		var tokyoZh = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "zh-Hans")).ShouldNotBeNull();
		tokyoZh.DisplayName.ShouldBe("日本 东京 千代田区");

		// 2. 翻訳が無い言語（de）は en_name → primary_name の順でフォールバック
		var tokyoDe = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "de")).ShouldNotBeNull();
		tokyoDe.DisplayName.ShouldBe("Chiyoda, Tokyo, Japan");

		// 3. locality が存在しない JP 地点（穴の内側など）では county が保持される
		var countyOnly = (await this._sut.ReverseGeocodeAsync(35.62, 139.72, "ja")).ShouldNotBeNull();
		countyOnly.IsFallback.ShouldBeFalse();
		countyOnly.Addresses.Select(x => (x.Type, x.Name)).ShouldBe([
			("country", "日本"),
			("region", "東京"),
			("county", "Chiyoda"),
		]);

		// 4. 同一種別（locality -> locality）が両方保持される
		var ny = (await this._sut.ReverseGeocodeAsync(40.75, -73.98, "en")).ShouldNotBeNull();
		ny.IsFallback.ShouldBeFalse();
		ny.Addresses.Select(x => (x.Type, x.Name)).ShouldBe([
			("country", "United States"),
			("locality", "Manhattan"),
			("locality", "New York"),
		]);
		ny.DisplayName.ShouldBe("New York, Manhattan, United States");
	}

	/// <summary>
	/// ポリゴン外で近傍に代表点がある場合はフォールバックになり、遠方の海上では該当なしの結果が返ることを検証します。
	/// </summary>
	[Fact]
	public async Task ReverseGeocodeAsync_OutsidePolygon_HandlesFallbackAndNoHit() {
		this.CreateSampleJapanDatabase();

		// 日本のポリゴン境界（lon=139.80）のすぐ外（0.02° ≒ 約 2km）
		var fallback = (await this._sut.ReverseGeocodeAsync(35.68, 139.82, "ja")).ShouldNotBeNull();
		fallback.IsFallback.ShouldBeTrue();
		fallback.Addresses.ShouldNotBeEmpty();
		fallback.DisplayName.ShouldNotBeNullOrWhiteSpace();

		// 遠方の海上（候補なし）
		var noHit = (await this._sut.ReverseGeocodeAsync(0.0, 0.0, "ja")).ShouldNotBeNull();
		noHit.IsFallback.ShouldBeFalse();
		noHit.DisplayName.ShouldBeNull();
		noHit.Addresses.ShouldBeEmpty();
	}

	/// <summary>
	/// <see cref="ReverseGeocodingService.ReleaseDatabaseConnection"/> 後にファイルを削除でき、
	/// 差し替え後の再検索で新しい DB の内容が返ることを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseDatabaseConnection_AllowsDeleteAndReplace() {
		this.CreateTestDatabase("1", includePointsTable: false, conn => {
			InsertSubtypes(conn, (1, "country"));
			InsertDivision(conn, 1, null, 1, "JP", "OldJapan", "OldJapan", 35.68, 139.76);
			InsertPolygon(conn, 1, 1, 10_000, 139.0, 140.0, 35.0, 36.0);
		});

		var first = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		first.DisplayName.ShouldBe("OldJapan");

		this._sut.ReleaseDatabaseConnection();
		File.Delete(this._pathProvider.GeocodingDatabaseFilePath);
		(await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldBeNull();

		// 異なるサイズ・内容で新しい DB を配置すると自動で開き直される
		this.CreateTestDatabase("1", includePointsTable: false, conn => {
			InsertSubtypes(conn, (1, "country"));
			InsertDivision(conn, 1, null, 1, "JP", "NewUpdatedJapan", "NewUpdatedJapan", 35.68, 139.76);
			InsertPolygon(conn, 1, 1, 10_000, 139.0, 140.0, 35.0, 36.0);
		});

		var second = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		second.DisplayName.ShouldBe("NewUpdatedJapan");
	}

	/// <summary>
	/// <see cref="ReverseGeocodingService.SuspendDatabaseAccess"/> 実行中は接続が解放されて再オープンが抑止され、
	/// ネスト・二重 <see cref="IDisposable.Dispose"/> を経て解除すると新しい DB で検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task SuspendDatabaseAccess_ClosesConnectionAndBlocksReopenUntilDisposed() {
		this.CreateTestDatabase("1", includePointsTable: false, conn => {
			InsertSubtypes(conn, (1, "country"));
			InsertDivision(conn, 1, null, 1, "JP", "BeforeSuspend", "BeforeSuspend", 35.68, 139.76);
			InsertPolygon(conn, 1, 1, 10_000, 139.0, 140.0, 35.0, 36.0);
		});

		var before = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		before.DisplayName.ShouldBe("BeforeSuspend");

		var outerSuspension = this._sut.SuspendDatabaseAccess();
		var innerSuspension = this._sut.SuspendDatabaseAccess();

		(await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldBeNull();

		TestFiles.Delete(this._pathProvider.GeocodingDatabaseFilePath);
		this.CreateTestDatabase("1", includePointsTable: false, conn => {
			InsertSubtypes(conn, (1, "country"));
			InsertDivision(conn, 1, null, 1, "JP", "AfterSuspendUpdated", "AfterSuspendUpdated", 35.68, 139.76);
			InsertPolygon(conn, 1, 1, 10_000, 139.0, 140.0, 35.0, 36.0);
		});

		// 内側を二重 Dispose しても外側の抑止が有効なまま
		innerSuspension.Dispose();
		innerSuspension.Dispose();
		(await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldBeNull();

		outerSuspension.Dispose();
		outerSuspension.Dispose();

		var after = (await this._sut.ReverseGeocodeAsync(35.68, 139.76, "en")).ShouldNotBeNull();
		after.DisplayName.ShouldBe("AfterSuspendUpdated");
	}

	private void CreateSampleJapanDatabase() {
		this.CreateTestDatabase("1", includePointsTable: false, conn => {
			InsertSubtypes(conn, (1, "country"), (3, "region"), (5, "county"), (7, "locality"));

			// 日本（country -> region -> county -> locality、locality には穴を開けて county のみ判定も検証）
			InsertDivision(conn, 1, null, 1, "JP", "日本", "Japan", 35.68, 139.76);
			InsertName(conn, 1, "ja", "日本");
			InsertName(conn, 1, "zh-Hans", "日本");

			InsertDivision(conn, 2, 1, 3, "JP", "東京都", "Tokyo", 35.68, 139.76);
			InsertName(conn, 2, "ja", "東京");
			InsertName(conn, 2, "zh-Hans", "东京");

			InsertDivision(conn, 3, 2, 5, "JP", "Chiyoda", null, 35.68, 139.76);

			InsertDivision(conn, 4, 3, 7, "JP", "千代田区", "Chiyoda", 35.68, 139.76);
			InsertName(conn, 4, "ja", "千代田区");
			InsertName(conn, 4, "zh-Hans", "千代田区");

			// ポリゴンは詳細順・小面積順（polygons.id 昇順）
			InsertPolygonWithHole(conn, 1, 4, 10_000, 139.65, 139.80, 35.60, 35.75, 139.70, 139.74, 35.60, 35.64);
			InsertPolygon(conn, 2, 3, 10_000, 139.60, 139.80, 35.55, 35.78);
			InsertPolygon(conn, 3, 2, 10_000, 139.50, 139.80, 35.50, 35.80);
			InsertPolygon(conn, 4, 1, 10_000, 139.00, 139.80, 35.00, 36.00);

			// NY（同一種別 locality -> locality）
			InsertDivision(conn, 10, null, 1, "US", "United States", null, 40.75, -73.98);
			InsertDivision(conn, 11, 10, 7, "US", "Manhattan", null, 40.75, -73.98);
			InsertDivision(conn, 12, 11, 7, "US", "New York", null, 40.75, -73.98);
			InsertPolygon(conn, 10, 12, 10_000, -74.05, -73.90, 40.70, 40.80);
			InsertPolygon(conn, 11, 11, 10_000, -74.10, -73.85, 40.65, 40.85);
			InsertPolygon(conn, 12, 10, 10_000, -75.00, -73.00, 40.00, 41.00);
		});
	}

	private void CreateTestDatabase(string schemaVersion, bool includePointsTable, Action<SqliteConnection> seed) {
		if (File.Exists(this._pathProvider.GeocodingDatabaseFilePath)) {
			File.Delete(this._pathProvider.GeocodingDatabaseFilePath);
		}

		var cs = new SqliteConnectionStringBuilder {
			DataSource = this._pathProvider.GeocodingDatabaseFilePath,
			Pooling = false,
		}.ConnectionString;

		using var conn = new SqliteConnection(cs);
		conn.Open();

		using (var cmd = conn.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
				CREATE TABLE subtypes (rank INTEGER PRIMARY KEY, name TEXT NOT NULL UNIQUE) WITHOUT ROWID;
				CREATE TABLE divisions (
					id INTEGER PRIMARY KEY,
					parent_id INTEGER,
					subtype_rank INTEGER NOT NULL,
					country_code TEXT,
					primary_name TEXT NOT NULL,
					en_name TEXT,
					lat_e5 INTEGER,
					lon_e5 INTEGER
				);
				CREATE TABLE division_names (
					division_id INTEGER NOT NULL,
					lang TEXT NOT NULL,
					name TEXT NOT NULL,
					PRIMARY KEY (division_id, lang)
				) WITHOUT ROWID;
				CREATE TABLE polygons (
					id INTEGER PRIMARY KEY,
					division_id INTEGER NOT NULL,
					geom BLOB NOT NULL
				);
				CREATE VIRTUAL TABLE polygons_rtree USING rtree(id, min_lon, max_lon, min_lat, max_lat);
				""";
			cmd.ExecuteNonQuery();
		}

		if (includePointsTable) {
			using var ptCmd = conn.CreateCommand();
			ptCmd.CommandText = """
				CREATE TABLE division_points (id INTEGER PRIMARY KEY, division_id INTEGER NOT NULL, lon_e5 INTEGER, lat_e5 INTEGER);
				CREATE VIRTUAL TABLE division_points_rtree USING rtree(id, min_lon, max_lon, min_lat, max_lat);
				""";
			ptCmd.ExecuteNonQuery();
		}

		InsertMeta(conn, "schema_version", schemaVersion);
		InsertMeta(conn, "geometry_format", "MDPG1");
		InsertMeta(conn, "coord_scale", "10000");

		seed(conn);
	}

	private static void InsertMeta(SqliteConnection conn, string key, string value) {
		using var cmd = conn.CreateCommand();
		cmd.CommandText = "INSERT INTO meta (key, value) VALUES (@k, @v)";
		cmd.Parameters.AddWithValue("@k", key);
		cmd.Parameters.AddWithValue("@v", value);
		cmd.ExecuteNonQuery();
	}

	private static void InsertSubtypes(SqliteConnection conn, params (int Rank, string Name)[] subtypes) {
		foreach (var (rank, name) in subtypes) {
			using var cmd = conn.CreateCommand();
			cmd.CommandText = "INSERT INTO subtypes (rank, name) VALUES (@r, @n)";
			cmd.Parameters.AddWithValue("@r", rank);
			cmd.Parameters.AddWithValue("@n", name);
			cmd.ExecuteNonQuery();
		}
	}

	private static void InsertDivision(SqliteConnection conn, long id, long? parentId, int rank, string countryCode, string primaryName, string? enName, double lat, double lon) {
		using var cmd = conn.CreateCommand();
		cmd.CommandText = "INSERT INTO divisions (id, parent_id, subtype_rank, country_code, primary_name, en_name, lat_e5, lon_e5) VALUES (@id, @pid, @r, @cc, @pn, @en, @lat, @lon)";
		cmd.Parameters.AddWithValue("@id", id);
		cmd.Parameters.AddWithValue("@pid", (object?)parentId ?? DBNull.Value);
		cmd.Parameters.AddWithValue("@r", rank);
		cmd.Parameters.AddWithValue("@cc", countryCode);
		cmd.Parameters.AddWithValue("@pn", primaryName);
		cmd.Parameters.AddWithValue("@en", (object?)enName ?? DBNull.Value);
		cmd.Parameters.AddWithValue("@lat", (long)Math.Round(lat * 100_000));
		cmd.Parameters.AddWithValue("@lon", (long)Math.Round(lon * 100_000));
		cmd.ExecuteNonQuery();
	}

	private static void InsertName(SqliteConnection conn, long divisionId, string lang, string name) {
		using var cmd = conn.CreateCommand();
		cmd.CommandText = "INSERT INTO division_names (division_id, lang, name) VALUES (@id, @l, @n)";
		cmd.Parameters.AddWithValue("@id", divisionId);
		cmd.Parameters.AddWithValue("@l", lang);
		cmd.Parameters.AddWithValue("@n", name);
		cmd.ExecuteNonQuery();
	}

	private static void InsertPolygon(SqliteConnection conn, long polyId, long divisionId, int scale, double minLon, double maxLon, double minLat, double maxLat) {
		var blob = Mdpg1PolygonTests.EncodeMdpg1(scale, [(minLon, minLat), (maxLon, minLat), (maxLon, maxLat), (minLon, maxLat)]);
		InsertPolygonBlob(conn, polyId, divisionId, blob, minLon, maxLon, minLat, maxLat);
	}

	private static void InsertPolygonWithHole(
		SqliteConnection conn,
		long polyId,
		long divisionId,
		int scale,
		double minLon,
		double maxLon,
		double minLat,
		double maxLat,
		double holeMinLon,
		double holeMaxLon,
		double holeMinLat,
		double holeMaxLat) {
		var blob = Mdpg1PolygonTests.EncodeMdpg1(
			scale,
			[(minLon, minLat), (maxLon, minLat), (maxLon, maxLat), (minLon, maxLat)],
			[(holeMinLon, holeMinLat), (holeMaxLon, holeMinLat), (holeMaxLon, holeMaxLat), (holeMinLon, holeMaxLat)]);
		InsertPolygonBlob(conn, polyId, divisionId, blob, minLon, maxLon, minLat, maxLat);
	}

	private static void InsertPolygonBlob(SqliteConnection conn, long polyId, long divisionId, byte[] blob, double minLon, double maxLon, double minLat, double maxLat) {
		using (var cmd = conn.CreateCommand()) {
			cmd.CommandText = "INSERT INTO polygons (id, division_id, geom) VALUES (@id, @did, @g)";
			cmd.Parameters.AddWithValue("@id", polyId);
			cmd.Parameters.AddWithValue("@did", divisionId);
			cmd.Parameters.AddWithValue("@g", blob);
			cmd.ExecuteNonQuery();
		}
		using (var rCmd = conn.CreateCommand()) {
			rCmd.CommandText = "INSERT INTO polygons_rtree (id, min_lon, max_lon, min_lat, max_lat) VALUES (@id, @minLon, @maxLon, @minLat, @maxLat)";
			rCmd.Parameters.AddWithValue("@id", polyId);
			rCmd.Parameters.AddWithValue("@minLon", minLon);
			rCmd.Parameters.AddWithValue("@maxLon", maxLon);
			rCmd.Parameters.AddWithValue("@minLat", minLat);
			rCmd.Parameters.AddWithValue("@maxLat", maxLat);
			rCmd.ExecuteNonQuery();
		}
	}
}