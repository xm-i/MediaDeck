using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// メディアアイテムを DB から削除したとき、付いていたタグの使用回数をメモリ上のタグにも反映するクラス。
/// </summary>
/// <param name="tagsManager">タグマネージャー。</param>
/// <param name="uiDispatcher">タグの値は画面が直接参照するため、更新に使う UI スレッドのディスパッチャー。</param>
/// <param name="logger">ロガー。</param>
[Inject(InjectServiceLifetime.Singleton)]
public class TagUsageCountUpdater(ITagsManager tagsManager, IUiDispatcher uiDispatcher, ILogger<TagUsageCountUpdater> logger) {
	/// <summary>一度の問い合わせで確認するメディアアイテムの件数。</summary>
	private const int QueryChunkSize = 500;

	/// <summary>
	/// 削除するメディアアイテムに付いているタグの数を数えます。削除と同じトランザクションの中で、削除する前に呼び出します。
	/// </summary>
	/// <param name="db">DB コンテキスト。</param>
	/// <param name="mediaItemIds">削除するメディアアイテムの ID 一覧。</param>
	/// <param name="ct">キャンセルトークン。</param>
	/// <returns>タグ ID ごとの件数。</returns>
	public static async Task<Dictionary<int, int>> CountAsync(MediaDeckDbContext db, IEnumerable<long> mediaItemIds, CancellationToken ct) {
		var counts = new Dictionary<int, int>();
		foreach (var chunk in mediaItemIds.Chunk(QueryChunkSize)) {
			var chunkCounts = await db.MediaItemTags
				.Where(x => chunk.Contains(x.MediaItemId))
				.GroupBy(x => x.TagId)
				.Select(x => new { TagId = x.Key, Count = x.Count() })
				.ToListAsync(ct)
				.ConfigureAwait(false);
			foreach (var item in chunkCounts) {
				counts[item.TagId] = counts.GetValueOrDefault(item.TagId) + item.Count;
			}
		}
		return counts;
	}

	/// <summary>
	/// 削除が確定したあとに、タグの使用回数を減らします。
	/// 削除そのものは終わっているため、反映に失敗しても例外は投げず、ログに残します。
	/// </summary>
	/// <param name="removedCounts">タグ ID ごとの、外れた件数。</param>
	/// <returns>タスク。</returns>
	public async Task SubtractAsync(IReadOnlyDictionary<int, int> removedCounts) {
		if (removedCounts.Count == 0) {
			return;
		}
		try {
			await uiDispatcher.RunAsync(() => tagsManager.SubtractUsageCounts(removedCounts)).ConfigureAwait(false);
		} catch (Exception ex) {
			logger.LogError(ex, "タグの使用回数を更新できませんでした。");
		}
	}
}