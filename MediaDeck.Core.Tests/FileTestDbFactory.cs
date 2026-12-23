using MediaDeck.Composition.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用の、ファイルの SQLite データベースのファクトリ。閉じたあとにファイルを動かせるよう、接続は使い回しません。
/// </summary>
/// <param name="databaseFilePath">データベースファイルのパス。</param>
public sealed class FileTestDbFactory(string databaseFilePath) : IDbContextFactory<MediaDeckDbContext> {
	private readonly DbContextOptions<MediaDeckDbContext> _options = new DbContextOptionsBuilder<MediaDeckDbContext>()
		.UseSqlite(new SqliteConnectionStringBuilder { DataSource = databaseFilePath, Pooling = false }.ConnectionString)
		.Options;

	/// <inheritdoc />
	public MediaDeckDbContext CreateDbContext() {
		return new MediaDeckDbContext(this._options);
	}
}