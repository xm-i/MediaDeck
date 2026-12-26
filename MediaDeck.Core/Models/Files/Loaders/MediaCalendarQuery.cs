using System.Globalization;
using System.Runtime.InteropServices;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Calendar;

namespace MediaDeck.Core.Models.Files.Loaders;

/// <summary>
/// 検索結果を日ごとに数えるクエリ。
/// </summary>
/// <remarks>
/// ファイルの行は読み込まず、件数と、その日を代表するファイルの ID だけを求めます。
/// 全体を 1 回で数えておくことで、表示する月や年を切り替えるたびに数え直さずに済みます。
/// </remarks>
internal static class MediaCalendarQuery {
	/// <summary>
	/// 日時の文字列（<c>yyyy-MM-dd HH:mm:ss</c>）のうち、日付の部分の書式
	/// </summary>
	private const string DateFormat = "yyyy-MM-dd";

	/// <summary>
	/// 代表を選ぶ文字列で、日時とファイルの ID を区切る文字
	/// </summary>
	private const char IdSeparator = '|';

	/// <summary>
	/// 日ごとの件数と、その日を代表するファイルの ID を集計します。日付のある件数は、閲覧日時では 1 回でも開いたファイルの数です。
	/// </summary>
	/// <param name="query">絞り込みを適用したクエリ。</param>
	/// <param name="basis">日付の基準。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>集計結果。</returns>
	public static async Task<MediaCalendar> ReadAsync(IQueryable<MediaItem> query, CalendarDateBasis basis, CancellationToken cancellationToken) {
		if (basis == CalendarDateBasis.ViewedTime) {
			return await ReadViewedAsync(query, cancellationToken).ConfigureAwait(false);
		}
		var items = basis switch {
			CalendarDateBasis.TakenTime => query.Select(x => new { x.MediaItemId, x.Rate, x.ThumbnailFileName, Time = x.TakenTime }),
			CalendarDateBasis.CreationTime => query.Select(x => new { x.MediaItemId, x.Rate, x.ThumbnailFileName, Time = (DateTime?)x.CreationTime }),
			CalendarDateBasis.ModifiedTime => query.Select(x => new { x.MediaItemId, x.Rate, x.ThumbnailFileName, Time = (DateTime?)x.ModifiedTime }),
			CalendarDateBasis.RegisteredTime => query.Select(x => new { x.MediaItemId, x.Rate, x.ThumbnailFileName, Time = (DateTime?)x.RegisteredTime }),
			CalendarDateBasis.LastAccessTime => query.Select(x => new { x.MediaItemId, x.Rate, x.ThumbnailFileName, Time = (DateTime?)x.LastAccessTime }),
			_ => throw new ArgumentOutOfRangeException(nameof(basis), basis, null),
		};

		// 日時は文字列で保存されているため、日付の関数を使わずに先頭の 10 文字でまとめる（関数を使う場合の半分ほどの時間で済む）
		// 代表は「順位 1 文字 + 日時 + 区切り + ID」の最小値で選ぶ。順位は評価の高い順（0～4）、評価なし（5）、サムネイルなし（9）
		var rows = await items
			.GroupBy(x => x.Time!.Value.ToString().Substring(0, DateFormat.Length))
			.Select(g => new {
				Date = g.Key,
				Count = g.Count(),
				Representative = g.Min(x =>
					(x.ThumbnailFileName == null ? 9 : x.Rate > 0 ? 5 - x.Rate : 5).ToString()
					+ x.Time!.Value.ToString()
					+ IdSeparator
					+ x.MediaItemId.ToString()),
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var days = new List<CalendarDayCount>(rows.Count);
		var undatedCount = 0;
		foreach (var row in rows) {
			if (DateOnly.TryParseExact(row.Date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) {
				days.Add(new CalendarDayCount(date, row.Count, ParseId(row.Representative!)));
			} else {
				// 日時のないファイル
				undatedCount += row.Count;
			}
		}
		return new MediaCalendar(days, undatedCount);
	}

	/// <summary>
	/// 開いた日ごとの件数と、その日を代表するファイルの ID を集計します。
	/// </summary>
	/// <remarks>
	/// 1 つのファイルが複数の日に現れるため、日の件数を足しても月や年の件数にはなりません。
	/// データベースで日・月・年ごとに重複を除いて数えると、履歴との結合を 3 回繰り返すことになるため、1 回だけ読みながらここで数えます。
	/// </remarks>
	/// <param name="query">絞り込みを適用したクエリ。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>集計結果。</returns>
	private static async Task<MediaCalendar> ReadViewedAsync(IQueryable<MediaItem> query, CancellationToken cancellationToken) {
		var views = query
			.SelectMany(x => x.ViewHistories, (x, h) => new {
				x.MediaItemId,
				h.ViewedTime,
				// 評価の高い順（0～4）、評価なし（5）、サムネイルなし（9）
				Rank = x.ThumbnailFileName == null ? 9 : x.Rate > 0 ? 5 - x.Rate : 5,
			})
			.AsAsyncEnumerable();
		var viewedIds = new HashSet<long>();
		var idsByPeriod = new Dictionary<CalendarPeriod, HashSet<long>>();
		var days = new Dictionary<DateOnly, (HashSet<long> Ids, (int Rank, DateTime ViewedTime, long Id) Representative)>();
		await foreach (var view in views.WithCancellation(cancellationToken).ConfigureAwait(false)) {
			var date = DateOnly.FromDateTime(view.ViewedTime);
			var candidate = (view.Rank, view.ViewedTime, view.MediaItemId);
			ref var day = ref CollectionsMarshal.GetValueRefOrAddDefault(days, date, out var exists);
			if (!exists) {
				day = ([], candidate);
			} else if (candidate.CompareTo(day.Representative) < 0) {
				day.Representative = candidate;
			}
			// その日に数えたファイルは、月・年・全体でも数え終わっている
			if (!day.Ids.Add(view.MediaItemId)) {
				continue;
			}
			AddToPeriod(CalendarPeriod.MonthOf(date), view.MediaItemId);
			AddToPeriod(CalendarPeriod.YearOf(date), view.MediaItemId);
			viewedIds.Add(view.MediaItemId);
		}
		var unviewedCount = await query.CountAsync(x => !x.ViewHistories.Any(), cancellationToken).ConfigureAwait(false);
		return new MediaCalendar(
			days.Select(x => new CalendarDayCount(x.Key, x.Value.Ids.Count, x.Value.Representative.Id)),
			idsByPeriod.ToDictionary(x => x.Key, x => x.Value.Count),
			viewedIds.Count,
			unviewedCount);

		void AddToPeriod(CalendarPeriod period, long mediaItemId) {
			(CollectionsMarshal.GetValueRefOrAddDefault(idsByPeriod, period, out _) ??= []).Add(mediaItemId);
		}
	}

	/// <summary>
	/// 指定したファイルのサムネイルを読み込みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="mediaItemIds">メディアアイテムの ID。1 か月の日数までを想定しています。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ID ごとのサムネイル。サムネイルのないファイルは含みません。</returns>
	public static async Task<IReadOnlyDictionary<long, CalendarThumbnail>> ReadThumbnailsAsync(MediaDeckDbContext db, IReadOnlyCollection<long> mediaItemIds, CancellationToken cancellationToken) {
		var rows = await db.MediaItems
			.AsNoTracking()
			.Where(x => mediaItemIds.Contains(x.MediaItemId) && x.ThumbnailFileName != null)
			.Select(x => new { x.MediaItemId, x.ThumbnailFileName, x.ThumbnailSize, x.MediaType, x.Width, x.Height })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return rows.ToDictionary(x => x.MediaItemId, x => new CalendarThumbnail(x.ThumbnailFileName!, x.ThumbnailSize, x.MediaType, x.Width, x.Height));
	}

	/// <summary>
	/// 代表を選ぶ文字列から、ファイルの ID を取り出します。
	/// </summary>
	/// <param name="representative">代表を選ぶ文字列。</param>
	/// <returns>ファイルの ID。</returns>
	private static long ParseId(string representative) {
		return long.Parse(representative.AsSpan(representative.LastIndexOf(IdSeparator) + 1), CultureInfo.InvariantCulture);
	}
}