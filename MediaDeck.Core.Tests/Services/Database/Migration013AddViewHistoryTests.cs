using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration013AddViewHistory"/> の単体テスト。
/// </summary>
public sealed class Migration013AddViewHistoryTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration013AddViewHistoryTests() {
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
	/// バージョン 12 までの DB に列とテーブルが追加され、定義が新しく作った DB と一致し、
	/// 既存のファイルは履歴なしのまま残り、再実行しても記録が消えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_MatchesEnsureCreated_AndKeepsExistingRows() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();
		var expectedSql = await this.ReadHistorySqlAsync();
		expectedSql.Length.ShouldBe(3);
		var expectedColumns = await this.ReadMediaItemColumnsAsync();
		expectedColumns.ShouldContain("LastViewedTime|TEXT|0|");
		db.MediaItems.Add(TestMediaItems.Create(1));
		await db.SaveChangesAsync();
		await db.Database.ExecuteSqlRawAsync("""DROP TABLE "MediaItemViewHistories"; ALTER TABLE "MediaItems" DROP COLUMN "LastViewedTime";""");

		await ApplyAsync();

		(await this.ReadHistorySqlAsync()).ShouldBe(expectedSql);
		(await this.ReadMediaItemColumnsAsync()).ShouldBe(expectedColumns, ignoreOrder: true);
		(await db.MediaItems.AsNoTracking().Select(x => x.LastViewedTime).SingleAsync()).ShouldBeNull();
		db.MediaItemViewHistories.Add(new MediaItemViewHistory {
			MediaItemId = 1,
			ViewedTime = new DateTime(2026, 12, 26),
			ViewSource = MediaViewSource.DetailViewer
		});
		await db.SaveChangesAsync();
		await ApplyAsync();
		(await db.MediaItemViewHistories.CountAsync()).ShouldBe(1);

		// 登録を削除したファイルの履歴は一緒に消える
		await db.MediaItems.ExecuteDeleteAsync();
		(await db.MediaItemViewHistories.CountAsync()).ShouldBe(0);

		async Task ApplyAsync() {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration013AddViewHistory().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 13 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration013() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(13);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration013AddViewHistory && x.TargetVersion == 13);
	}

	/// <summary>
	/// 履歴のテーブルとインデックスの定義を、空白の違いを除いて読み込みます。
	/// </summary>
	/// <returns>定義の一覧。</returns>
	private Task<string[]> ReadHistorySqlAsync() {
		return this.QueryAsync("""SELECT "sql" FROM "sqlite_master" WHERE "tbl_name" = 'MediaItemViewHistories' AND "sql" IS NOT NULL ORDER BY "name";""");
	}

	/// <summary>
	/// メディアアイテムのテーブルの列の定義を読み込みます。
	/// </summary>
	/// <returns>定義の一覧。</returns>
	private Task<string[]> ReadMediaItemColumnsAsync() {
		return this.QueryAsync("""SELECT "name" || '|' || "type" || '|' || "notnull" || '|' || ifnull("dflt_value", '') FROM pragma_table_info('MediaItems');""");
	}

	/// <summary>
	/// SQL を実行して、最初の列の文字列を返します。連続する空白は 1 つにまとめます。
	/// </summary>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>最初の列の値。</returns>
	private async Task<string[]> QueryAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		await using var reader = await cmd.ExecuteReaderAsync();
		var values = new List<string>();
		while (await reader.ReadAsync()) {
			values.Add(string.Join(' ', reader.GetString(0).Replace("IF NOT EXISTS ", string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
		}
		return [.. values];
	}
}