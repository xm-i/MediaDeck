using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration006AddParentTag"/> の単体テスト。
/// </summary>
public sealed class Migration006AddParentTagTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration006AddParentTagTests() {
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
	public async Task ApplyAsync_AddsParentTagColumnAndIndex_AndKeepsExistingTags() {
		// バージョン 5 までの Tags テーブル（ParentTagId なし）を再現する
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "Tags" ("TagId" INTEGER NOT NULL CONSTRAINT "PK_Tags" PRIMARY KEY AUTOINCREMENT, "TagCategoryId" INTEGER NULL, "TagName" TEXT NOT NULL, "Ruby" TEXT NULL, "Detail" TEXT NOT NULL);
				INSERT INTO "Tags" ("TagId", "TagName", "Detail") VALUES (1, 'Animal', ''), (2, 'Cat', '');
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration006AddParentTag();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('Tags') WHERE "name" = 'ParentTagId';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM sqlite_master WHERE "type" = 'index' AND "name" = 'IX_Tags_ParentTagId';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "Tags" WHERE "ParentTagId" IS NULL;""")).ShouldBe(2L);

		// 親タグを削除すると子の親は外れる（ON DELETE SET NULL）
		await this.ExecuteAsync("""PRAGMA foreign_keys = ON; UPDATE "Tags" SET "ParentTagId" = 1 WHERE "TagId" = 2; DELETE FROM "Tags" WHERE "TagId" = 1;""");
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "Tags" WHERE "TagId" = 2 AND "ParentTagId" IS NULL;""")).ShouldBe(1L);
	}

	[Fact]
	public void Registry_IncludesMigration006AsLatest() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBe(6);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration006AddParentTag && x.TargetVersion == 6);
	}

	private async Task<object?> QueryScalarAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		return await cmd.ExecuteScalarAsync();
	}

	private async Task ExecuteAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		await cmd.ExecuteNonQueryAsync();
	}
}