using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルに、サムネイルに指定した元の画像の相対パス（<c>ThumbnailSourceFileName</c>）カラムを追加するマイグレーション（バージョン 18）。
/// 既存のアイテムは元の画像を残していないため、<c>NULL</c> にします。
/// </summary>
public sealed class Migration018AddThumbnailSourceFileName : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 18;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルにサムネイルに指定した元の画像の相対パス（ThumbnailSourceFileName）カラムを追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		var connection = dbContext.Database.GetDbConnection();
		if (connection.State != ConnectionState.Open) {
			await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		}

		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'ThumbnailSourceFileName';""";
		cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
		var columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		if (columnCount > 0) {
			return;
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""ALTER TABLE "MediaItems" ADD COLUMN "ThumbnailSourceFileName" TEXT COLLATE "NOCASE" NULL;""",
			cancellationToken).ConfigureAwait(false);
	}
}