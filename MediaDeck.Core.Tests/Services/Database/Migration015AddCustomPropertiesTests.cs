using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration015AddCustomProperties"/> の単体テスト。
/// </summary>
public sealed class Migration015AddCustomPropertiesTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration015AddCustomPropertiesTests() {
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
	/// バージョン 14 までの DB に 3 つのテーブルが追加され、定義が新しく作った DB と一致し、
	/// 既存のファイルが残り、再実行しても入れた値が消えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_MatchesEnsureCreated_AndKeepsExistingRows() {
		await using var db = new MediaDeckDbContext(this._options);
		await db.Database.EnsureCreatedAsync();
		// バージョン 17 と 19 で足した列を除いて、バージョン 15 の定義に戻す
		await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "CustomProperties" DROP COLUMN "InputMediaTypes"; ALTER TABLE "CustomProperties" DROP COLUMN "UnavailableMediaTypes";""");
		var expectedSql = await this.ReadSqlAsync();
		// 3 つのテーブルと 4 つのインデックス
		expectedSql.Length.ShouldBe(7);
		db.MediaItems.Add(TestMediaItems.Create(1));
		await db.SaveChangesAsync();
		await db.Database.ExecuteSqlRawAsync("""DROP TABLE "MediaItemCustomProperties"; DROP TABLE "CustomPropertyChoices"; DROP TABLE "CustomProperties";""");

		await ApplyAsync();

		(await this.ReadSqlAsync()).ShouldBe(expectedSql);
		(await db.MediaItems.CountAsync()).ShouldBe(1);
		await new Migration017AddCustomPropertyInputMediaTypes().ApplyAsync(db);
		await new Migration019AddCustomPropertyUnavailableMediaTypes().ApplyAsync(db);
		var property = new CustomProperty {
			PropertyName = "用途",
			ValueType = CustomPropertyValueType.Choice,
			Choices = [new CustomPropertyChoice { ChoiceName = "壁紙" }],
			MediaItemCustomProperties = [],
		};
		db.CustomProperties.Add(property);
		await db.SaveChangesAsync();
		db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
			MediaItemId = 1,
			CustomPropertyId = property.CustomPropertyId,
			CustomPropertyChoiceId = property.Choices.Single().CustomPropertyChoiceId,
		});
		await db.SaveChangesAsync();
		await ApplyAsync();
		(await db.MediaItemCustomProperties.CountAsync()).ShouldBe(1);

		// 登録を削除したファイルの値は一緒に消え、プロパティと選択肢は残る
		await db.MediaItems.ExecuteDeleteAsync();
		(await db.MediaItemCustomProperties.CountAsync()).ShouldBe(0);
		(await db.CustomPropertyChoices.CountAsync()).ShouldBe(1);

		async Task ApplyAsync() {
			// アプリと同じく、トランザクションの中で適用する
			await using var transaction = await db.Database.BeginTransactionAsync();
			await new Migration015AddCustomProperties().ApplyAsync(db);
			await transaction.CommitAsync();
		}
	}

	/// <summary>
	/// レジストリにバージョン 15 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration015() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(15);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration015AddCustomProperties && x.TargetVersion == 15);
	}

	/// <summary>
	/// カスタムプロパティのテーブルとインデックスの定義を、空白の違いを除いて読み込みます。
	/// </summary>
	/// <returns>定義の一覧。</returns>
	private async Task<string[]> ReadSqlAsync() {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = """
			SELECT "sql" FROM "sqlite_master"
			WHERE "tbl_name" IN ('CustomProperties', 'CustomPropertyChoices', 'MediaItemCustomProperties') AND "sql" IS NOT NULL
			ORDER BY "name";
			""";
		await using var reader = await cmd.ExecuteReaderAsync();
		var values = new List<string>();
		while (await reader.ReadAsync()) {
			values.Add(string.Join(' ', reader.GetString(0).Replace("IF NOT EXISTS ", string.Empty).Replace(")", " )").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
		}
		return [.. values];
	}
}