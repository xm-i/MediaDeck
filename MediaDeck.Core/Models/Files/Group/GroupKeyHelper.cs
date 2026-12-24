using System.ComponentModel;
using System.Globalization;
using System.Linq.Expressions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.Group;

/// <summary>
/// グルーピングキーに基づく DB ソート式およびグループ分類・表示名生成を一元管理するヘルパークラス。
/// </summary>
public static class GroupKeyHelper {
	private static readonly (long Threshold, string Id, string ResourceKey)[] FileSizeBuckets = [
		(100L * 1024L, "size:1", "Group_FileSize_Under100KB"),
		(1024L * 1024L, "size:2", "Group_FileSize_100KBTo1MB"),
		(10L * 1024L * 1024L, "size:3", "Group_FileSize_1MBTo10MB"),
		(50L * 1024L * 1024L, "size:4", "Group_FileSize_10MBTo50MB"),
		(100L * 1024L * 1024L, "size:5", "Group_FileSize_50MBTo100MB"),
		(500L * 1024L * 1024L, "size:6", "Group_FileSize_100MBTo500MB"),
		(1024L * 1024L * 1024L, "size:7", "Group_FileSize_500MBTo1GB"),
		(5L * 1024L * 1024L * 1024L, "size:8", "Group_FileSize_1GBTo5GB"),
		(10L * 1024L * 1024L * 1024L, "size:9", "Group_FileSize_5GBTo10GB"),
		(20L * 1024L * 1024L * 1024L, "size:10", "Group_FileSize_10GBTo20GB"),
		(30L * 1024L * 1024L * 1024L, "size:11", "Group_FileSize_20GBTo30GB"),
		(40L * 1024L * 1024L * 1024L, "size:12", "Group_FileSize_30GBTo40GB"),
		(50L * 1024L * 1024L * 1024L, "size:13", "Group_FileSize_40GBTo50GB"),
	];

	private static readonly (double Threshold, string Id, string ResourceKey)[] DurationBuckets = [
		(60d, "duration:1", "Group_Duration_Under1Min"),
		(300d, "duration:2", "Group_Duration_1MinTo5Min"),
		(600d, "duration:3", "Group_Duration_5MinTo10Min"),
		(1800d, "duration:4", "Group_Duration_10MinTo30Min"),
		(3600d, "duration:5", "Group_Duration_30MinTo1Hour"),
		(7200d, "duration:6", "Group_Duration_1HourTo2Hours"),
		(10800d, "duration:7", "Group_Duration_2HoursTo3Hours"),
		(14400d, "duration:8", "Group_Duration_3HoursTo4Hours"),
		(21600d, "duration:9", "Group_Duration_4HoursTo6Hours"),
		(28800d, "duration:10", "Group_Duration_6HoursTo8Hours"),
		(43200d, "duration:11", "Group_Duration_8HoursTo12Hours"),
		(86400d, "duration:12", "Group_Duration_12HoursTo24Hours"),
	];

	private static readonly double[] DurationThresholds = [.. DurationBuckets.Select(b => b.Threshold)];

	private const long ResolutionSdArea = 640L * 480L;
	private const long ResolutionHdArea = 1280L * 720L;
	private const long ResolutionFullHdArea = 1920L * 1080L;
	private const long ResolutionWqhdArea = 2560L * 1440L;
	private const long Resolution4kArea = 3840L * 2160L;
	private const long Resolution8kArea = 7680L * 4320L;

	private const int RankFuture = 1000001;
	private const int RankToday = 1000000;
	private const int RankYesterday = 999999;
	private const int RankThisWeek = 999998;
	private const int RankLastWeek = 999997;
	private const int RankThisMonth = 999996;
	private const int RankLastMonth = 999995;

	/// <summary>
	/// UI セレクターに表示するグルーピングキーの一覧を取得します。
	/// </summary>
	public static IReadOnlyList<GroupKey> AllKeys {
		get;
	} = SearchDefinitionsConfigModel.DefaultGroupKeyOrder;

