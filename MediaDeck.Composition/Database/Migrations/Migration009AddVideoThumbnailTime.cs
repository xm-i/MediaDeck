using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>VideoFiles</c> テーブルにサムネイルの再生位置（<c>ThumbnailTime</c>）カラムを追加するマイグレーション（バージョン 9）。
/// 既存の行は再生位置が分からないため <c>null</c> のままにします。
/// </summary>
public sealed class Migration009AddVideoThumbnailTime : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 9;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "VideoFiles テーブルへサムネイルの再生位置（ThumbnailTime）カラムを追加";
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
			cmd.CommandText = """PRAGMA table_info("VideoFiles");""";
			cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
			await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
				if (string.Equals(reader["name"] as string, "ThumbnailTime", StringComparison.OrdinalIgnoreCase)) {
					hasColumn = true;
					break;
				}
			}
		}

		if (!hasColumn) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "VideoFiles" ADD COLUMN "ThumbnailTime" REAL NULL;""",
				cancellationToken).ConfigureAwait(false);
		}
	}
}