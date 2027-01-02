using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// まとめて付けるタグを、データベースに保存するクラス。
/// </summary>
internal static class TagImportWriter {
	/// <summary>
	/// 保存した内容。
	/// </summary>
	/// <param name="CreatedTags">新しく作ったタグ</param>
	/// <param name="TaggedItemIds">新しくタグが付いたファイルの ID。1 件も付かなかったタグは含まない</param>
	public sealed record Result(IReadOnlyDictionary<TagImportItem, Tag> CreatedTags, IReadOnlyDictionary<TagImportItem, IReadOnlyList<long>> TaggedItemIds);

	/// <summary>
	/// 新しいタグを作り、ファイルにタグを付けます。途中で失敗した場合は、すべて元のままにします。
	/// </summary>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="items">付けるタグ。親タグも含める</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>保存した内容</returns>
	public static async Task<Result> SaveAsync(MediaDeckDbContext db, IReadOnlyCollection<TagImportItem> items, CancellationToken ct) {
		await using var transaction = await db.Database.BeginTransactionAsync(ct);
		var createdTags = await CreateTagsAsync(db, items, ct);
		var taggedItemIds = new Dictionary<TagImportItem, IReadOnlyList<long>>();
		foreach (var item in items) {
			var tagId = item.ExistingTag?.TagId ?? createdTags[item].TagId;
			var ids = await AddRelationsAsync(db, tagId, item.MediaItemIds, ct);
			if (ids.Count > 0) {
				taggedItemIds.Add(item, ids);
			}
		}
		await transaction.CommitAsync(ct);
		return new(createdTags, taggedItemIds);
	}

	/// <summary>
	/// まだないタグを、親子の対応も含めて作ります。
	/// </summary>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="items">付けるタグ</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>作ったタグ</returns>
	private static async Task<Dictionary<TagImportItem, Tag>> CreateTagsAsync(MediaDeckDbContext db, IEnumerable<TagImportItem> items, CancellationToken ct) {
		var createdTags = items
			.Where(x => x.ExistingTag is null)
			.ToDictionary(x => x, x => new Tag {
				TagName = x.TagName,
				Detail = string.Empty,
				TagAliases = [],
				MediaItemTags = []
			});
		db.Tags.AddRange(createdTags.Values);
		await db.SaveChangesAsync(ct);

		// 親の ID は保存するまで決まらないため、親子の対応はあとから付ける
		foreach (var (item, tag) in createdTags) {
			if (item.Parent is { } parent) {
				tag.ParentTagId = parent.ExistingTag?.TagId ?? createdTags[parent].TagId;
			}
		}
		await db.SaveChangesAsync(ct);
		db.ChangeTracker.Clear();
		return createdTags;
	}

	/// <summary>
	/// 登録が残っていて、まだタグが付いていないファイルにだけ、タグを付けます。
	/// </summary>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="tagId">タグの ID</param>
	/// <param name="mediaItemIds">タグを付けるファイルの ID</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>新しくタグが付いたファイルの ID</returns>
	private static async Task<IReadOnlyList<long>> AddRelationsAsync(MediaDeckDbContext db, int tagId, IEnumerable<long> mediaItemIds, CancellationToken ct) {
		var taggedIds = new List<long>();
		foreach (var chunk in mediaItemIds.Chunk(DatabaseQueryLimits.IdChunkSize)) {
			var ids = await db.MediaItems
				.Where(x => chunk.Contains(x.MediaItemId) && !x.MediaItemTags.Any(t => t.TagId == tagId))
				.Select(x => x.MediaItemId)
				.ToArrayAsync(ct);
			db.MediaItemTags.AddRange(ids.Select(x => new MediaItemTag { MediaItemId = x, TagId = tagId }));
			await db.SaveChangesAsync(ct);
			db.ChangeTracker.Clear();
			taggedIds.AddRange(ids);
		}
		return taggedIds;
	}
}