using MediaDeck.MediaItemTypes.Archive.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchivePageCache"/> の LRU 追い出し・バイト数上限・更新・クリアを検証する単体テスト。
/// </summary>
public sealed class ArchivePageCacheTests {
	/// <summary>
	/// 最大ページ数を超えたときに最も古くアクセスされたページが追い出され、<see cref="ArchivePageCache.TryGet"/> によるアクセスで LRU 順位が更新されることを検証します。
	/// </summary>
	[Fact]
	public void Set_WhenExceedingMaxEntries_EvictsLeastRecentlyUsed() {
		var cache = new ArchivePageCache(maxEntries: 2, maxTotalBytes: 1024);
		cache.Set(0, [1, 2, 3]);
		cache.Set(1, [4, 5, 6]);

		// ページ 0 を参照して最近使用に昇格させる
		cache.TryGet(0, out var page0).ShouldBeTrue();
		page0.ShouldBe([1, 2, 3]);

		// ページ 2 を追加すると、最も古いページ 1 が追い出される
		cache.Set(2, [7, 8, 9]);

		cache.Count.ShouldBe(2);
		cache.TotalBytes.ShouldBe(6);
		cache.Contains(0).ShouldBeTrue();
		cache.Contains(1).ShouldBeFalse();
		cache.Contains(2).ShouldBeTrue();
	}

	/// <summary>
	/// 合計バイト数上限を超えたときに古いエントリが順次追い出されることを検証します。
	/// </summary>
	[Fact]
	public void Set_WhenExceedingMaxTotalBytes_EvictsUntilWithinBudget() {
		var cache = new ArchivePageCache(maxEntries: 10, maxTotalBytes: 10);
		cache.Set(0, new byte[4]);
		cache.Set(1, new byte[4]);
		cache.TotalBytes.ShouldBe(8);

		cache.Set(2, new byte[5]);

		cache.Count.ShouldBe(2);
		cache.TotalBytes.ShouldBe(9);
		cache.Contains(0).ShouldBeFalse();
		cache.Contains(1).ShouldBeTrue();
		cache.Contains(2).ShouldBeTrue();
	}

	/// <summary>
	/// 単体で最大合計バイト数を超えるページは登録されず、既存キャッシュの整合性も保たれることを検証します。
	/// </summary>
	[Fact]
	public void Set_WhenSingleEntryExceedsMaxTotalBytes_SkipsWithoutCorruptingCache() {
		var cache = new ArchivePageCache(maxEntries: 5, maxTotalBytes: 8);
		cache.Set(0, new byte[4]);
		cache.Set(1, new byte[10]);

		cache.Count.ShouldBe(1);
		cache.TotalBytes.ShouldBe(4);
		cache.Contains(0).ShouldBeTrue();
		cache.Contains(1).ShouldBeFalse();

		// 既存のページ 0 を巨大データで上書きした場合は古いエントリだけ削除される
		cache.Set(0, new byte[10]);
		cache.Count.ShouldBe(0);
		cache.TotalBytes.ShouldBe(0);
	}

	/// <summary>
	/// 表示用に変換した内容だけがある場合は、元の内容として返さないことを検証します。
	/// </summary>
	[Fact]
	public void TryGetOriginal_ConvertedEntry_ReturnsFalse() {
		var cache = new ArchivePageCache();
		byte[] original = [1, 2];
		cache.Set(0, original);

		cache.TryGetOriginal(0, out var bytes).ShouldBeTrue();
		bytes.ShouldBeSameAs(original);
		cache.TryGetOriginal(1, out _).ShouldBeFalse();

		cache.Set(0, [3], isConverted: true);

		cache.TryGetOriginal(0, out _).ShouldBeFalse();
		cache.TryGet(0, out _).ShouldBeTrue();
	}

	/// <summary>
	/// 同一ページ番号の上書き更新と <see cref="ArchivePageCache.Clear"/> で <see cref="ArchivePageCache.TotalBytes"/> が正しく保たれることを検証します。
	/// </summary>
	[Fact]
	public void SetAndClear_MaintainsAccurateTotalBytes() {
		var cache = new ArchivePageCache(maxEntries: 5, maxTotalBytes: 100);
		cache.Set(0, new byte[10]);
		cache.Set(0, new byte[6]);

		cache.Count.ShouldBe(1);
		cache.TotalBytes.ShouldBe(6);

		cache.Clear();

		cache.Count.ShouldBe(0);
		cache.TotalBytes.ShouldBe(0);
		cache.TryGet(0, out _).ShouldBeFalse();
	}
}