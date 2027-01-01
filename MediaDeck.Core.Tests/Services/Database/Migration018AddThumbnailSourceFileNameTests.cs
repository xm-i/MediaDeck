using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration018AddThumbnailSourceFileName"/> の単体テスト。
/// </summary>
public sealed class Migration018AddThumbnailSourceFileNameTests : IDisposable {
	private const string ColumnsSql = """SELECT "name" || '|' || "type" || '|' || "notnull" || '|' || ifnull("dflt_value", '') FROM pragma_table_info('MediaItems');""";
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration018AddThumbnailSourceFileNameTests() {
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
	/// バージョン 17 までの DB に列だけが追加され、定義が新しく作った DB と一致し、
	/// 既存のアイテムは元の画像なし（<c>null</c>）で残り、再実行しても記録した値が消えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_MatchesEnsureCreated_AndKeepsExistingRows() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();
		var expectedColumns = await this.QueryAsync(ColumnsSql);
		expectedColumns.ShouldContain("ThumbnailSourceFileName|TEXT|0|");
		db.MediaItems.Add(TestMediaItems.Create(1, configure: x => x.ThumbnailFileName = @"ab\thumb.webp"));
		await db.SaveChangesAsync();
		await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "MediaItems" DROP COLUMN "ThumbnailSourceFileName";""");
		var expectedObjects = await this.ReadSchemaObjectsAsync();

		await ApplyAsync();

		(await this.QueryAsync(ColumnsSql)).ShouldBe(expectedColumns, ignoreOrder: true);
		(await this.ReadSchemaObjectsAsync()).ShouldBe(expectedObjects);
		var saved = await db.MediaItems.AsNoTracking().SingleAsync();
		(saved.ThumbnailFileName, saved.ThumbnailSourceFileName).ShouldBe((@"ab\thumb.webp", null));

		await db.MediaItems.ExecuteUpdateAsync(s => s.SetProperty(x => x.ThumbnailSourceFileName, @"cd\source.png"));
		await ApplyAsync();
		(await db.MediaItems.AsNoTracking().SingleAsync()).ThumbnailSourceFileName.ShouldBe(@"cd\source.png");

		async Task ApplyAsync() {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration018AddThumbnailSourceFileName().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 18 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration018() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(18);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration018AddThumbnailSourceFileName && x.TargetVersion == 18);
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