using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration014AddFavorite"/> の単体テスト。
/// </summary>
public sealed class Migration014AddFavoriteTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration014AddFavoriteTests() {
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
	/// バージョン 13 までの DB に列だけが追加され、定義が新しく作った DB と一致し、
	/// 既存のファイルはほかの値を保ったままお気に入りではない状態になり、再実行してもお気に入りが消えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_MatchesEnsureCreated_AndKeepsExistingRows() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();
		var expectedColumns = await this.QueryAsync("""SELECT "name" || '|' || "type" || '|' || "notnull" || '|' || ifnull("dflt_value", '') FROM pragma_table_info('MediaItems');""");
		expectedColumns.ShouldContain("IsFavorite|INTEGER|1|0");
		db.MediaItems.Add(TestMediaItems.Create(1, configure: x => x.Rate = 4));
		await db.SaveChangesAsync();
		await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "MediaItems" DROP COLUMN "IsFavorite";""");
		var expectedObjects = await this.ReadSchemaObjectsAsync();

		await ApplyAsync();

		(await this.QueryAsync("""SELECT "name" || '|' || "type" || '|' || "notnull" || '|' || ifnull("dflt_value", '') FROM pragma_table_info('MediaItems');""")).ShouldBe(expectedColumns, ignoreOrder: true);
		(await this.ReadSchemaObjectsAsync()).ShouldBe(expectedObjects);
		var item = await db.MediaItems.AsNoTracking().SingleAsync();
		(item.IsFavorite, item.Rate).ShouldBe((false, 4));

		await db.MediaItems.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsFavorite, true));
		await ApplyAsync();
		(await db.MediaItems.AsNoTracking().SingleAsync()).IsFavorite.ShouldBeTrue();

		async Task ApplyAsync() {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration014AddFavorite().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 14 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration014() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(14);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration014AddFavorite && x.TargetVersion == 14);
	}

	/// <summary>
	/// DB にあるテーブルとインデックスの名前を読み込みます。
	/// </summary>
	/// <returns>名前の一覧。</returns>
	private Task<string[]> ReadSchemaObjectsAsync() {
		return this.QueryAsync("""SELECT "type" || '|' || "name" FROM "sqlite_master" ORDER BY "type", "name";""");
	}

	/// <summary>
	/// SQL を実行して、最初の列の文字列を返します。
	/// </summary>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>最初の列の値。</returns>
	private async Task<string[]> QueryAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		await using var reader = await cmd.ExecuteReaderAsync();
		var values = new List<string>();
		while (await reader.ReadAsync()) {
			values.Add(reader.GetString(0));
		}
		return [.. values];
	}
}