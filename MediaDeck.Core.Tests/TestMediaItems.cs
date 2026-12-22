using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用のメディアのレコードを作るヘルパー。
/// </summary>
internal static class TestMediaItems {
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
}