	/// <summary>
	/// 指定されたグルーピングキーと方向に対応する第 1 優先の <see cref="IOrderedQueryable{T}"/> をクエリへ適用します。
	/// </summary>
	/// <param name="query">ソート対象のクエリ。</param>
	/// <param name="groupKey">グルーピングキー。</param>
	/// <param name="direction">並び順方向。</param>
	/// <param name="referenceDate">相対日付バケットの基準日。</param>
	/// <returns>グルーピング順が適用されたクエリ。<paramref name="groupKey"/> が <see cref="GroupKey.None"/> の場合は <c>null</c>。</returns>
	public static IOrderedQueryable<MediaItem>? ApplyGroupOrder(
		IQueryable<MediaItem> query,
		GroupKey groupKey,
		ListSortDirection direction,
		DateTime referenceDate) {
		var isAscending = direction == ListSortDirection.Ascending;

		return groupKey switch {
			GroupKey.None => null,
			GroupKey.CreationTime => ApplyOrder(query, BuildDateRankExpression(m => m.CreationTime, referenceDate), isAscending),
			GroupKey.ModifiedTime => ApplyOrder(query, BuildDateRankExpression(m => m.ModifiedTime, referenceDate), isAscending),
			GroupKey.RegisteredTime => ApplyOrder(query, BuildDateRankExpression(m => m.RegisteredTime, referenceDate), isAscending),
			GroupKey.Folder => ApplyOrder(query, m => m.DirectoryPath, isAscending),
			GroupKey.MediaType => ApplyOrder(query, m => (int)m.MediaType, isAscending),
			GroupKey.Rate => ApplyOrder(query, m => m.Rate, isAscending),
			GroupKey.FileSize => ApplyOrder(query, BuildFileSizeRankExpression(), isAscending),
			GroupKey.Resolution => ApplyOrder(
				query,
				m => (m.Width <= 0 || m.Height <= 0)
					? 0
					: ((long)m.Width * m.Height) < ResolutionSdArea
						? 1
						: ((long)m.Width * m.Height) < ResolutionHdArea
							? 2
							: ((long)m.Width * m.Height) < ResolutionFullHdArea
								? 3
								: ((long)m.Width * m.Height) < ResolutionWqhdArea
									? 4
									: ((long)m.Width * m.Height) < Resolution4kArea
										? 5
										: ((long)m.Width * m.Height) < Resolution8kArea
											? 6
											: 7,
				isAscending),
			GroupKey.Extension => ApplyOrder(
				query,
				m => MediaDeckDbContext.GetFileExtension(m.FilePath, m.MediaType),
				isAscending),
			GroupKey.Duration => ApplyOrder(query, VideoDurationExpressions.BuildBucketRank(DurationThresholds), isAscending),
			GroupKey.TakenTime => ApplyOrder(query, BuildNullableDateRankExpression(m => m.TakenTime, referenceDate), isAscending),
			_ => throw new ArgumentOutOfRangeException(nameof(groupKey), groupKey, null),
		};
	}

