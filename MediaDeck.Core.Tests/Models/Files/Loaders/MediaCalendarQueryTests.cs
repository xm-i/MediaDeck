using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.Loaders;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Loaders;

/// <summary>
/// <see cref="MediaCalendarQuery"/> を実際の SQLite に対して実行するテスト。
/// </summary>
public sealed class MediaCalendarQueryTests : IDisposable {
	private static readonly DateTime Day = new(2026, 11, 15, 10, 0, 0);
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 同じ日のファイルをまとめて数え、日時のないファイルは別に数えることを検証します。
	/// 0 時ちょうど・1 秒未満の端数・1 日の終わりの時刻も、その日に数えます。
	/// </summary>
	[Fact]
	public async Task Read_CountsItemsPerDay() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Item(1, new DateTime(2026, 11, 15)),
			Item(2, new DateTime(2026, 11, 15, 12, 34, 56).AddTicks(1234567)),
			Item(3, new DateTime(2026, 11, 16).AddTicks(-1)),
			Item(4, new DateTime(2026, 11, 16)),
			Item(5, new DateTime(1, 1, 1)),
			Item(6, null),
			Item(7, null));

		var calendar = await this.ReadAsync(CalendarDateBasis.TakenTime);

		calendar.GetDay(new DateOnly(2026, 11, 15))!.Count.ShouldBe(3);
		calendar.GetDay(new DateOnly(2026, 11, 16))!.Count.ShouldBe(1);
		calendar.GetDay(new DateOnly(1, 1, 1))!.Count.ShouldBe(1);
		calendar.DatedCount.ShouldBe(5);
		calendar.UndatedCount.ShouldBe(2);
	}

	/// <summary>
	/// 基準に選んだ日時でまとめることを検証します。
	/// </summary>
	[Theory]
	[InlineData(CalendarDateBasis.TakenTime, 1)]
	[InlineData(CalendarDateBasis.CreationTime, 2)]
	[InlineData(CalendarDateBasis.ModifiedTime, 3)]
	[InlineData(CalendarDateBasis.RegisteredTime, 4)]
	[InlineData(CalendarDateBasis.LastAccessTime, 5)]
	public async Task Read_UsesSelectedBasis(CalendarDateBasis basis, int expectedMonth) {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => {
			x.TakenTime = new DateTime(2026, 1, 1);
			x.CreationTime = new DateTime(2026, 2, 1);
			x.ModifiedTime = new DateTime(2026, 3, 1);
			x.RegisteredTime = new DateTime(2026, 4, 1);
			x.LastAccessTime = new DateTime(2026, 5, 1);
		}));

		var calendar = await this.ReadAsync(basis);

		calendar.GetMonths(2026).ShouldHaveSingleItem().Period.ShouldBe(new CalendarPeriod(2026, expectedMonth));
		calendar.UndatedCount.ShouldBe(0);
	}

	/// <summary>
	/// 代表に、評価の高いもの、同じ評価なら早い時刻のものを選ぶことを検証します。評価なし（-1 と 0）は同じ扱いにします。
	/// </summary>
	[Fact]
	public async Task Read_RepresentativePrefersHigherRateThenEarlierTime() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Item(10, Day, 0),
			Item(11, Day.AddHours(-1), -1),
			Item(12, Day.AddDays(1), 0),
			Item(13, Day.AddDays(1).AddHours(1), 3),
			Item(14, Day.AddDays(1).AddHours(3), 5),
			Item(15, Day.AddDays(1).AddHours(2), 5));

		var calendar = await this.ReadAsync(CalendarDateBasis.TakenTime);

		calendar.GetDay(new DateOnly(2026, 11, 15))!.RepresentativeId.ShouldBe(11);
		calendar.GetDay(new DateOnly(2026, 11, 16))!.RepresentativeId.ShouldBe(15);
	}

	/// <summary>
	/// サムネイルのあるファイルが 1 件でもあれば、評価にかかわらずそれを代表に選び、1 件もない日でも件数は数えることを検証します。
	/// </summary>
	[Fact]
	public async Task Read_RepresentativePrefersItemWithThumbnail() {
		var video = Item(2, Day.AddHours(1), 0);
		video.MediaType = MediaType.Video;
		(video.Width, video.Height) = (640, 360);
		await TestMediaItems.SeedAsync(this._dbFactory,
			Item(1, Day, 5, hasThumbnail: false),
			video,
			Item(3, Day.AddDays(1), 5, hasThumbnail: false));

		var calendar = await this.ReadAsync(CalendarDateBasis.TakenTime);
		calendar.GetDay(new DateOnly(2026, 11, 15))!.RepresentativeId.ShouldBe(2);
		calendar.GetDay(new DateOnly(2026, 11, 16)).ShouldBe(new CalendarDayCount(new DateOnly(2026, 11, 16), 1, 3));

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var thumbnails = await MediaCalendarQuery.ReadThumbnailsAsync(db, [2, 3], CancellationToken.None);
		thumbnails.ShouldHaveSingleItem().ShouldBe(new KeyValuePair<long, CalendarThumbnail>(2, new CalendarThumbnail("2.webp", 300, MediaType.Video, 640, 360)));
	}

	/// <summary>
	/// 絞り込んだクエリに一致するファイルだけを数えることを検証します。
	/// </summary>
	[Fact]
	public async Task Read_CountsOnlyFilteredItems() {
		await TestMediaItems.SeedAsync(this._dbFactory, Item(1, Day, 1), Item(2, Day, 4), Item(3, null, 4));

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var calendar = await MediaCalendarQuery.ReadAsync(db.MediaItems.Where(x => x.Rate == 4), CalendarDateBasis.TakenTime, CancellationToken.None);

		calendar.GetDay(new DateOnly(2026, 11, 15)).ShouldBe(new CalendarDayCount(new DateOnly(2026, 11, 15), 1, 2));
		calendar.UndatedCount.ShouldBe(1);
	}

	/// <summary>
	/// 閲覧日時では、開いたすべての日にファイルを数えることを検証します。
	/// 同じ日・月・年に何度開いても 1 件とし、日の件数を足した数にはなりません。
	/// </summary>
	[Fact]
	public async Task Read_ViewedTime_CountsItemOncePerPeriod() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Item(1, null, 5),
			Item(2, null),
			Item(3, null),
			Item(4, Day, 1));
		await this.SeedViewsAsync(
			(1, new DateTime(2026, 11, 15, 20, 0, 0)),
			(2, new DateTime(2026, 11, 15)),
			(2, new DateTime(2026, 11, 15, 12, 34, 56).AddTicks(1234567)),
			(2, new DateTime(2026, 11, 16).AddTicks(-1)),
			(2, new DateTime(2026, 11, 20, 10, 0, 0)),
			(2, new DateTime(2026, 12, 1)),
			(2, new DateTime(2025, 1, 1)),
			(3, new DateTime(2026, 11, 20, 9, 0, 0)));

		var calendar = await this.ReadAsync(CalendarDateBasis.ViewedTime);

		// 評価の高いファイル、同じ評価なら早く開いたファイルを代表にする
		calendar.GetDay(new DateOnly(2026, 11, 15)).ShouldBe(new CalendarDayCount(new DateOnly(2026, 11, 15), 2, 1));
		calendar.GetDay(new DateOnly(2026, 11, 20)).ShouldBe(new CalendarDayCount(new DateOnly(2026, 11, 20), 2, 3));
		calendar.GetDay(new DateOnly(2026, 12, 1))!.Count.ShouldBe(1);
		calendar.GetMonths(2026).ShouldBe([new(new CalendarPeriod(2026, 12), 1), new(new CalendarPeriod(2026, 11), 3)]);
		calendar.Years.ShouldBe([new(new CalendarPeriod(2026), 3), new(new CalendarPeriod(2025), 1)]);
		calendar.DatedCount.ShouldBe(3);
		calendar.UndatedCount.ShouldBe(1);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var filtered = await MediaCalendarQuery.ReadAsync(db.MediaItems.Where(x => x.Rate > 0), CalendarDateBasis.ViewedTime, CancellationToken.None);
		filtered.GetDay(new DateOnly(2026, 11, 15)).ShouldBe(new CalendarDayCount(new DateOnly(2026, 11, 15), 1, 1));
		filtered.DatedCount.ShouldBe(1);
		filtered.UndatedCount.ShouldBe(1);
	}

	/// <summary>
	/// 閲覧履歴を登録します。
	/// </summary>
	/// <param name="views">メディアアイテム ID と開いた日時。</param>
	private async Task SeedViewsAsync(params (long Id, DateTime ViewedTime)[] views) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItemViewHistories.AddRange(views.Select(x => new MediaItemViewHistory {
			MediaItemId = x.Id,
			ViewedTime = x.ViewedTime,
			ViewSource = MediaViewSource.DetailViewer
		}));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// すべてのファイルを対象に集計します。
	/// </summary>
	/// <param name="basis">日付の基準。</param>
	/// <returns>集計結果。</returns>
	private async Task<MediaCalendar> ReadAsync(CalendarDateBasis basis) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await MediaCalendarQuery.ReadAsync(db.MediaItems, basis, CancellationToken.None);
	}

	/// <summary>
	/// 撮影日時と評価を持つレコードを作ります。
	/// </summary>
	/// <param name="id">メディアアイテム ID。</param>
	/// <param name="takenTime">撮影日時。</param>
	/// <param name="rate">評価。</param>
	/// <param name="hasThumbnail">サムネイルがあるかどうか。</param>
	/// <returns>レコード。</returns>
	private static MediaItem Item(long id, DateTime? takenTime, int rate = 0, bool hasThumbnail = true) {
		return TestMediaItems.Create(id, configure: x => {
			x.TakenTime = takenTime;
			x.Rate = rate;
			x.ThumbnailFileName = hasThumbnail ? $"{id}.webp" : null;
			x.ThumbnailSize = 300;
		});
	}
}