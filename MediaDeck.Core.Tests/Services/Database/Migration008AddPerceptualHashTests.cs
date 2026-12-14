using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration008AddPerceptualHash"/> の単体テスト。
/// </summary>
public sealed class Migration008AddPerceptualHashTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration008AddPerceptualHashTests() {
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
	public async Task ApplyAsync_AddsPerceptualHashColumns_AndKeepsExistingItems() {
		// バージョン 7 までの MediaItems テーブル（知覚ハッシュのカラムなし）を最小限で再現する
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "MediaItems" ("MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_MediaItems" PRIMARY KEY AUTOINCREMENT, "FilePath" TEXT NOT NULL);
				INSERT INTO "MediaItems" ("MediaItemId", "FilePath") VALUES (1, 'a.jpg');
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration008AddPerceptualHash();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" IN ('PerceptualHash', 'PerceptualHashUpdatedTime');""")).ShouldBe(2L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "MediaItems" WHERE "PerceptualHash" IS NULL;""")).ShouldBe(1L);
	}

	[Fact]
	public void Registry_IncludesMigration007() {
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration008AddPerceptualHash && x.TargetVersion == 8);
	}

	private async Task<object?> QueryScalarAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		return await cmd.ExecuteScalarAsync();
	}
}