	/// <summary>
	/// メディアアイテムからグループ識別子と多言語表示名を算出します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <param name="groupKey">グルーピングキー。</param>
	/// <param name="referenceDate">相対日付バケットの基準日。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>算出されたグループ記述子。</returns>
	public static MediaGroupDescriptor GetGroupDescriptor(
		IMediaItemModel item,
		GroupKey groupKey,
		DateTime referenceDate,
		IStringProvider stringProvider) {
		return groupKey switch {
			GroupKey.CreationTime => GetDateGroupDescriptor(item.CreationTime, referenceDate, stringProvider),
			GroupKey.ModifiedTime => GetDateGroupDescriptor(item.ModifiedTime, referenceDate, stringProvider),
			GroupKey.RegisteredTime => GetDateGroupDescriptor(item.RegisteredTime, referenceDate, stringProvider),
			GroupKey.Folder => GetFolderGroupDescriptor(item, stringProvider),
			GroupKey.MediaType => GetMediaTypeGroupDescriptor(item.MediaType, stringProvider),
			GroupKey.Rate => GetRateGroupDescriptor(item.Rate, stringProvider),
			GroupKey.FileSize => GetFileSizeGroupDescriptor(item.FileSize, stringProvider),
			GroupKey.Resolution => GetResolutionGroupDescriptor(item.Resolution, stringProvider),
			GroupKey.Extension => GetExtensionGroupDescriptor(item.FilePath, item.MediaType, stringProvider),
			GroupKey.Duration => GetDurationGroupDescriptor(item.Duration, stringProvider),
			GroupKey.TakenTime => item.TakenTime is { } takenTime
				? GetDateGroupDescriptor(takenTime, referenceDate, stringProvider)
				: new("date:none", stringProvider.GetString("Group_TakenTime_None")),
			_ => new MediaGroupDescriptor(string.Empty, string.Empty),
		};
	}

	/// <summary>
	/// メディアアイテムが属するグループの並び順のキーを取得します。
	/// DB でのグループ順（<see cref="ApplyGroupOrder"/>）と同じ規則で算出します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <param name="groupKey">グルーピングキー。</param>
	/// <param name="referenceDate">相対日付バケットの基準日。</param>
	/// <returns>グループの並び順のキー。</returns>
	public static GroupSortKey GetGroupSortKey(IMediaItemModel item, GroupKey groupKey, DateTime referenceDate) {
		return groupKey switch {
			GroupKey.CreationTime => new(GetDateRank(item.CreationTime, referenceDate), string.Empty),
			GroupKey.ModifiedTime => new(GetDateRank(item.ModifiedTime, referenceDate), string.Empty),
			GroupKey.RegisteredTime => new(GetDateRank(item.RegisteredTime, referenceDate), string.Empty),
			GroupKey.Folder => new(0, item.DirectoryPath),
			GroupKey.MediaType => new((int)item.MediaType, string.Empty),
			GroupKey.Rate => new(item.Rate, string.Empty),
			GroupKey.FileSize => new(GetFileSizeRank(item.FileSize), string.Empty),
			GroupKey.Resolution => new(GetResolutionRank(item.Resolution), string.Empty),
			GroupKey.Extension => new(0, MediaDeckDbContext.GetFileExtension(item.FilePath, item.MediaType)),
			GroupKey.Duration => new(GetDurationRank(item.Duration), string.Empty),
			GroupKey.TakenTime => new(item.TakenTime is { } takenTime ? GetDateRank(takenTime, referenceDate) : 0, string.Empty),
			_ => new(0, string.Empty),
		};
	}

	/// <summary>
	/// 日時の日付バケットランクを取得します（<see cref="BuildDateRankExpression"/> と同じ規則）。
	/// </summary>
	private static int GetDateRank(DateTime dateTime, DateTime referenceDate) {
		var (tomorrow, today, yesterday, thisWeekStart, lastWeekStart, thisMonthStart, lastMonthStart) = GetDateBoundaries(referenceDate);
		if (dateTime >= tomorrow) {
			return RankFuture;
		}
		if (dateTime >= today) {
			return RankToday;
		}
		if (dateTime >= yesterday) {
			return RankYesterday;
		}
		if (dateTime >= thisWeekStart) {
			return RankThisWeek;
		}
		if (dateTime >= lastWeekStart) {
			return RankLastWeek;
		}
		if (dateTime >= thisMonthStart) {
			return RankThisMonth;
		}
		if (dateTime >= lastMonthStart) {
			return RankLastMonth;
		}
		return (dateTime.Year * 100) + dateTime.Month;
	}

