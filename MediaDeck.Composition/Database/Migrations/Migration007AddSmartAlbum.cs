using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>Albums</c> テーブルにスマートアルバムの検索条件（<c>SmartSearchConditionJson</c>）のカラムを追加するマイグレーション（バージョン 7）。
/// 既存のアルバムはすべて通常のアルバムのままです。
/// </summary>
public sealed class Migration007AddSmartAlbum : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 7;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "Albums テーブルへスマートアルバムの検索条件カラム（SmartSearchConditionJson）を追加";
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

		if (!await HasSmartSearchConditionColumnAsync(connection, transaction, cancellationToken).ConfigureAwait(false)) {
			await dbContext.Database.ExecuteSqlRawAsync(
				"""ALTER TABLE "Albums" ADD COLUMN "SmartSearchConditionJson" TEXT NULL;""",
				cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// <c>Albums</c> テーブルに <c>SmartSearchConditionJson</c> カラムがあるかを取得します。
	/// </summary>
	private static async Task<bool> HasSmartSearchConditionColumnAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken) {
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """PRAGMA table_info("Albums");""";
		cmd.Transaction = transaction;
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			if (reader["name"] is string name && string.Equals(name, "SmartSearchConditionJson", StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
		}
		return false;
	}
}