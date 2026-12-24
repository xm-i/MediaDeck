using MediaDeck.Composition.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用の名前付き共有インメモリ SQLite データベースファクトリ。
/// インスタンスのライフタイム中キープアライブ接続を保持し、複数の <see cref="MediaDeckDbContext"/> 間での読み書きや並行利用を可能にします。
/// </summary>
public sealed class SqliteTestDbFactory : IDbContextFactory<MediaDeckDbContext>, IDisposable {
	private readonly string _connectionString = $"Data Source=MediaDeckTest_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
	private readonly SqliteConnection _keepAliveConnection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// <see cref="SqliteTestDbFactory"/> クラスの新しいインスタンスを初期化し、スキーマを作成します。
	/// </summary>
	public SqliteTestDbFactory() {
		this._keepAliveConnection = new SqliteConnection(this._connectionString);
		this._keepAliveConnection.Open();

		this._options = this.CreateOptions();

		using var db = new MediaDeckDbContext(this._options);
		db.Database.EnsureCreated();
	}

	/// <summary>
	/// 同じテスト用データベースに接続するためのオプションを生成します。接続は <see cref="MediaDeckDbContext"/> ごとに分かれます。
	/// </summary>
	/// <param name="interceptors">実行した SQL の記録などに使うインターセプター</param>
	/// <returns>生成したオプション</returns>
	public DbContextOptions<MediaDeckDbContext> CreateOptions(params IInterceptor[] interceptors) {
		return new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connectionString)
			.AddInterceptors(interceptors)
			.Options;
	}

	/// <summary>
	/// テスト用データベースに接続された <see cref="MediaDeckDbContext"/> を生成します。
	/// </summary>
	/// <returns>新しい <see cref="MediaDeckDbContext"/> インスタンス</returns>
	public MediaDeckDbContext CreateDbContext() {
		return new MediaDeckDbContext(this._options);
	}

	/// <summary>
	/// テスト用データベースに接続された <see cref="MediaDeckDbContext"/> を非同期で生成します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>新しい <see cref="MediaDeckDbContext"/> インスタンス</returns>
	public Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(new MediaDeckDbContext(this._options));
	}

	/// <inheritdoc />
	public void Dispose() {
		this._keepAliveConnection.Dispose();
	}
}