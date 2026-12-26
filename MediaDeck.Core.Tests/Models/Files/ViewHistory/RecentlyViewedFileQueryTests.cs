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
	/// 何度も開いたファイルは最後に開いた日時の 1 件にまとめて新しい順に並べ、開いていないファイルは含めないことを検証します。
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

		files.Select(x => (x.MediaItemId, x.ViewedTime)).ShouldBe([(1, BaseTime.AddHours(2)), (2, BaseTime.AddHours(1))]);
		files[0].FilePath.ShouldBe(TestMediaItems.Create(1).FilePath);
		(files[0].ThumbnailFileName, files[0].ThumbnailSize).ShouldBe(("1.webp", 300));
		files[1].ThumbnailFileName.ShouldBeNull();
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
	/// <param name="maxCount">読み込むファイルの数の上限</param>
	/// <returns>最近開いたファイル</returns>
	private async Task<IReadOnlyList<RecentlyViewedFile>> ReadAsync(int maxCount) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await RecentlyViewedFileQuery.ReadAsync(db, maxCount, CancellationToken.None);
	}
}