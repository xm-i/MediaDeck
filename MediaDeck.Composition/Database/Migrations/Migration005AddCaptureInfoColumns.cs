using System.Data;
using System.Data.Common;
using System.Text.Json;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// <c>MediaItems</c> テーブルに撮影情報（撮影日時・カメラ・レンズ）のカラムを追加し、
/// 登録済みのメタデータ（JSON カラム）から値を埋めるマイグレーション（バージョン 5）。ファイルは読み直しません。
/// </summary>
public sealed class Migration005AddCaptureInfoColumns : IDatabaseMigration {
	private static readonly (string Name, string Sql)[] Columns = [
		("TakenTime", """ALTER TABLE "MediaItems" ADD COLUMN "TakenTime" TEXT NULL;"""),
		("CameraMake", """ALTER TABLE "MediaItems" ADD COLUMN "CameraMake" TEXT NULL;"""),
		("CameraModel", """ALTER TABLE "MediaItems" ADD COLUMN "CameraModel" TEXT NULL;"""),
		("LensModel", """ALTER TABLE "MediaItems" ADD COLUMN "LensModel" TEXT NULL;"""),
	];

	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 5;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "MediaItems テーブルへ撮影情報カラム（TakenTime, CameraMake, CameraModel, LensModel）を追加し、既存のメタデータから値を埋める";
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

		var existingColumns = await GetColumnNamesAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
		foreach (var (name, sql) in Columns) {
			if (!existingColumns.Contains(name)) {
				await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);
			}
		}

		var targets = await ReadTargetsAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
		foreach (var (id, info) in targets) {
			await dbContext.MediaItems
				.Where(m => m.MediaItemId == id)
				.ExecuteUpdateAsync(s => s
					.SetProperty(m => m.TakenTime, info.TakenTime)
					.SetProperty(m => m.CameraMake, info.CameraMake)
					.SetProperty(m => m.CameraModel, info.CameraModel)
					.SetProperty(m => m.LensModel, info.LensModel),
					cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// <c>MediaItems</c> テーブルのカラム名一覧を取得します。
	/// </summary>
	private static async Task<HashSet<string>> GetColumnNamesAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken) {
		var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """PRAGMA table_info("MediaItems");""";
		cmd.Transaction = transaction;
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			if (reader["name"] is string name) {
				result.Add(name);
			}
		}
		return result;
	}

	/// <summary>
	/// メタデータを持つ画像・動画を読み、撮影情報が 1 つでも取れたものだけを返します。
	/// </summary>
	private static async Task<List<(long Id, MediaCaptureInfo Info)>> ReadTargetsAsync(DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken) {
		var targets = new List<(long, MediaCaptureInfo)>();
		await using var cmd = connection.CreateCommand();
		cmd.CommandText = """SELECT "MediaItemId", "MediaType", "Metadata" FROM "MediaItems" WHERE "Metadata" IS NOT NULL AND "MediaType" IN (@image, @video);""";
		cmd.Transaction = transaction;
		AddParameter(cmd, "@image", (int)MediaType.Image);
		AddParameter(cmd, "@video", (int)MediaType.Video);
		await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {
			var id = reader.GetInt64(0);
			var mediaType = (MediaType)reader.GetInt32(1);
			var info = MediaCaptureInfoReader.Read(mediaType, ParseEntries(reader.GetString(2)));
			if (info != MediaCaptureInfoReader.Empty) {
				targets.Add((id, info));
			}
		}
		return targets;
	}

	/// <summary>
	/// コマンドにパラメーターを追加します。
	/// </summary>
	private static void AddParameter(DbCommand cmd, string name, int value) {
		var parameter = cmd.CreateParameter();
		parameter.ParameterName = name;
		parameter.Value = value;
		cmd.Parameters.Add(parameter);
	}

	/// <summary>
	/// メタデータ JSON（<c>{"Entries":[{"Key":..,"Value":..}]}</c>）からエントリを取り出します。壊れた JSON は無視します。
	/// </summary>
	private static List<MediaMetadataEntry> ParseEntries(string json) {
		var entries = new List<MediaMetadataEntry>();
		try {
			using var document = JsonDocument.Parse(json);
			if (document.RootElement.ValueKind != JsonValueKind.Object
				|| !document.RootElement.TryGetProperty("Entries", out var array)
				|| array.ValueKind != JsonValueKind.Array) {
				return entries;
			}
			using var elements = array.EnumerateArray();
			foreach (var element in elements) {
				if (element.ValueKind == JsonValueKind.Object
					&& element.TryGetProperty("Key", out var key) && key.ValueKind == JsonValueKind.String
					&& element.TryGetProperty("Value", out var value) && value.ValueKind == JsonValueKind.String) {
					entries.Add(new MediaMetadataEntry { Key = key.GetString()!, Value = value.GetString()! });
				}
			}
		} catch (JsonException) {
			// 読めないメタデータは撮影情報なしとして扱う
		}
		return entries;
	}
}