using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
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
	/// <returns>値のある項目と、末尾に使用回数を加えた一覧</returns>
	private FileProperty[] BuildSingle(IMediaItemModel file) {
		return [
			.. file.Properties.Where(x => !string.IsNullOrEmpty(x.Value)).Select(x => new FileProperty(x.Title, x.Value)),
			this.CreateUsageCount(file.UsageCount.ToString(CultureInfo.CurrentCulture), null),
		];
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
			this.SummarizeKinds("Details_Property_Resolution", files.Select(x => x.Resolution?.ToString())),
			this.SummarizeKinds("Details_Property_Camera", files.Select(x => CameraNameUtility.ToDisplayText(x.CameraMake, x.CameraModel))),
			this.SummarizeKinds("Details_Property_Lens", files.Select(x => x.LensModel)),
			this.SummarizeDates("Details_Property_TakenTime", files.Select(x => x.TakenTime)),
			this.SummarizeDates("Details_Property_CreationTime", files.Select(x => (DateTime?)x.CreationTime)),
			this.SummarizeDates("Details_Property_ModifiedTime", files.Select(x => (DateTime?)x.ModifiedTime)),
			this.SummarizeDates("Details_Property_LastAccessTime", files.Select(x => (DateTime?)x.LastAccessTime)),
			this.SummarizeDates("Details_Property_LastViewedTime", files.Select(x => x.LastViewedTime)),
			this.SummarizeDates("Details_Property_RegisteredTime", files.Select(x => (DateTime?)x.RegisteredTime)),
		];
		return [.. properties.OfType<FileProperty>()];
	}

	/// <summary>
	/// 使用回数の項目を作ります。
	/// </summary>
	/// <param name="text">値</param>
	/// <param name="subText">補足</param>
	/// <returns>使用回数の項目</returns>
	private FileProperty CreateUsageCount(string text, string? subText) {
		return new FileProperty(this._stringProvider.GetString("Details_Property_UsageCount"), text) {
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
		var min = FileSizeText.Format(files.Min(x => x.FileSize));
		var max = FileSizeText.Format(files.Max(x => x.FileSize));
		return new FileProperty(
			this._stringProvider.GetString("Details_Property_FileSize"),
			this._stringProvider.GetString("Details_Summary_TotalFormat", FileSizeText.Format(files.Sum(x => x.FileSize)))) {
			SubText = min == max ? null : this.FormatRange(min, max),
		};
	}

	/// <summary>
	/// 日時を、最も古い日時〜最も新しい日時に要約します。
	/// </summary>
	/// <param name="titleKey">項目名のリソースキー</param>
	/// <param name="values">ファイルごとの日時（記録がない場合は null）</param>
	/// <returns>日時の項目。どのファイルにも記録がない場合は null</returns>
	private FileProperty? SummarizeDates(string titleKey, IEnumerable<DateTime?> values) {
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
		return new FileProperty(this._stringProvider.GetString(titleKey), this.FormatDateRange(oldest, newest)) {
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
	/// <param name="titleKey">項目名のリソースキー</param>
	/// <param name="values">ファイルごとの値（記録がない場合は null または空文字列）</param>
	/// <returns>内訳の項目。どのファイルにも記録がない場合は null</returns>
	private FileProperty? SummarizeKinds(string titleKey, IEnumerable<string?> values) {
		var groups = values.GroupBy(x => x ?? string.Empty).Select(x => (Value: x.Key, Count: x.Count())).ToArray();
		// OrderByDescending は安定ソートのため、同じ件数の値は選択中のファイルの並び順になる
		var kinds = groups.Where(x => x.Value.Length > 0).OrderByDescending(x => x.Count).ToArray();
		if (kinds.Length == 0) {
			return null;
		}
		var title = this._stringProvider.GetString(titleKey);
		if (groups.Length == 1) {
			return new FileProperty(title, kinds[0].Value);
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
		return new FileProperty(title, null) { Breakdown = rows };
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
	/// 整数を桁区切り付きの文字列にします。
	/// </summary>
	/// <param name="value">整数</param>
	/// <returns>表示用の文字列</returns>
	private static string FormatNumber(long value) {
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}
}