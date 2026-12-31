using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>PositionNameDetails</c> テーブルと <c>Positions.BoundingBox*</c> 列を削除し、
/// <c>PositionAddresses</c> の主キーを <c>(Latitude, Longitude, SequenceNumber)</c> へ変更するマイグレーション（バージョン 16）。
/// </summary>
public sealed class Migration016UpdatePositionSchema : IDatabaseMigration {
	private static readonly (string ColumnName, string DropSql)[] ObsoletePositionColumns = [
		("BoundingBoxLeft", """ALTER TABLE "Positions" DROP COLUMN "BoundingBoxLeft";"""),
		("BoundingBoxRight", """ALTER TABLE "Positions" DROP COLUMN "BoundingBoxRight";"""),
		("BoundingBoxTop", """ALTER TABLE "Positions" DROP COLUMN "BoundingBoxTop";"""),
		("BoundingBoxBottom", """ALTER TABLE "Positions" DROP COLUMN "BoundingBoxBottom";""")
	];

	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 16;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "PositionNameDetails テーブルと Positions.BoundingBox* 列を削除し、PositionAddresses の主キーを (Latitude, Longitude, SequenceNumber) へ変更";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		await dbContext.Database.ExecuteSqlRawAsync(
			"""DROP TABLE IF EXISTS "PositionNameDetails";""",
			cancellationToken).ConfigureAwait(false);

		var connection = dbContext.Database.GetDbConnection();
		if (connection.State != ConnectionState.Open) {
			await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
		}
		var transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();

		var positionColumns = await ReadTablePrimaryKeysAsync(connection, transaction, "Positions", cancellationToken).ConfigureAwait(false);
		foreach (var (columnName, dropSql) in ObsoletePositionColumns) {
			if (positionColumns.ContainsKey(columnName)) {
				await dbContext.Database.ExecuteSqlRawAsync(dropSql, cancellationToken).ConfigureAwait(false);
			}
		}

		var addressColumns = await ReadTablePrimaryKeysAsync(connection, transaction, "PositionAddresses", cancellationToken).ConfigureAwait(false);
		if (!IsLatestPositionAddressesSchema(addressColumns)) {
			// 旧主キー (Latitude, Longitude, Type) から新主キー (Latitude, Longitude, SequenceNumber) へ作り直す。
			// 既存の PositionAddresses は未使用機能でデータを持たないため、DROP して最新定義で作成し、
			// Positions の住所状態も未取得へ揃える（MediaItems の外部キー参照先である座標行は保持する）。
			await dbContext.Database.ExecuteSqlRawAsync(
				"""
				DROP TABLE IF EXISTS "PositionAddresses";
				UPDATE "Positions" SET "DisplayName" = NULL, "IsAcquired" = 0;
				CREATE TABLE "PositionAddresses" (
					"Latitude" REAL NOT NULL,
					"Longitude" REAL NOT NULL,
					"SequenceNumber" INTEGER NOT NULL,
					"Type" TEXT COLLATE "NOCASE" NOT NULL,
					"Name" TEXT COLLATE "NOCASE" NOT NULL,
					CONSTRAINT "PK_PositionAddresses" PRIMARY KEY ("Latitude", "Longitude", "SequenceNumber"),
					CONSTRAINT "FK_PositionAddresses_Positions_Latitude_Longitude" FOREIGN KEY ("Latitude", "Longitude") REFERENCES "Positions" ("Latitude", "Longitude") ON DELETE CASCADE
				);
				""",
				cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// 指定テーブルの各列名と主キー順（<c>pk</c>）を取得します。テーブルが存在しない場合は空の辞書を返します。
	/// </summary>
	private static async Task<Dictionary<string, int>> ReadTablePrimaryKeysAsync(
		System.Data.Common.DbConnection connection,
		System.Data.Common.DbTransaction? transaction,
		string tableName,
		CancellationToken cancellationToken) {
		var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = $"""PRAGMA table_info("{tableName}");""";
		cmd.Transaction = transaction;
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			if (reader["name"] is string name) {
				result[name] = Convert.ToInt32(reader["pk"], System.Globalization.CultureInfo.InvariantCulture);
			}
		}
		return result;
	}

	/// <summary>
	/// <c>PositionAddresses</c> テーブルが最新定義（主キー: <c>(Latitude, Longitude, SequenceNumber)</c>）か判定します。
	/// </summary>
	private static bool IsLatestPositionAddressesSchema(Dictionary<string, int> columns) {
		return columns.Count == 5
			&& columns.TryGetValue("Latitude", out var latPk) && latPk == 1
			&& columns.TryGetValue("Longitude", out var lonPk) && lonPk == 2
			&& columns.TryGetValue("SequenceNumber", out var seqPk) && seqPk == 3
			&& columns.TryGetValue("Type", out var typePk) && typePk == 0
			&& columns.TryGetValue("Name", out var namePk) && namePk == 0;
	}
}