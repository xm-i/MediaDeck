using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="MediaItemMetadataReader"/> の単体テスト。
/// </summary>
public sealed class MediaItemMetadataReaderTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 指定したファイルのメタデータだけを並び順どおりに読み込み、メタデータがない場合や登録されていない場合は null になることを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_ReturnsMetadataOfSpecifiedItem() {
		var metadata = new MediaMetadata {
			Entries = [
				new() { Key = "Exif/Model", Value = "A" },
				new() { Key = "Exif/Make", Value = "B" }
			]
		};
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(CreateItem(1, metadata), CreateItem(2, null));
			await db.SaveChangesAsync();
		}
		var reader = new MediaItemMetadataReader(this._dbFactory);

		(await reader.ReadAsync(1))!.Entries.Select(x => (x.Key, x.Value)).ShouldBe([("Exif/Model", "A"), ("Exif/Make", "B")]);
		(await reader.ReadAsync(2)).ShouldBeNull();
		(await reader.ReadAsync(3)).ShouldBeNull();
	}

	/// <summary>
	/// メディアアイテムを作成します。
	/// </summary>
	/// <param name="id">ID</param>
	/// <param name="metadata">メタデータ</param>
	/// <returns>メディアアイテム</returns>
	private static MediaItem CreateItem(long id, MediaMetadata? metadata) {
		return new MediaItem {
			MediaItemId = id,
			MediaType = MediaType.Image,
			DirectoryPath = "/photos",
			FilePath = $"/photos/{id}.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Metadata = metadata
		};
	}
}