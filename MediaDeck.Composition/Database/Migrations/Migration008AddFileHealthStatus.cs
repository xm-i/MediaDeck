using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルにファイル読み取り状態（<c>HealthStatus</c>, <c>ErrorMessage</c>）カラムを追加するマイグレーション（バージョン 8）。
/// </summary>
public sealed class Migration008AddFileHealthStatus : IDatabaseMigration {
	private static readonly (string Name, string Sql)[] Columns = [
		("HealthStatus", """ALTER TABLE "MediaItems" ADD COLUMN "HealthStatus" INTEGER NOT NULL DEFAULT 0;"""),
		("ErrorMessage", """ALTER TABLE "MediaItems" ADD COLUMN "ErrorMessage" TEXT NULL;"""),
	];

	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 8;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルへファイル読み取り状態（HealthStatus, ErrorMessage）カラムを追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		var connection = dbContext.Database.GetDbConnection();
		if (connection.State != ConnectionState.Open) {
			await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		}
		var transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();

		var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		await using (var cmd = connection.CreateCommand()) {
			cmd.CommandText = """PRAGMA table_info("MediaItems");""";
			cmd.Transaction = transaction;
			await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
				if (reader["name"] is string name) {
					existingColumns.Add(name);
				}
			}
		}

		foreach (var (name, sql) in Columns) {
			if (!existingColumns.Contains(name)) {
				await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);
			}
		}
	}
}