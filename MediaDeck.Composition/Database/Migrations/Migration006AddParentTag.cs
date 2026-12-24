using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>Tags</c> テーブルに親タグ（<c>ParentTagId</c>）のカラムとインデックスを追加するマイグレーション（バージョン 6）。
/// 既存のタグはすべて親を持たない状態になります。
/// </summary>
public sealed class Migration006AddParentTag : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 6;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "Tags テーブルへ親タグカラム（ParentTagId）とインデックス（IX_Tags_ParentTagId）を追加";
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

		if (!await HasParentTagColumnAsync(connection, transaction, cancellationToken).ConfigureAwait(false)) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "Tags" ADD COLUMN "ParentTagId" INTEGER NULL REFERENCES "Tags" ("TagId") ON DELETE SET NULL;""",
				cancellationToken).ConfigureAwait(false);
		}
		await dbContext.Database.ExecuteSqlRawAsync(
			"""CREATE INDEX IF NOT EXISTS "IX_Tags_ParentTagId" ON "Tags" ("ParentTagId");""",
			cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// <c>Tags</c> テーブルに <c>ParentTagId</c> カラムがあるかを取得します。
	/// </summary>
	private static async Task<bool> HasParentTagColumnAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken) {
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """PRAGMA table_info("Tags");""";
		cmd.Transaction = transaction;
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			if (reader["name"] is string name && string.Equals(name, "ParentTagId", StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
		}
		return false;
	}
}