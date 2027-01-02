using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルにクラウドのみ（<c>IsCloudOnly</c>）カラムを追加するマイグレーション（バージョン 20）。
/// 既存のファイルは、すべて PC にあるものとして残し、起動後のファイル状態の確認で実際の状態に合わせます。
/// </summary>
public sealed class Migration020AddCloudOnly : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 20;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルにクラウドのみ（IsCloudOnly）カラムを追加";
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
		cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'IsCloudOnly';""";
		cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
		var columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		if (columnCount > 0) {
			return;
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""ALTER TABLE "MediaItems" ADD COLUMN "IsCloudOnly" INTEGER NOT NULL DEFAULT 0;""",
			cancellationToken).ConfigureAwait(false);
	}
}