using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration012AddVideoResumeTime"/> の単体テスト。
/// </summary>
public sealed class Migration012AddVideoResumeTimeTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration012AddVideoResumeTimeTests() {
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
	/// バージョン 11 までの VideoFiles テーブルに <c>ResumeTime</c> が追加され、
	/// 既存の行の値が保持されて再生をやめた位置は NULL になり、再実行しても冪等であることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_AddsResumeTimeColumn_AndKeepsExistingRows() {
		await using (var cmd = this._connection.CreateCommand()) {
			cmd.CommandText = """
				CREATE TABLE "VideoFiles" (
					"MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_VideoFiles" PRIMARY KEY,
					"Duration" REAL NULL,
					"Rotation" INTEGER NULL,
					"ThumbnailTime" REAL NULL
				);
				INSERT INTO "VideoFiles" ("MediaItemId", "Duration", "Rotation", "ThumbnailTime") VALUES (1, 1200.5, 90, 240.1);
				""";
			await cmd.ExecuteNonQueryAsync();
		}
		var migration = new Migration012AddVideoResumeTime();

		await using (var db = new MediaDeckDbContext(this._options)) {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await migration.ApplyAsync(db);
			// 冪等性チェック: カラム追加済みでも安全に再実行できること
			await migration.ApplyAsync(db);
			await transaction.CommitAsync();
		}

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM pragma_table_info('VideoFiles') WHERE "name" = 'ResumeTime';""")).ShouldBe(1L);
		(await this.QueryScalarAsync("""SELECT "type" FROM pragma_table_info('VideoFiles') WHERE "name" = 'ResumeTime';""")).ShouldBe("REAL");
		(await this.QueryScalarAsync("""SELECT "ResumeTime" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(DBNull.Value);
		(await this.QueryScalarAsync("""SELECT "Duration" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(1200.5);
		(await this.QueryScalarAsync("""SELECT "Rotation" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(90L);
		(await this.QueryScalarAsync("""SELECT "ThumbnailTime" FROM "VideoFiles" WHERE "MediaItemId" = 1;""")).ShouldBe(240.1);
	}

	/// <summary>
	/// レジストリにバージョン 12 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration012() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(12);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration012AddVideoResumeTime && x.TargetVersion == 12);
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