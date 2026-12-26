using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用のメディアのレコードを作るヘルパー。
/// </summary>
internal static class TestMediaItems {
	/// <summary>
	/// SQLite の変数の上限（32,766 個）を超える件数。ID の一覧を分けずに問い合わせると失敗する。
	/// </summary>
	public const int OverSqliteVariableLimit = 33_000;

	/// <summary>
	/// 必須項目だけを埋めたメディアのレコードを作ります。
	/// </summary>
	/// <param name="id">メディアの ID</param>
	/// <param name="filePath">ファイルパス（省略時は ID から作る）</param>
	/// <param name="mediaType">メディア種別</param>
	/// <param name="configure">追加の設定</param>
	/// <returns>メディアのレコード</returns>
	public static MediaItem Create(long id, string? filePath = null, MediaType mediaType = MediaType.Image, Action<MediaItem>? configure = null) {
		var path = filePath ?? $"/media/{id}.jpg";
		var item = new MediaItem {
			MediaItemId = id,
			MediaType = mediaType,
			FilePath = path,
			DirectoryPath = Path.GetDirectoryName(path) ?? string.Empty,
			Description = string.Empty,
			IsUnderFolderGroup = false,
			IsExists = true,
		};
		configure?.Invoke(item);
		return item;
	}

	/// <summary>
	/// メディアのレコードをデータベースへ保存します。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ</param>
	/// <param name="items">保存するレコード</param>
	/// <returns>完了を表すタスク</returns>
	public static async Task SeedAsync(SqliteTestDbFactory dbFactory, params MediaItem[] items) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(items);
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// 登録済みのメディアを開いた記録を、渡した順にデータベースへ保存し、最後に開いた日時も合わせます。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ</param>
	/// <param name="views">開いたメディアの ID と日時</param>
	/// <returns>完了を表すタスク</returns>
	public static async Task SeedViewsAsync(SqliteTestDbFactory dbFactory, params (long Id, DateTime ViewedTime)[] views) {
		await using var db = await dbFactory.CreateDbContextAsync();
		foreach (var group in views.GroupBy(x => x.Id)) {
			var item = await db.MediaItems.SingleAsync(x => x.MediaItemId == group.Key);
			item.LastViewedTime = group.Max(x => x.ViewedTime);
		}
		db.MediaItemViewHistories.AddRange(views.Select(x => new MediaItemViewHistory {
			MediaItemId = x.Id,
			ViewedTime = x.ViewedTime,
			ViewSource = MediaViewSource.DetailViewer
		}));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// <see cref="OverSqliteVariableLimit"/> 件のメディアのレコードをデータベースへ保存します。
	/// </summary>
	/// <param name="dbFactory">データベースファクトリ</param>
	/// <returns>保存したメディアの ID（1 からの連番）</returns>
	public static async Task<long[]> SeedOverSqliteVariableLimitAsync(SqliteTestDbFactory dbFactory) {
		// 1 件ずつ登録すると時間がかかるため、1 件目を登録し、残りは ID とパスだけを変えて SQL でまとめて複製する
		await SeedAsync(dbFactory, Create(1));
		await using var db = await dbFactory.CreateDbContextAsync();
		var columns = await db.Database.SqlQuery<string>($"SELECT name AS Value FROM pragma_table_info('MediaItems')").ToArrayAsync();
		var values = columns.Select(x => x switch {
			nameof(MediaItem.MediaItemId) => "n.id",
			nameof(MediaItem.FilePath) => "'/media/' || n.id || '.jpg'",
			_ => $"source.\"{x}\"",
		});
		var sql = $"""
			WITH RECURSIVE n(id) AS (SELECT 2 UNION ALL SELECT id + 1 FROM n WHERE id < {OverSqliteVariableLimit})
			INSERT INTO MediaItems ({string.Join(", ", columns.Select(x => $"\"{x}\""))})
			SELECT {string.Join(", ", values)} FROM n CROSS JOIN MediaItems AS source WHERE source.MediaItemId = 1
			""";
		await db.Database.ExecuteSqlRawAsync(sql);
		return await db.MediaItems.Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}
}