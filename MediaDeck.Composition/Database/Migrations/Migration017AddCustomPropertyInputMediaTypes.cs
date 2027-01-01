using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>CustomProperties</c> テーブルに、値がなくても入力欄を表示するメディアの種類（<c>InputMediaTypes</c>）カラムを追加するマイグレーション（バージョン 17）。
/// 既存のカスタムプロパティは、どの種類も選んでいない（値があるときだけ入力欄を表示する）ものとして残します。
/// </summary>
public sealed class Migration017AddCustomPropertyInputMediaTypes : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 17;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "CustomProperties テーブルに入力欄をいつも表示するメディアの種類（InputMediaTypes）カラムを追加";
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
		cmd.CommandText = """SELECT COUNT(*) FROM pragma_table_info('CustomProperties') WHERE "name" = 'InputMediaTypes';""";
		cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
		var columnCount = (long)(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) ?? 0L);
		if (columnCount > 0) {
			return;
		}

		await dbContext.Database.ExecuteSqlRawAsync(
			"""ALTER TABLE "CustomProperties" ADD COLUMN "InputMediaTypes" INTEGER NOT NULL DEFAULT 0;""",
			cancellationToken).ConfigureAwait(false);
	}
}