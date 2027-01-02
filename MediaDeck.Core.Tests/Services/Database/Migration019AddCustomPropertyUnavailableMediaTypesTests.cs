using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration019AddCustomPropertyUnavailableMediaTypes"/> の単体テスト。
/// </summary>
public sealed class Migration019AddCustomPropertyUnavailableMediaTypesTests : IDisposable {
	private const string ColumnsSql = """SELECT "name" || '|' || "type" || '|' || "notnull" || '|' || ifnull("dflt_value", '') FROM pragma_table_info('CustomProperties');""";
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration019AddCustomPropertyUnavailableMediaTypesTests() {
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
	/// バージョン 18 までの DB に列だけが追加され、定義が新しく作った DB と一致し、
	/// 既存のプロパティ・選択肢・ファイルの値はそのまま残ってすべての種類で使える状態になり、再実行しても外した種類が消えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_MatchesEnsureCreated_AndKeepsExistingRows() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();
		var expectedColumns = await this.QueryAsync(ColumnsSql);
		expectedColumns.ShouldContain("UnavailableMediaTypes|INTEGER|1|0");
		var property = new CustomProperty {
			PropertyName = "用途",
			ValueType = CustomPropertyValueType.Choice,
			SortOrder = 3,
			Choices = [new CustomPropertyChoice { ChoiceName = "壁紙" }],
			MediaItemCustomProperties = [],
		};
		db.MediaItems.Add(TestMediaItems.Create(1));
		db.CustomProperties.Add(property);
		await db.SaveChangesAsync();
		db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
			MediaItemId = 1,
			CustomPropertyId = property.CustomPropertyId,
			CustomPropertyChoiceId = property.Choices.Single().CustomPropertyChoiceId,
		});
		await db.SaveChangesAsync();
		await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "CustomProperties" DROP COLUMN "UnavailableMediaTypes";""");
		var expectedObjects = await this.ReadSchemaObjectsAsync();

		await ApplyAsync();

		(await this.QueryAsync(ColumnsSql)).ShouldBe(expectedColumns, ignoreOrder: true);
		(await this.ReadSchemaObjectsAsync()).ShouldBe(expectedObjects);
		var saved = await db.CustomProperties.AsNoTracking().SingleAsync();
		(saved.PropertyName, saved.ValueType, saved.SortOrder, saved.UnavailableMediaTypes).ShouldBe(("用途", CustomPropertyValueType.Choice, 3, CustomPropertyMediaTypes.None));
		(await db.CustomPropertyChoices.CountAsync()).ShouldBe(1);
		(await db.MediaItemCustomProperties.CountAsync()).ShouldBe(1);

		var unavailable = CustomPropertyMediaTypes.Video | CustomPropertyMediaTypes.Pdf;
		await db.CustomProperties.ExecuteUpdateAsync(s => s.SetProperty(x => x.UnavailableMediaTypes, unavailable));
		(await this.QueryAsync("""SELECT CAST("UnavailableMediaTypes" AS TEXT) FROM "CustomProperties";""")).ShouldBe(["6"]);
		await ApplyAsync();
		(await db.CustomProperties.AsNoTracking().SingleAsync()).UnavailableMediaTypes.ShouldBe(unavailable);

		async Task ApplyAsync() {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration019AddCustomPropertyUnavailableMediaTypes().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 19 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration019() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(19);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration019AddCustomPropertyUnavailableMediaTypes && x.TargetVersion == 19);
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