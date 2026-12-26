using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// 開いた履歴のテーブル（<c>MediaItemViewHistories</c>）と、<c>MediaItems</c> テーブルの最終閲覧日時（<c>LastViewedTime</c>）カラムを追加するマイグレーション（バージョン 13）。
/// 既存のファイルはまだ開いていないものとして、履歴は空、最終閲覧日時は <c>null</c> のままにします。
/// </summary>
public sealed class Migration013AddViewHistory : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 13;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "開いた履歴のテーブルと、MediaItems テーブルの最終閲覧日時（LastViewedTime）カラムを追加";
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
			cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('MediaItems') WHERE "name" = 'LastViewedTime';""";
			cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
			columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		}

		if (columnCount == 0) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "MediaItems" ADD COLUMN "LastViewedTime" TEXT NULL;""",
				cancellationToken).ConfigureAwait(false);
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""
			CREATE TABLE IF NOT EXISTS "MediaItemViewHistories" (
				"MediaItemViewHistoryId" INTEGER NOT NULL CONSTRAINT "PK_MediaItemViewHistories" PRIMARY KEY AUTOINCREMENT,
				"MediaItemId" INTEGER NOT NULL,
				"ViewedTime" TEXT NOT NULL,
				"ViewSource" INTEGER NOT NULL,
				CONSTRAINT "FK_MediaItemViewHistories_MediaItems_MediaItemId" FOREIGN KEY ("MediaItemId") REFERENCES "MediaItems" ("MediaItemId") ON DELETE CASCADE
			);
			CREATE INDEX IF NOT EXISTS "IX_MediaItemViewHistories_MediaItemId" ON "MediaItemViewHistories" ("MediaItemId");
			CREATE INDEX IF NOT EXISTS "IX_MediaItemViewHistories_ViewedTime_MediaItemId" ON "MediaItemViewHistories" ("ViewedTime", "MediaItemId");
			""",
			cancellationToken).ConfigureAwait(false);
	}
}