	/// <summary>
	/// ファイルサイズのサイズ帯ランクを取得します（<see cref="BuildFileSizeRankExpression"/> と同じ規則）。
	/// </summary>
	private static int GetFileSizeRank(long fileSize) {
		if (fileSize <= 0) {
			return 0;
		}
		for (var i = 0; i < FileSizeBuckets.Length; i++) {
			if (fileSize < FileSizeBuckets[i].Threshold) {
				return i + 1;
			}
		}
		return FileSizeBuckets.Length + 1;
	}

	/// <summary>
	/// 再生時間の長さ帯ランクを取得します（<see cref="VideoDurationExpressions.BuildBucketRank"/> と同じ規則）。
	/// </summary>
	private static int GetDurationRank(double? duration) {
		if (duration is not { } seconds || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0d) {
			return 0;
		}
		for (var i = 0; i < DurationBuckets.Length; i++) {
			if (seconds < DurationBuckets[i].Threshold) {
				return i + 1;
			}
		}
		return DurationBuckets.Length + 1;
	}

	/// <summary>
	/// 解像度の解像度帯ランクを取得します（<see cref="ApplyGroupOrder"/> の解像度の式と同じ規則）。
	/// </summary>
	private static int GetResolutionRank(Composition.Objects.ComparableSize? resolution) {
		var width = resolution is { } r1 ? (int)r1.Width : 0;
		var height = resolution is { } r2 ? (int)r2.Height : 0;
		if (width <= 0 || height <= 0) {
			return 0;
		}
		var area = (long)width * height;
		return area < ResolutionSdArea ? 1
			: area < ResolutionHdArea ? 2
			: area < ResolutionFullHdArea ? 3
			: area < ResolutionWqhdArea ? 4
			: area < Resolution4kArea ? 5
			: area < Resolution8kArea ? 6
			: 7;
	}

	/// <summary>
	/// 指定されたグルーピングキーに対応する多言語表示名を取得します。
	/// </summary>
	/// <param name="key">グルーピングキー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>グルーピングキーの表示名。</returns>
	public static string GetKeyDisplayName(GroupKey key, IStringProvider stringProvider) {
		return stringProvider.GetString($"GroupKey_{key}");
	}

