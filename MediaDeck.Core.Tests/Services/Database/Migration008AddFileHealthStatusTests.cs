using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration008AddFileHealthStatus"/> の単体テスト。
/// </summary>
public sealed class Migration008AddFileHealthStatusTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration008AddFileHealthStatusTests() {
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
	/// バージョン 7 までの MediaItems テーブルに <c>HealthStatus</c> と <c>ErrorMessage</c> が追加され、
	/// 既存レコードの既定値（Normal / NULL）が保持され、再実行しても冪等であることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_AddsHealthStatusAndErrorMessageColumns_AndKeepsExistingRows() {
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "MediaItems" (
					"MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_MediaItems" PRIMARY KEY AUTOINCREMENT,
					"FilePath" TEXT NOT NULL
				);
				INSERT INTO "MediaItems" ("MediaItemId", "FilePath") VALUES (1, '/media/sample.jpg');
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration008AddFileHealthStatus();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'HealthStatus';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'ErrorMessage';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT "HealthStatus" FROM "MediaItems" WHERE "MediaItemId" = 1;""")).ShouldBe(0L);
		(await this.QueryScalarAsync("""SELECT "ErrorMessage" FROM "MediaItems" WHERE "MediaItemId" = 1;""")).ShouldBe(DBNull.Value);
	}

	/// <summary>
	/// レジストリにバージョン 8 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration008() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(8);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration008AddFileHealthStatus && x.TargetVersion == 8);
	}

	private async Task<object?> QueryScalarAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		return await cmd.ExecuteScalarAsync();
	}
}