using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Tables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration016UpdatePositionSchema"/> の単体テスト。
/// </summary>
public sealed class Migration016UpdatePositionSchemaTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration016UpdatePositionSchemaTests() {
		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
		this._options = new DbContextOptionsBuilder<MediaDeckDbContext>().UseSqlite(this._connection).Options;
	}

	/// <summary>
	/// テストで使用した接続を解放します。
	/// </summary>
	public void Dispose() {
		this._connection.Dispose();
	}

	/// <summary>
	/// バージョン 15 相当の DB に適用した際、<c>PositionNameDetails</c> と <c>BoundingBox*</c> 列が削除され、
	/// <c>PositionAddresses</c> が <c>EnsureCreatedAsync()</c> と一致する定義で再作成され、
	/// 既存座標と参照元ファイルが保持されつつ、同一種別の複数階層登録・冪等性・カスケード削除が機能することを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_RebuildsPositionTables_MatchesEnsureCreated_AndIsIdempotent() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();

		var expectedPositionColumns = await this.ReadTableColumnsAsync("Positions");
		var expectedAddressSql = await this.ReadNormalizedTableSqlAsync("PositionAddresses");
		expectedAddressSql.ShouldNotBeNullOrWhiteSpace();

		// バージョン 15 相当の状態へ戻す（不要列・不要テーブル・旧主キーの PositionAddresses）
		await db.Database.ExecuteSqlRawAsync(
			"""
			DROP TABLE "PositionAddresses";
			ALTER TABLE "Positions" ADD COLUMN "BoundingBoxLeft" REAL NOT NULL DEFAULT 0.0;
			ALTER TABLE "Positions" ADD COLUMN "BoundingBoxRight" REAL NOT NULL DEFAULT 0.0;
			ALTER TABLE "Positions" ADD COLUMN "BoundingBoxTop" REAL NOT NULL DEFAULT 0.0;
			ALTER TABLE "Positions" ADD COLUMN "BoundingBoxBottom" REAL NOT NULL DEFAULT 0.0;
			CREATE TABLE "PositionAddresses" (
				"Latitude" REAL NOT NULL,
				"Longitude" REAL NOT NULL,
				"Type" TEXT COLLATE "NOCASE" NOT NULL,
				"Name" TEXT COLLATE "NOCASE" NOT NULL,
				"SequenceNumber" INTEGER NOT NULL,
				CONSTRAINT "PK_PositionAddresses" PRIMARY KEY ("Latitude", "Longitude", "Type"),
				CONSTRAINT "FK_PositionAddresses_Positions_Latitude_Longitude" FOREIGN KEY ("Latitude", "Longitude") REFERENCES "Positions" ("Latitude", "Longitude") ON DELETE CASCADE
			);
			CREATE TABLE "PositionNameDetails" (
				"Latitude" REAL NOT NULL,
				"Longitude" REAL NOT NULL,
				"Desc" TEXT COLLATE "NOCASE" NOT NULL,
				"Name" TEXT COLLATE "NOCASE" NOT NULL,
				CONSTRAINT "PK_PositionNameDetails" PRIMARY KEY ("Latitude", "Longitude", "Desc"),
				CONSTRAINT "FK_PositionNameDetails_Positions_Latitude_Longitude" FOREIGN KEY ("Latitude", "Longitude") REFERENCES "Positions" ("Latitude", "Longitude") ON DELETE CASCADE
			);
			INSERT INTO "Positions" ("Latitude", "Longitude", "DisplayName", "IsAcquired", "BoundingBoxLeft", "BoundingBoxRight", "BoundingBoxTop", "BoundingBoxBottom")
			VALUES (35.68, 139.76, 'old', 1, 1.0, 2.0, 3.0, 4.0);
			INSERT INTO "PositionAddresses" ("Latitude", "Longitude", "Type", "Name", "SequenceNumber")
			VALUES (35.68, 139.76, 'country', '日本', 0);
			INSERT INTO "PositionNameDetails" ("Latitude", "Longitude", "Desc", "Name")
			VALUES (35.68, 139.76, 'name:ja', '東京');
			""");
		var mediaItem = TestMediaItems.Create(1, configure: x => {
			x.Latitude = 35.68;
			x.Longitude = 139.76;
		});
		db.MediaItems.Add(mediaItem);
		await db.SaveChangesAsync();
		db.ChangeTracker.Clear();

		await ApplyAsync();

		(await this.ReadNormalizedTableSqlAsync("PositionNameDetails")).ShouldBeNull();
		(await this.ReadTableColumnsAsync("Positions")).ShouldBe(expectedPositionColumns);
		(await this.ReadNormalizedTableSqlAsync("PositionAddresses")).ShouldBe(expectedAddressSql);
		(await this.ReadForeignKeyCheckViolationsAsync()).ShouldBeEmpty();

		var retainedItem = await db.MediaItems.SingleAsync();
		retainedItem.Latitude.ShouldBe(35.68);
		retainedItem.Longitude.ShouldBe(139.76);

		var position = await db.Positions.Include(x => x.Addresses).SingleAsync();
		position.Latitude.ShouldBe(35.68);
		position.Longitude.ShouldBe(139.76);
		position.DisplayName.ShouldBeNull();
		position.IsAcquired.ShouldBeFalse();
		position.Addresses.ShouldBeEmpty();

		// 同一座標に同じ Type（locality）を異なる SequenceNumber で複数登録できること
		position.DisplayName = "new";
		position.IsAcquired = true;
		position.Addresses.Add(new PositionAddress { Latitude = 35.68, Longitude = 139.76, SequenceNumber = 0, Type = "country", Name = "United States" });
		position.Addresses.Add(new PositionAddress { Latitude = 35.68, Longitude = 139.76, SequenceNumber = 1, Type = "locality", Name = "Manhattan" });
		position.Addresses.Add(new PositionAddress { Latitude = 35.68, Longitude = 139.76, SequenceNumber = 2, Type = "locality", Name = "New York" });
		await db.SaveChangesAsync();
		db.ChangeTracker.Clear();

		// 冪等性チェック: 最新スキーマ上で再実行しても保存済みデータが消えないこと
		await ApplyAsync();

		var afterRerun = await db.Positions.Include(x => x.Addresses).SingleAsync();
		afterRerun.DisplayName.ShouldBe("new");
		afterRerun.IsAcquired.ShouldBeTrue();
		afterRerun.Addresses.Count.ShouldBe(3);

		// MediaItem からの参照を外して Position を削除すると PositionAddresses もカスケード削除されること
		var itemToClear = await db.MediaItems.SingleAsync();
		itemToClear.Latitude = null;
		itemToClear.Longitude = null;
		db.Positions.Remove(afterRerun);
		await db.SaveChangesAsync();

		(await db.PositionAddresses.CountAsync()).ShouldBe(0);

		async Task ApplyAsync() {
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration016UpdatePositionSchema().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 16 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration016() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(16);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration016UpdatePositionSchema && x.TargetVersion == 16);
	}

	/// <summary>
	/// <c>PRAGMA table_info</c> から指定テーブルの列定義一覧を取得します。
	/// </summary>
	private async Task<List<string>> ReadTableColumnsAsync(string tableName) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = $"""PRAGMA table_info("{tableName}");""";
		await using var reader = await cmd.ExecuteReaderAsync();
		var columns = new List<string>();
		while (await reader.ReadAsync()) {
			columns.Add($"{reader["name"]}|{reader["type"]}|{reader["notnull"]}|{reader["dflt_value"]}|{reader["pk"]}");
		}
		return columns;
	}

	/// <summary>
	/// <c>sqlite_master</c> から指定テーブルの定義 SQL を空白正規化して取得します。
	/// </summary>
	private async Task<string?> ReadNormalizedTableSqlAsync(string tableName) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = """SELECT "sql" FROM "sqlite_master" WHERE "type" = 'table' AND "name" = @name;""";
		var param = cmd.CreateParameter();
		param.ParameterName = "@name";
		param.Value = tableName;
		cmd.Parameters.Add(param);
		var result = await cmd.ExecuteScalarAsync();
		if (result is not string sql) {
			return null;
		}
		return string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}

	/// <summary>
	/// <c>PRAGMA foreign_key_check;</c> の違反行一覧を取得します。
	/// </summary>
	private async Task<List<string>> ReadForeignKeyCheckViolationsAsync() {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = "PRAGMA foreign_key_check;";
		await using var reader = await cmd.ExecuteReaderAsync();
		var violations = new List<string>();
		while (await reader.ReadAsync()) {
			violations.Add($"{reader["table"]}|{reader["rowid"]}|{reader["parent"]}|{reader["fkid"]}");
		}
		return violations;
	}
}