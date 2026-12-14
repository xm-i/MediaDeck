using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルに知覚ハッシュ（<c>PerceptualHash</c>, <c>PerceptualHashUpdatedTime</c>）のカラムを追加するマイグレーション（バージョン 8）。
/// 値は重複検出で「類似」を選んだときに計算するため、ここでは空のままです。
/// </summary>
public sealed class Migration008AddPerceptualHash : IDatabaseMigration {
	/// <summary>追加するカラムと、その追加 SQL</summary>
	private static readonly (string Name, string Sql)[] Columns = [
		("PerceptualHash", """ALTER TABLE "MediaItems" ADD COLUMN "PerceptualHash" INTEGER NULL;"""),
		("PerceptualHashUpdatedTime", """ALTER TABLE "MediaItems" ADD COLUMN "PerceptualHashUpdatedTime" TEXT NULL;"""),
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
			return "MediaItems テーブルへ知覚ハッシュのカラム（PerceptualHash, PerceptualHashUpdatedTime）を追加";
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

		foreach (var (name, sql) in Columns) {
			if (!await HasColumnAsync(connection, transaction, name, cancellationToken).ConfigureAwait(false)) {
				await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// <c>MediaItems</c> テーブルに指定したカラムがあるかを取得します。
	/// </summary>
	private static async Task<bool> HasColumnAsync(DbConnection connection, DbTransaction? transaction, string columnName, CancellationToken cancellationToken) {
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """PRAGMA table_info("MediaItems");""";
		cmd.Transaction = transaction;
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			if (reader["name"] is string name && string.Equals(name, columnName, StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
		}
		return false;
	}
}