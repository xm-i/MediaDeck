using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration009AddVideoThumbnailTime"/> の単体テスト。
/// </summary>
public sealed class Migration009AddVideoThumbnailTimeTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration009AddVideoThumbnailTimeTests() {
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
	/// バージョン 8 までの VideoFiles テーブルに <c>ThumbnailTime</c> が追加され、
	/// 既存の行の長さ・回転が保持されて再生位置は NULL になり、再実行しても冪等であることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_AddsThumbnailTimeColumn_AndKeepsExistingRows() {
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "VideoFiles" (
					"MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_VideoFiles" PRIMARY KEY,
					"Duration" REAL NULL,
					"Rotation" INTEGER NULL
				);
				INSERT INTO "VideoFiles" ("MediaItemId", "Duration", "Rotation") VALUES (1, 120.5, 90);
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration009AddVideoThumbnailTime();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('VideoFiles') WHERE "name" = 'ThumbnailTime';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT "type" FROM pragma_table_info('VideoFiles') WHERE "name" = 'ThumbnailTime';""")).ShouldBe("REAL");
		(await this.QueryScalarAsync("""SELECT "ThumbnailTime" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(DBNull.Value);
		(await this.QueryScalarAsync("""SELECT "Duration" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(120.5);
		(await this.QueryScalarAsync("""SELECT "Rotation" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(90L);
	}

	/// <summary>
	/// レジストリにバージョン 9 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration009() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(9);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration009AddVideoThumbnailTime && x.TargetVersion == 9);
	}

	/// <summary>
	/// SQL を実行して最初の列の値を返します。
	/// </summary>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>最初の行の最初の列の値。</returns>
	private async Task<object?> QueryScalarAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		return await cmd.ExecuteScalarAsync();
	}
}