	/// <summary>
	/// 指定されたグルーピングキーに対応する Segoe Fluent Icons グリフを取得します。
	/// </summary>
	/// <param name="key">グルーピングキー。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetKeyIconGlyph(GroupKey key) {
		return key switch {
			GroupKey.None => "\uE711",
			GroupKey.CreationTime => "\uE787",
			GroupKey.ModifiedTime => "\uE823",
			GroupKey.RegisteredTime => "\uE8F1",
			GroupKey.Folder => "\uE8B7",
			GroupKey.MediaType => "\uE8B9",
			GroupKey.Rate => "\uE734",
			GroupKey.FileSize => "\uEDA2",
			GroupKey.Resolution => "\uE740",
			GroupKey.Extension => "\uE8A5",
			GroupKey.Duration => "\uE916",
			GroupKey.TakenTime => "\uE722",
			_ => "\uF168",
		};
	}

	/// <summary>
	/// 式ツリーに昇順または降順の <c>OrderBy</c> を適用します。
	/// </summary>
	private static IOrderedQueryable<MediaItem> ApplyOrder<TKey>(
		IQueryable<MediaItem> query,
		Expression<Func<MediaItem, TKey>> keySelector,
		bool isAscending) {
		return isAscending
			? query.OrderBy(keySelector)
			: query.OrderByDescending(keySelector);
	}

	/// <summary>
	/// ファイルサイズから、SQLite で SQL 変換可能なサイズ帯バケットランク式を構築します。
	/// </summary>
	private static Expression<Func<MediaItem, int>> BuildFileSizeRankExpression() {
		var param = Expression.Parameter(typeof(MediaItem), "m");
		var fileSizeProp = Expression.Property(param, nameof(MediaItem.FileSize));

		Expression expr = Expression.Constant(FileSizeBuckets.Length + 1);
		for (var i = FileSizeBuckets.Length - 1; i >= 0; i--) {
			expr = Expression.Condition(
				Expression.LessThan(fileSizeProp, Expression.Constant(FileSizeBuckets[i].Threshold)),
				Expression.Constant(i + 1),
				expr);
		}
		expr = Expression.Condition(
			Expression.LessThanOrEqual(fileSizeProp, Expression.Constant(0L)),
			Expression.Constant(0),
			expr);

		return Expression.Lambda<Func<MediaItem, int>>(expr, param);
	}

	/// <summary>
	/// 指定された日時プロパティから、SQLite で SQL 変換可能な日付バケットランク式を構築します。
	/// </summary>
	private static Expression<Func<MediaItem, int>> BuildDateRankExpression(
		Expression<Func<MediaItem, DateTime>> dateSelector,
		DateTime referenceDate) {
		var (tomorrow, today, yesterday, thisWeekStart, lastWeekStart, thisMonthStart, lastMonthStart) = GetDateBoundaries(referenceDate);
		var param = dateSelector.Parameters[0];
		var d = dateSelector.Body;

		// d.Year * 100 + d.Month
		var yearProp = Expression.Property(d, nameof(DateTime.Year));
		var monthProp = Expression.Property(d, nameof(DateTime.Month));
		var yearMonthExpr = Expression.Add(
			Expression.Multiply(yearProp, Expression.Constant(100)),
			monthProp);

		Expression expr = yearMonthExpr;
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(lastMonthStart)),
			Expression.Constant(RankLastMonth),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(thisMonthStart)),
			Expression.Constant(RankThisMonth),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(lastWeekStart)),
			Expression.Constant(RankLastWeek),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(thisWeekStart)),
			Expression.Constant(RankThisWeek),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(yesterday)),
			Expression.Constant(RankYesterday),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(today)),
			Expression.Constant(RankToday),
			expr);
		expr = Expression.Condition(
			Expression.GreaterThanOrEqual(d, Expression.Constant(tomorrow)),
			Expression.Constant(RankFuture),
			expr);

		return Expression.Lambda<Func<MediaItem, int>>(expr, param);
	}

	/// <summary>
	/// null になりうる日時プロパティから、SQLite で SQL 変換可能な日付バケットランク式を構築します。
	/// 値が無い場合のランクは 0 です。
	/// </summary>
	private static Expression<Func<MediaItem, int>> BuildNullableDateRankExpression(
		Expression<Func<MediaItem, DateTime?>> dateSelector,
		DateTime referenceDate) {
		var param = dateSelector.Parameters[0];
		var nullableDate = dateSelector.Body;
		var valueSelector = Expression.Lambda<Func<MediaItem, DateTime>>(
			Expression.Property(nullableDate, nameof(Nullable<DateTime>.Value)),
			param);
		var rank = BuildDateRankExpression(valueSelector, referenceDate);
		var expr = Expression.Condition(
			Expression.Equal(nullableDate, Expression.Constant(null, typeof(DateTime?))),
			Expression.Constant(0),
			rank.Body);
		return Expression.Lambda<Func<MediaItem, int>>(expr, param);
	}

	/// <summary>
	/// 基準日から相対日付バケットの境界日時一式を算出します。
	/// </summary>
	private static (
		DateTime tomorrow,
		DateTime today,
		DateTime yesterday,
		DateTime thisWeekStart,
		DateTime lastWeekStart,
		DateTime thisMonthStart,
		DateTime lastMonthStart) GetDateBoundaries(DateTime referenceDate) {
		var today = referenceDate.Date;
		var tomorrow = today.AddDays(1);
		var yesterday = today.AddDays(-1);
		var thisWeekStart = GetWeekStart(today, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
		var lastWeekStart = thisWeekStart.AddDays(-7);
		var thisMonthStart = new DateTime(today.Year, today.Month, 1);
		var lastMonthStart = thisMonthStart.AddMonths(-1);
		return (tomorrow, today, yesterday, thisWeekStart, lastWeekStart, thisMonthStart, lastMonthStart);
	}

	/// <summary>
	/// 指定した日を含む週の最初の日を取得します。
	/// </summary>
	/// <param name="date">日付（時刻を含まないもの）。</param>
	/// <param name="firstDayOfWeek">週の始まりの曜日（地域設定の <see cref="DateTimeFormatInfo.FirstDayOfWeek"/>。欧州などでは月曜日）。</param>
	/// <returns>週の最初の日。</returns>
	internal static DateTime GetWeekStart(DateTime date, DayOfWeek firstDayOfWeek) {
		var offset = ((int)date.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
		return date.AddDays(-offset);
	}

	/// <summary>
	/// 日時値から相対日付または年月グループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetDateGroupDescriptor(
		DateTime dateTime,
		DateTime referenceDate,
		IStringProvider stringProvider) {
		var (tomorrow, today, yesterday, thisWeekStart, lastWeekStart, thisMonthStart, lastMonthStart) = GetDateBoundaries(referenceDate);

		if (dateTime >= tomorrow) {
			return new("date:future", stringProvider.GetString("Group_Date_Future"));
		}
		if (dateTime >= today) {
			return new("date:today", stringProvider.GetString("Group_Date_Today"));
		}
		if (dateTime >= yesterday) {
			return new("date:yesterday", stringProvider.GetString("Group_Date_Yesterday"));
		}
		if (dateTime >= thisWeekStart) {
			return new("date:thisweek", stringProvider.GetString("Group_Date_ThisWeek"));
		}
		if (dateTime >= lastWeekStart) {
			return new("date:lastweek", stringProvider.GetString("Group_Date_LastWeek"));
		}
		if (dateTime >= thisMonthStart) {
			return new("date:thismonth", stringProvider.GetString("Group_Date_ThisMonth"));
		}
		if (dateTime >= lastMonthStart) {
			return new("date:lastmonth", stringProvider.GetString("Group_Date_LastMonth"));
		}

		return new(
			$"date:{dateTime.Year:D4}-{dateTime.Month:D2}",
			stringProvider.GetString("Group_Date_YearMonthFormat", dateTime.Year, dateTime.Month));
	}

	/// <summary>
	/// フォルダパスからグループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetFolderGroupDescriptor(IMediaItemModel item, IStringProvider stringProvider) {
		var dir = !string.IsNullOrEmpty(item.DirectoryPath)
			? item.DirectoryPath
			: (Path.GetDirectoryName(item.FilePath) ?? string.Empty);

		if (string.IsNullOrEmpty(dir)) {
			return new("folder:", stringProvider.GetString("Group_Folder_Unknown"));
		}

		var (name, parent) = SplitFolderPath(dir);
		return new($"folder:{dir.ToUpperInvariant()}", dir, name, parent);
	}

	/// <summary>
	/// フォルダーパスを末尾のフォルダー名と親フォルダーのパスに分けます。
	/// 実行 OS に関係なく <c>\</c> と <c>/</c> の両方を区切りとして扱います。
	/// </summary>
	/// <param name="path">フォルダーパス。</param>
	/// <returns>末尾のフォルダー名と親フォルダーのパス。ドライブのルートなど分けられない場合は、パスそのものと <c>null</c>。</returns>
	public static (string Name, string? Parent) SplitFolderPath(string path) {
		var trimmed = path.TrimEnd('\\', '/');
		var separatorIndex = trimmed.LastIndexOfAny(['\\', '/']);
		if (separatorIndex < 0) {
			return (path, null);
		}

		var name = trimmed[(separatorIndex + 1)..];
		var parent = trimmed[..separatorIndex];
		if (parent.Length == 0 || parent.EndsWith(':')) {
			// 「C:\photos」の親は「C:\」、「/photos」の親は「/」のように、ルートは区切り文字を残す
			parent = trimmed[..(separatorIndex + 1)];
		}
		return (name, parent);
	}

	/// <summary>
	/// メディア種別からグループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetMediaTypeGroupDescriptor(MediaType mediaType, IStringProvider stringProvider) {
		var key = $"Group_MediaType_{mediaType}";
		var displayName = stringProvider.GetString(key);
		return new($"type:{(int)mediaType}", displayName);
	}

	/// <summary>
	/// 評価値からグループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetRateGroupDescriptor(int rate, IStringProvider stringProvider) {
		if (rate <= 0) {
			return new("rate:0", stringProvider.GetString("Group_Rate_Unrated"));
		}
		return new($"rate:{rate}", stringProvider.GetString("Group_Rate_Stars", rate));
	}

	/// <summary>
	/// ファイルサイズからサイズ帯グループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetFileSizeGroupDescriptor(long fileSize, IStringProvider stringProvider) {
		if (fileSize <= 0) {
			return new("size:0", stringProvider.GetString("Group_FileSize_Empty"));
		}
		foreach (var (threshold, id, resourceKey) in FileSizeBuckets) {
			if (fileSize < threshold) {
				return new(id, stringProvider.GetString(resourceKey));
			}
		}
		return new($"size:{FileSizeBuckets.Length + 1}", stringProvider.GetString("Group_FileSize_50GBPlus"));
	}

	/// <summary>
	/// 解像度から解像度帯グループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetResolutionGroupDescriptor(
		Composition.Objects.ComparableSize? resolution,
		IStringProvider stringProvider) {
		var width = resolution is { } r1 ? (int)r1.Width : 0;
		var height = resolution is { } r2 ? (int)r2.Height : 0;
		if (width <= 0 || height <= 0) {
			return new("res:0", stringProvider.GetString("Group_Resolution_Unknown"));
		}

		var area = (long)width * height;
		if (area < ResolutionSdArea) {
			return new("res:1", stringProvider.GetString("Group_Resolution_Tiny"));
		}
		if (area < ResolutionHdArea) {
			return new("res:2", stringProvider.GetString("Group_Resolution_SD"));
		}
		if (area < ResolutionFullHdArea) {
			return new("res:3", stringProvider.GetString("Group_Resolution_HD"));
		}
		if (area < ResolutionWqhdArea) {
			return new("res:4", stringProvider.GetString("Group_Resolution_FullHD"));
		}
		if (area < Resolution4kArea) {
			return new("res:5", stringProvider.GetString("Group_Resolution_WQHD"));
		}
		if (area < Resolution8kArea) {
			return new("res:6", stringProvider.GetString("Group_Resolution_4K"));
		}
		return new("res:7", stringProvider.GetString("Group_Resolution_8K"));
	}

	/// <summary>
	/// ファイルパスとメディア種別から拡張子グループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetExtensionGroupDescriptor(
		string filePath,
		MediaType mediaType,
		IStringProvider stringProvider) {
		var ext = MediaDeckDbContext.GetFileExtension(filePath, mediaType);
		if (string.IsNullOrEmpty(ext)) {
			return new("ext:", stringProvider.GetString("Group_Extension_None"));
		}
		return new($"ext:{ext}", ext.ToUpperInvariant());
	}

	/// <summary>
	/// 動画の再生時間から長さ帯グループ記述子を取得します。
	/// </summary>
	private static MediaGroupDescriptor GetDurationGroupDescriptor(
		double? duration,
		IStringProvider stringProvider) {
		if (duration is not { } seconds || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0d) {
			return new("duration:0", stringProvider.GetString("Group_Duration_None"));
		}
		foreach (var (threshold, id, resourceKey) in DurationBuckets) {
			if (seconds < threshold) {
				return new(id, stringProvider.GetString(resourceKey));
			}
		}
		return new($"duration:{DurationBuckets.Length + 1}", stringProvider.GetString("Group_Duration_24HoursPlus"));
	}
}