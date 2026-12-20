using System.Text.RegularExpressions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="Migration010AddPdfAndArchiveFiles"/> の単体テスト。
/// </summary>
public sealed partial class Migration010AddPdfAndArchiveFilesTests : IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public Migration010AddPdfAndArchiveFilesTests() {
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
	/// <c>PdfFiles</c> と <c>ArchiveFiles</c> がない DB に適用するとテーブルが作られ、
	/// 定義が <c>EnsureCreatedAsync()</c> で作った DB と一致し、再実行しても冪等であることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_CreatesTablesMatchingEnsureCreated_AndIsIdempotent() {
		using var referenceConnection = new SqliteConnection("DataSource=:memory:");
		await referenceConnection.OpenAsync();
		var referenceOptions = new DbContextOptionsBuilder<MediaDeckDbContext>().UseSqlite(referenceConnection).Options;
		await using (var refDb = new MediaDeckDbContext(referenceOptions)) {
			await refDb.Database.EnsureCreatedAsync();
		}

		await using (var db = new MediaDeckDbContext(this._options)) {
			await db.Database.EnsureCreatedAsync();
			await db.Database.ExecuteSqlRawAsync("""DROP TABLE "PdfFiles"; DROP TABLE "ArchiveFiles";""");
		}
		var migration = new Migration010AddPdfAndArchiveFiles();

		await using (var db = new MediaDeckDbContext(this._options)) {
			await migration.ApplyAsync(db);
			// 冪等性チェック: テーブル作成済みでも安全に再実行できること
			await migration.ApplyAsync(db);
		}

		foreach (var table in new[] { "PdfFiles", "ArchiveFiles" }) {
			var expected = NormalizeSql(await QueryTableSqlAsync(referenceConnection, table));
			expected.ShouldNotBeNullOrWhiteSpace();
			NormalizeSql(await QueryTableSqlAsync(this._connection, table)).ShouldBe(expected);
		}
	}

	/// <summary>
	/// 作ったテーブルの行が、メディアアイテムを削除すると一緒に削除されることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAsync_RowsAreDeletedWithMediaItem() {
		await using (var db = new MediaDeckDbContext(this._options)) {
			await db.Database.EnsureCreatedAsync();
			await db.Database.ExecuteSqlRawAsync("""DROP TABLE "PdfFiles"; DROP TABLE "ArchiveFiles";""");
			await new Migration010AddPdfAndArchiveFiles().ApplyAsync(db);
		}

		await using (var db = new MediaDeckDbContext(this._options)) {
			db.MediaItems.Add(new MediaItem {
				MediaItemId = 1,
				MediaType = MediaType.Pdf,
				DirectoryPath = @"C:\docs",
				FilePath = @"C:\docs\a.pdf",
				Description = string.Empty,
				IsUnderFolderGroup = false
			});
			await db.SaveChangesAsync();
		}

		await this.ExecuteAsync("""
			PRAGMA foreign_keys = ON;
			INSERT INTO "PdfFiles" ("MediaItemId", "ThumbnailPage") VALUES (1, 3);
			INSERT INTO "ArchiveFiles" ("MediaItemId", "ThumbnailEntry") VALUES (1, 'p001.jpg');
			DELETE FROM "MediaItems" WHERE "MediaItemId" = 1;
			""");

		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "PdfFiles";""")).ShouldBe(0L);
		(await this.QueryScalarAsync("""SELECT COUNT(*) FROM "ArchiveFiles";""")).ShouldBe(0L);
	}

	/// <summary>
	/// レジストリにバージョン 10 として登録されていることを検証します。
	/// </summary>
	[Fact]
	public void Registry_IncludesMigration010() {
		DatabaseMigrationRegistry.LatestVersion.ShouldBeGreaterThanOrEqualTo(10);
		DatabaseMigrationRegistry.Migrations.ShouldContain(x => x is Migration010AddPdfAndArchiveFiles && x.TargetVersion == 10);
	}

	/// <summary>
	/// 空白・改行の違いを無視して比較できるよう、連続する空白を 1 つにまとめます。
	/// </summary>
	/// <param name="sql">SQL。</param>
	/// <returns>まとめた SQL。null の場合は null。</returns>
	private static string? NormalizeSql(string? sql) {
		return sql is null ? null : WhitespaceRegex().Replace(sql, " ").Trim();
	}

	/// <summary>
	/// 連続する空白文字に一致する正規表現を返します。
	/// </summary>
	/// <returns>連続する空白文字に一致する正規表現。</returns>
	[GeneratedRegex(@"\s+")]
	private static partial Regex WhitespaceRegex();

	/// <summary>
	/// <c>sqlite_master</c> からテーブルの定義 SQL を取得します。
	/// </summary>
	/// <param name="connection">接続。</param>
	/// <param name="tableName">テーブル名。</param>
	/// <returns>定義 SQL。テーブルがない場合は null。</returns>
	private static async Task<string?> QueryTableSqlAsync(SqliteConnection connection, string tableName) {
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = $name";
		cmd.Parameters.AddWithValue("$name", tableName);
		return await cmd.ExecuteScalarAsync() as string;
	}

	/// <summary>
	/// SQL を実行します。
	/// </summary>
	/// <param name="sql">実行する SQL。</param>
	private async Task ExecuteAsync(string sql) {
		await using var cmd = this._connection.CreateCommand();
		cmd.CommandText = sql;
		await cmd.ExecuteNonQueryAsync();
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