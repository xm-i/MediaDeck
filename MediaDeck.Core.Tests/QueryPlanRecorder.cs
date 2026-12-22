using System.Data.Common;
using MediaDeck.Composition.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MediaDeck.Core.Tests;

/// <summary>
/// 実行された読み取りクエリの実行計画（<c>EXPLAIN QUERY PLAN</c> の内容）を記録するテスト用のヘルパーです。
/// 空のインメモリデータベースを使い、インデックスが使われる形のクエリかどうかを確認します。
/// </summary>
public sealed class QueryPlanRecorder : DbCommandInterceptor, IDisposable {
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _options;
	private readonly bool _isRecording;

	/// <summary>
	/// 空のデータベースを作成し、記録を始めます。
	/// </summary>
	public QueryPlanRecorder() {
		this._connection = new SqliteConnection("Data Source=:memory:");
		this._connection.Open();
		this._options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.AddInterceptors(this)
			.Options;
		using var db = this.CreateDbContext();
		db.Database.EnsureCreated();
		this._isRecording = true;
	}

	/// <summary>
	/// 記録した実行計画の各行
	/// </summary>
	public List<string> Plans {
		get;
	} = [];

	/// <summary>
	/// 記録対象の DbContext を生成します。
	/// </summary>
	/// <returns>生成した DbContext</returns>
	public MediaDeckDbContext CreateDbContext() {
		return new MediaDeckDbContext(this._options);
	}

	/// <inheritdoc />
	public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) {
		if (this._isRecording) {
			this.Record(command);
		}
		return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._connection.Dispose();
	}

	/// <summary>
	/// 実行しようとしているコマンドの実行計画を取得して記録します。
	/// </summary>
	/// <param name="command">対象のコマンド</param>
	private void Record(DbCommand command) {
		using var explain = this._connection.CreateCommand();
		explain.CommandText = $"EXPLAIN QUERY PLAN {command.CommandText}";
		foreach (DbParameter parameter in command.Parameters) {
			explain.Parameters.AddWithValue(parameter.ParameterName, parameter.Value ?? DBNull.Value);
		}
		using var reader = explain.ExecuteReader();
		while (reader.Read()) {
			this.Plans.Add(reader.GetString(3));
		}
	}
}