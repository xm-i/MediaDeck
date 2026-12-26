using MediaDeck.Core.Models.Files.ViewHistory;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.ViewHistory;

/// <summary>
/// <see cref="RecentlyViewedFileQuery"/> の単体テスト。
/// </summary>
public sealed class RecentlyViewedFileQueryTests : IDisposable {
	private static readonly DateTime BaseTime = new(2026, 12, 1, 10, 0, 0);

	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 何度も開いたファイルは最後の記録の 1 件にまとめて、日時ではなく記録の ID の降順に並べ、開いていないファイルは含めないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_ReturnsLatestViewOfEachFileInDescendingOrder() {
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => {
				x.ThumbnailFileName = "1.webp";
				x.ThumbnailSize = 300;
			}),
			TestMediaItems.Create(2, configure: x => x.ThumbnailFileName = null),
			TestMediaItems.Create(3));
		await TestMediaItems.SeedViewsAsync(this._dbFactory, (1, BaseTime), (2, BaseTime.AddHours(1)), (1, BaseTime.AddHours(2)), (2, BaseTime.AddDays(-1)));

		var files = await this.ReadAsync(500);

		files.Select(x => (x.ViewHistoryId, x.MediaItemId, x.ViewedTime)).ShouldBe([(4, 2, BaseTime.AddDays(-1)), (3, 1, BaseTime.AddHours(2))]);
		files[0].ThumbnailFileName.ShouldBeNull();
		files[1].FilePath.ShouldBe(TestMediaItems.Create(1).FilePath);
		(files[1].ThumbnailFileName, files[1].ThumbnailSize).ShouldBe(("1.webp", 300));
	}

	/// <summary>
	/// 上限は開いた回数ではなくファイルの数で数え、新しいものだけを返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_LimitsNumberOfFiles() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		await TestMediaItems.SeedViewsAsync(this._dbFactory, (1, BaseTime), (2, BaseTime.AddHours(1)), (3, BaseTime.AddHours(2)), (3, BaseTime.AddHours(3)), (3, BaseTime.AddHours(4)));

		(await this.ReadAsync(2)).Select(x => x.MediaItemId).ShouldBe([3, 2]);
	}

	/// <summary>
	/// 続きは指定した記録より古いものから始まり、そのあとで開き直したファイルは含めないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_WithBeforeId_ReturnsOlderFilesOnly() {
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, 5).Select(x => TestMediaItems.Create(x))]);
		await TestMediaItems.SeedViewsAsync(this._dbFactory, [.. Enumerable.Range(1, 5).Select(x => ((long)x, BaseTime.AddHours(x)))]);
		var firstPage = await this.ReadAsync(2);
		firstPage.Select(x => x.MediaItemId).ShouldBe([5, 4]);
		await TestMediaItems.SeedViewsAsync(this._dbFactory, (2, BaseTime.AddHours(6)), (5, BaseTime.AddHours(7)));

		(await this.ReadAsync(2, firstPage[^1].ViewHistoryId)).Select(x => x.MediaItemId).ShouldBe([3, 1]);
	}

	/// <summary>
	/// 重複を含めると、同じファイルも開いた回数だけ返し、続きも記録の単位で読み込めることを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_WithDuplicates_ReturnsEveryView() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		await TestMediaItems.SeedViewsAsync(this._dbFactory, (1, BaseTime), (2, BaseTime.AddHours(1)), (1, BaseTime.AddHours(2)), (1, BaseTime.AddHours(3)));

		var firstPage = await this.ReadAsync(3, includesDuplicates: true);
		firstPage.Select(x => (x.MediaItemId, x.ViewedTime)).ShouldBe([(1, BaseTime.AddHours(3)), (1, BaseTime.AddHours(2)), (2, BaseTime.AddHours(1))]);
		(await this.ReadAsync(3, firstPage[^1].ViewHistoryId, includesDuplicates: true)).Select(x => x.MediaItemId).ShouldBe([1]);
	}

	/// <summary>
	/// 一度も開いていなければ、空の一覧を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReadAsync_WithoutViews_ReturnsEmpty() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));

		(await this.ReadAsync(500)).ShouldBeEmpty();
	}

	/// <summary>
	/// 最近開いたファイルを読み込みます。
	/// </summary>
	/// <param name="maxCount">読み込む件数の上限</param>
	/// <param name="beforeViewHistoryId">この記録より古いものを読み込む。先頭から読み込む場合は <c>null</c></param>
	/// <param name="includesDuplicates">同じファイルを開いた回数だけ返すかどうか</param>
	/// <returns>最近開いたファイル</returns>
	private async Task<IReadOnlyList<RecentlyViewedFile>> ReadAsync(int maxCount, long? beforeViewHistoryId = null, bool includesDuplicates = false) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await RecentlyViewedFileQuery.ReadAsync(db, includesDuplicates, beforeViewHistoryId, maxCount, CancellationToken.None);
	}
}