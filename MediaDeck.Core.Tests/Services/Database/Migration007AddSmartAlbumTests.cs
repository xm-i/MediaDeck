using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration007AddSmartAlbum"/> の単体テスト。
/// </summary>
public sealed class Migration007AddSmartAlbumTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration007AddSmartAlbumTests() {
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

	[Fact]
	public async Task ApplyAsync_AddsSmartSearchConditionColumn_AndKeepsExistingAlbums() {
		// バージョン 6 までの Albums テーブル（SmartSearchConditionJson なし）を再現する
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "Albums" ("AlbumId" INTEGER NOT NULL CONSTRAINT "PK_Albums" PRIMARY KEY AUTOINCREMENT, "Path" TEXT NOT NULL, "CreatedTime" TEXT NOT NULL, "LastAccessedTime" TEXT NOT NULL);
				INSERT INTO "Albums" ("AlbumId", "Path", "CreatedTime", "LastAccessedTime") VALUES (1, 'Travel', '2024-01-01', '2024-01-01');
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration007AddSmartAlbum();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('Albums') WHERE "name" = 'SmartSearchConditionJson';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "Albums" WHERE "SmartSearchConditionJson" IS NULL;""")).ShouldBe(1L);
	}

	[Fact]
	public void Registry_IncludesMigration007() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(7);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration007AddSmartAlbum && x.TargetVersion == 7);
	}

	private async Task<object?> QueryScalarAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		return await cmd.ExecuteScalarAsync();
	}
}