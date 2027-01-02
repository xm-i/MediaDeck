using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>CustomProperties</c> テーブルに、値を入れられないようにしたメディアの種類（<c>UnavailableMediaTypes</c>）カラムを追加するマイグレーション（バージョン 19）。
/// 既存のカスタムプロパティは、これまでどおりすべての種類で使えるものとして残します。
/// </summary>
public sealed class Migration019AddCustomPropertyUnavailableMediaTypes : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 19;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "CustomProperties テーブルに値を入れられないようにしたメディアの種類（UnavailableMediaTypes）カラムを追加";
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
		cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('CustomProperties') WHERE "name" = 'UnavailableMediaTypes';""";
		cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
		var columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		if (columnCount > 0) {
			return;
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""ALTER TABLE "CustomProperties" ADD COLUMN "UnavailableMediaTypes" INTEGER NOT NULL DEFAULT 0;""",
			cancellationToken).ConfigureAwait(false);
	}
}