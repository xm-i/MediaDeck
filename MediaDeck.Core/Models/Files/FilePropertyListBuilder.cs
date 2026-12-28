using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Primitives;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 詳細ペインに表示するプロパティ一覧を作るクラス。
/// 1 件だけ選択しているときは値をそのまま、複数選択しているときは項目に合わせた要約（合計・範囲・内訳）にします。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FilePropertyListBuilder {
	/// <summary>
	/// 内訳に表示する値の最大の種類数。超えた分は「ほか N 種類」にまとめる
	/// </summary>
	private const int MaxBreakdownKinds = 3;

	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="FilePropertyListBuilder"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public FilePropertyListBuilder(IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
	}

	/// <summary>
	/// 表示用のプロパティ一覧を作ります。どのファイルにも値がない項目は含めません。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>表示用のプロパティ一覧</returns>
	public FileProperty[] Build(IReadOnlyList<IMediaItemModel> files) {
		return files.Count switch {
			0 => [],
			1 => this.BuildSingle(files[0]),
			_ => this.BuildSummary(files),
		};
	}

	/// <summary>
	/// 1 件のファイルのプロパティ一覧を作ります。
	/// </summary>
	/// <param name="file">対象ファイル</param>
	/// <returns>値のある項目の一覧</returns>
	private FileProperty[] BuildSingle(IMediaItemModel file) {
		var culture = CultureInfo.CurrentCulture;
		FileProperty[] properties = [
			this.CreateProperty(DisplayItemIds.TakenTime, file.TakenTime?.ToString(culture)),
			this.CreateProperty(DisplayItemIds.Camera, CameraNameUtility.ToDisplayText(file.CameraMake, file.CameraModel)),
			this.CreateProperty(DisplayItemIds.Lens, file.LensModel),
			this.CreateProperty(DisplayItemIds.CreationTime, file.CreationTime.ToString(culture)),
			this.CreateProperty(DisplayItemIds.ModifiedTime, file.ModifiedTime.ToString(culture)),
			this.CreateProperty(DisplayItemIds.LastAccessTime, file.LastAccessTime.ToString(culture)),
			this.CreateProperty(DisplayItemIds.LastViewedTime, file.LastViewedTime?.ToString(culture)),
			this.CreateProperty(DisplayItemIds.RegisteredTime, file.RegisteredTime.ToString(culture)),
			this.CreateProperty(DisplayItemIds.FileSize, FileSizeText.Format(file.FileSize)),
			this.CreateProperty(DisplayItemIds.Resolution, file.Resolution?.ToString()),
			this.CreateProperty(DisplayItemIds.Duration, file.Duration is { } duration ? FormatDuration(duration) : null),
			new(DisplayItemIds.FileCount, this.GetFileCountTitle(file.MediaType), file.FileCount is { } count ? FormatNumber(count) : null),
			this.CreateUsageCount(file.UsageCount.ToString(culture), null),
		];
		return [.. properties.Where(x => !string.IsNullOrEmpty(x.Text))];
	}

	/// <summary>
	/// 複数のファイルのプロパティを要約した一覧を作ります。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>要約した一覧</returns>
	private FileProperty[] BuildSummary(IReadOnlyList<IMediaItemModel> files) {
		FileProperty?[] properties = [
			this.SummarizeFileSize(files),
			this.SummarizeUsageCount(files),
			this.SummarizeKinds(DisplayItemIds.Resolution, files.Select(x => x.Resolution?.ToString())),
			this.SummarizeDuration(files),
			.. files
				.Where(x => x.FileCount is not null)
				.GroupBy(x => this.GetFileCountTitle(x.MediaType))
				.Select(this.SummarizeFileCount),
			this.SummarizeKinds(DisplayItemIds.Camera, files.Select(x => CameraNameUtility.ToDisplayText(x.CameraMake, x.CameraModel))),
			this.SummarizeKinds(DisplayItemIds.Lens, files.Select(x => x.LensModel)),
			this.SummarizeDates(DisplayItemIds.TakenTime, files.Select(x => x.TakenTime)),
			this.SummarizeDates(DisplayItemIds.CreationTime, files.Select(x => (DateTime?)x.CreationTime)),
			this.SummarizeDates(DisplayItemIds.ModifiedTime, files.Select(x => (DateTime?)x.ModifiedTime)),
			this.SummarizeDates(DisplayItemIds.LastAccessTime, files.Select(x => (DateTime?)x.LastAccessTime)),
			this.SummarizeDates(DisplayItemIds.LastViewedTime, files.Select(x => x.LastViewedTime)),
			this.SummarizeDates(DisplayItemIds.RegisteredTime, files.Select(x => (DateTime?)x.RegisteredTime)),
		];
		return [.. properties.OfType<FileProperty>()];
	}

	/// <summary>
	/// 1 件分の値をそのまま表示する項目を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="text">値（値がない場合は null または空文字列）</param>
	/// <returns>項目</returns>
	private FileProperty CreateProperty(string itemId, string? text) {
		return new FileProperty(itemId, DisplayItemCatalog.GetName(itemId, this._stringProvider), text);
	}

	/// <summary>
	/// PDF のページ数・アーカイブ内のファイル数の項目名を、種類に合わせて取得します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	/// <returns>項目名</returns>
	private string GetFileCountTitle(MediaType mediaType) {
		return this._stringProvider.GetString(mediaType == MediaType.Pdf ? "Metadata_Key_PageCount" : "Details_Property_ArchiveFileCount");
	}

	/// <summary>
	/// 使用回数の項目を作ります。
	/// </summary>
	/// <param name="text">値</param>
	/// <param name="subText">補足</param>
	/// <returns>使用回数の項目</returns>
	private FileProperty CreateUsageCount(string text, string? subText) {
		return new FileProperty(DisplayItemIds.UsageCount, DisplayItemCatalog.GetName(DisplayItemIds.UsageCount, this._stringProvider), text) {
			SubText = subText,
			Description = this._stringProvider.GetString("Details_Property_UsageCount_ToolTip"),
		};
	}

	/// <summary>
	/// 使用回数を合計と平均に要約します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>使用回数の項目</returns>
	private FileProperty SummarizeUsageCount(IReadOnlyList<IMediaItemModel> files) {
		var total = files.Sum(x => (long)x.UsageCount);
		var average = (double)total / files.Count;
		return this.CreateUsageCount(
			this._stringProvider.GetString("Details_Summary_UsageTotalFormat", FormatNumber(total)),
			this._stringProvider.GetString("Details_Summary_UsageAverageFormat", average.ToString("#,0.#", CultureInfo.CurrentCulture)));
	}

	/// <summary>
	/// ファイルサイズを合計と、最小〜最大に要約します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>ファイルサイズの項目</returns>
	private FileProperty SummarizeFileSize(IReadOnlyList<IMediaItemModel> files) {
		return this.CreateTotal(
			DisplayItemIds.FileSize,
			DisplayItemCatalog.GetName(DisplayItemIds.FileSize, this._stringProvider),
			FileSizeText.Format(files.Sum(x => x.FileSize)),
			FileSizeText.Format(files.Min(x => x.FileSize)),
			FileSizeText.Format(files.Max(x => x.FileSize)));
	}

	/// <summary>
	/// 動画の再生時間を合計と、最小〜最大に要約します。再生時間のないファイルは数えません。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>再生時間の項目。どのファイルにも再生時間がない場合は null</returns>
	private FileProperty? SummarizeDuration(IReadOnlyList<IMediaItemModel> files) {
		var durations = files.Select(x => x.Duration).OfType<double>().ToArray();
		return durations.Length == 0
			? null
			: this.CreateTotal(
				DisplayItemIds.Duration,
				DisplayItemCatalog.GetName(DisplayItemIds.Duration, this._stringProvider),
				FormatDuration(durations.Sum()),
				FormatDuration(durations.Min()),
				FormatDuration(durations.Max()));
	}

	/// <summary>
	/// PDF のページ数、またはアーカイブ内のファイル数を、合計と最小〜最大に要約します。
	/// </summary>
	/// <param name="files">項目名と、その数を持つファイル</param>
	/// <returns>ページ数・ファイル数の項目</returns>
	private FileProperty SummarizeFileCount(IGrouping<string, IMediaItemModel> files) {
		var counts = files.Select(x => x.FileCount).OfType<int>().ToArray();
		return this.CreateTotal(
			DisplayItemIds.FileCount,
			files.Key,
			FormatNumber(counts.Sum(x => (long)x)),
			FormatNumber(counts.Min()),
			FormatNumber(counts.Max()));
	}

	/// <summary>
	/// 合計と、最小〜最大を表示する項目を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="title">項目名</param>
	/// <param name="total">合計</param>
	/// <param name="min">最小</param>
	/// <param name="max">最大</param>
	/// <returns>項目。最小と最大が同じ表示になる場合は、合計だけを表示する</returns>
	private FileProperty CreateTotal(string itemId, string title, string total, string min, string max) {
		return new FileProperty(itemId, title, this._stringProvider.GetString("Details_Summary_TotalFormat", total)) {
			SubText = min == max ? null : this.FormatRange(min, max),
		};
	}

	/// <summary>
	/// 日時を、最も古い日時〜最も新しい日時に要約します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="values">ファイルごとの日時（記録がない場合は null）</param>
	/// <returns>日時の項目。どのファイルにも記録がない場合は null</returns>
	private FileProperty? SummarizeDates(string itemId, IEnumerable<DateTime?> values) {
		DateTime? min = null;
		DateTime? max = null;
		var missingCount = 0;
		foreach (var value in values) {
			if (value is not { } date) {
				missingCount++;
				continue;
			}
			min = min is null || date < min ? date : min;
			max = max is null || date > max ? date : max;
		}
		if (min is not { } oldest || max is not { } newest) {
			return null;
		}
		return new FileProperty(itemId, DisplayItemCatalog.GetName(itemId, this._stringProvider), this.FormatDateRange(oldest, newest)) {
			SubText = missingCount == 0
				? null
				: this._stringProvider.GetString("Details_Summary_NotRecordedCountFormat", FormatNumber(missingCount)),
		};
	}

	/// <summary>
	/// 日時の範囲を表示用の文字列にします。同じ日の場合、日付は 1 回だけ表示します。
	/// </summary>
	/// <param name="oldest">最も古い日時</param>
	/// <param name="newest">最も新しい日時</param>
	/// <returns>表示用の文字列</returns>
	private string FormatDateRange(DateTime oldest, DateTime newest) {
		var culture = CultureInfo.CurrentCulture;
		if (oldest == newest) {
			return oldest.ToString(culture);
		}
		var start = oldest.ToString("g", culture);
		var end = newest.ToString("g", culture);
		if (start == end) {
			return start;
		}
		return this.FormatRange(start, oldest.Date == newest.Date ? newest.ToString("t", culture) : end);
	}

	/// <summary>
	/// 値の種類ごとの件数に要約します。全ファイルが同じ値の場合は、その値だけを表示します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="values">ファイルごとの値（記録がない場合は null または空文字列）</param>
	/// <returns>内訳の項目。どのファイルにも記録がない場合は null</returns>
	private FileProperty? SummarizeKinds(string itemId, IEnumerable<string?> values) {
		var groups = values.GroupBy(x => x ?? string.Empty).Select(x => (Value: x.Key, Count: x.Count())).ToArray();
		// OrderByDescending は安定ソートのため、同じ件数の値は選択中のファイルの並び順になる
		var kinds = groups.Where(x => x.Value.Length > 0).OrderByDescending(x => x.Count).ToArray();
		if (kinds.Length == 0) {
			return null;
		}
		var title = DisplayItemCatalog.GetName(itemId, this._stringProvider);
		if (groups.Length == 1) {
			return new FileProperty(itemId, title, kinds[0].Value);
		}

		// 残りが 1 種類だけなら、まとめても行数が変わらないためそのまま表示する
		var shownCount = kinds.Length <= MaxBreakdownKinds + 1 ? kinds.Length : MaxBreakdownKinds;
		var rows = kinds.Take(shownCount).Select(x => this.CreateBreakdownItem(x.Value, x.Count)).ToList();
		if (shownCount < kinds.Length) {
			rows.Add(this.CreateBreakdownItem(
				this._stringProvider.GetString("Details_Summary_OtherKindsFormat", FormatNumber(kinds.Length - shownCount)),
				kinds.Skip(shownCount).Sum(x => x.Count)));
		}
		var missingCount = groups.Where(x => x.Value.Length == 0).Sum(x => x.Count);
		if (missingCount > 0) {
			rows.Add(this.CreateBreakdownItem(this._stringProvider.GetString("Details_Summary_NotRecorded"), missingCount));
		}
		return new FileProperty(itemId, title, null) { Breakdown = rows };
	}

	/// <summary>
	/// 内訳の 1 行を作ります。
	/// </summary>
	/// <param name="label">値または見出し</param>
	/// <param name="count">件数</param>
	/// <returns>内訳の 1 行</returns>
	private FilePropertyBreakdownItem CreateBreakdownItem(string label, int count) {
		return new FilePropertyBreakdownItem(label, this._stringProvider.GetPluralString("Common_ItemCountFormat", count, FormatNumber(count)));
	}

	/// <summary>
	/// 範囲を表示用の文字列にします。
	/// </summary>
	/// <param name="start">始まり</param>
	/// <param name="end">終わり</param>
	/// <returns>表示用の文字列</returns>
	private string FormatRange(string start, string end) {
		return this._stringProvider.GetString("Details_Summary_RangeFormat", start, end);
	}

	/// <summary>
	/// 再生時間を、一覧と同じく秒までの表示用の文字列にします。
	/// </summary>
	/// <param name="seconds">再生時間（秒）</param>
	/// <returns>表示用の文字列</returns>
	private static string FormatDuration(double seconds) {
		return DurationText.Format(Math.Truncate(seconds));
	}

	/// <summary>
	/// 整数を桁区切り付きの文字列にします。
	/// </summary>
	/// <param name="value">整数</param>
	/// <returns>表示用の文字列</returns>
	private static string FormatNumber(long value) {
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}
}