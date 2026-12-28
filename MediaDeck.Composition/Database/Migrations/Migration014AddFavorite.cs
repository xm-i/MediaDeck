using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルにお気に入り（<c>IsFavorite</c>）カラムを追加するマイグレーション（バージョン 14）。
/// 既存のファイルは、すべてお気に入りではないものとして残します。
/// </summary>
public sealed class Migration014AddFavorite : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 14;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルにお気に入り（IsFavorite）カラムを追加";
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
		cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'IsFavorite';""";
		cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
		var columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		if (columnCount > 0) {
			return;
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""ALTER TABLE "MediaItems" ADD COLUMN "IsFavorite" INTEGER NOT NULL DEFAULT 0;""",
			cancellationToken).ConfigureAwait(false);
	}
}