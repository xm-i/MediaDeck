using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルに大きいサムネイルサイズ用カラムを追加するマイグレーション（バージョン 3）。
/// </summary>
public sealed class Migration003AddLargeThumbnailSize : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 3;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルへ大きいサムネイルサイズ用カラム（LargeThumbnailSize）を追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		var connection = dbContext.Database.GetDbConnection();
		if (connection.State != ConnectionState.Open) {
			await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		}

		var hasColumn = false;
		await using (var cmd = connection.CreateCommand()) {
			cmd.CommandText = """PRAGMA table_info("MediaItems");""";
			cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
			await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
				if (string.Equals(reader["name"] as string, "LargeThumbnailSize", StringComparison.OrdinalIgnoreCase)) {
					hasColumn = true;
					break;
				}
			}
		}

		if (!hasColumn) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "MediaItems" ADD COLUMN "LargeThumbnailSize" INTEGER NULL;""",
				cancellationToken).ConfigureAwait(false);
		}
	}
}