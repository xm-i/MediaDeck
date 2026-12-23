using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>VideoFiles</c> テーブルに再生をやめた位置（<c>ResumeTime</c>）カラムを追加するマイグレーション（バージョン 12）。
/// 既存の行はまだ再生していないものとして <c>null</c> のままにします。
/// </summary>
public sealed class Migration012AddVideoResumeTime : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 12;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "VideoFiles テーブルへ再生をやめた位置（ResumeTime）カラムを追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		var connection = dbContext.Database.GetDbConnection();
		if (connection.State != ConnectionState.Open) {
			await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		}

		long columnCount;
		await using (var cmd = connection.CreateCommand()) {
			cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('VideoFiles') WHERE "name" = 'ResumeTime';""";
			cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
			columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		}

		if (columnCount == 0) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "VideoFiles" ADD COLUMN "ResumeTime" REAL NULL;""",
				cancellationToken).ConfigureAwait(false);
		}
	}
}