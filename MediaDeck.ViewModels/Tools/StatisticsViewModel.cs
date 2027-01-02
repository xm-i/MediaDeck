using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Statistics;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// ライブラリの統計ウィンドウの ViewModel。件数をクリックすると、その条件でメインウィンドウを検索できます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class StatisticsViewModel : ViewModelBase {
	private readonly LibraryStatisticsService _statisticsService;
	private readonly ITagsManager _tagsManager;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<StatisticsViewModel> _logger;
	private readonly CancellationTokenSource _loadCts;
	private readonly Subject<StatisticsSearchRequest> _searchRequested = new();

	/// <summary>
	/// <see cref="StatisticsViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="statisticsService">統計の集計サービス。</param>
	/// <param name="tagsManager">タグ管理（タグの検索条件を作るため）。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public StatisticsViewModel(LibraryStatisticsService statisticsService, ITagsManager tagsManager, IStringProvider stringProvider, ILogger<StatisticsViewModel> logger) {
		this._statisticsService = statisticsService;
		this._tagsManager = tagsManager;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this._loadCts = new CancellationTokenSource().AddTo(this.CompositeDisposable);
		// ウィンドウが閉じられたら、結果が不要になった集計を中断する
		this.OnDisposed.Subscribe(_ => this._loadCts.Cancel()).AddTo(this.CompositeDisposable);
		this._searchRequested.AddTo(this.CompositeDisposable);
		this.IsLoading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasError = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.MediaTypeRows = new BindableReactiveProperty<IReadOnlyList<StatisticsRow>>([]).AddTo(this.CompositeDisposable);
		this.YearRows = new BindableReactiveProperty<IReadOnlyList<StatisticsRow>>([]).AddTo(this.CompositeDisposable);
		this.TagRows = new BindableReactiveProperty<IReadOnlyList<StatisticsRow>>([]).AddTo(this.CompositeDisposable);
		this.CleanupRows = new BindableReactiveProperty<IReadOnlyList<StatisticsRow>>([]).AddTo(this.CompositeDisposable);
		this.RefreshCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RefreshCommand.SubscribeAwait(async (_, _) => await this.LoadAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 集計中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
		get;
	}

	/// <summary>
	/// 直近の集計が失敗したかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
		get;
	}

	/// <summary>
	/// 全体の件数と容量の表示を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// 種類別の件数と容量の行を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<StatisticsRow>> MediaTypeRows {
		get;
	}

	/// <summary>
	/// 撮影年別の件数の行を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<StatisticsRow>> YearRows {
		get;
	}

	/// <summary>
	/// タグの使用回数ランキングの行を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<StatisticsRow>> TagRows {
		get;
	}

	/// <summary>
	/// 整理が済んでいないアイテム（タグなし・評価なし・ファイルなし）の行を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<StatisticsRow>> CleanupRows {
		get;
	}

	/// <summary>
	/// 集計し直すコマンドを取得します。
	/// </summary>
	public ReactiveCommand RefreshCommand {
		get;
	}

	/// <summary>
	/// 行がクリックされ、その検索条件でメインウィンドウを検索するよう求められたときに通知します。
	/// </summary>
	public Observable<StatisticsSearchRequest> SearchRequested {
		get {
			return this._searchRequested;
		}
	}

	/// <summary>
	/// 統計を集計して表示を更新します。集計中に破棄された場合は、集計を中断し、表示を更新せずに戻ります。
	/// すでに集計中の場合は何もしません。UI スレッドで呼び出してください。
	/// </summary>
	/// <returns>非同期タスク。</returns>
	public async Task LoadAsync() {
		// 最初の表示の集計中に更新ボタンが押された場合など、集計が重なると先に終わったほうが集計中の表示を消してしまう
		if (this.IsLoading.Value) {
			return;
		}
		var cancellationToken = this._loadCts.Token;
		this.IsLoading.Value = true;
		this.HasError.Value = false;
		LibraryStatistics? statistics = null;
		try {
			// SQLite の問い合わせは同期的に実行されるため、UI スレッドを止めず、集計中でも閉じて中断できるようにバックグラウンドで集計する
			statistics = await Task.Run(() => this._statisticsService.GetAsync(cancellationToken), cancellationToken);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 破棄による中断のため、失敗として扱わない
		} catch (Exception ex) {
			this._logger.LogError(ex, "ライブラリの統計の集計に失敗しました。");
		}

		// 集計中にウィンドウが閉じられた場合、破棄済みのプロパティへの書き込みは例外になる
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (statistics is null) {
			this.HasError.Value = true;
		} else {
			this.Apply(statistics);
		}
		this.IsLoading.Value = false;
	}

	/// <summary>
	/// 行の検索条件でメインウィンドウを検索するよう求めます。検索条件の無い行では何もしません。
	/// </summary>
	/// <param name="row">クリックされた行。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索します。</param>
	public void RequestSearch(StatisticsRow row, SearchConditionRowTarget? addTo = null) {
		if (row.SearchConditions.Count == 0) {
			return;
		}
		this._searchRequested.OnNext(new StatisticsSearchRequest(row.SearchConditions, addTo));
	}

	/// <summary>
	/// 集計結果を表示用の行にします。
	/// </summary>
	/// <param name="statistics">集計結果。</param>
	private void Apply(LibraryStatistics statistics) {
		this.SummaryText.Value = this._stringProvider.GetPluralString(
			"Statistics_Summary",
			statistics.TotalCount,
			FormatCount(statistics.TotalCount),
			StringUtility.LongToFileSize(statistics.TotalFileSize));
		this.MediaTypeRows.Value = BuildMediaTypeRows(statistics, this._stringProvider);
		this.YearRows.Value = BuildYearRows(statistics, this._stringProvider);
		this.TagRows.Value = BuildTagRows(statistics, tagId => new TagSearchCondition(this._tagsManager) { TagId = tagId });
		this.CleanupRows.Value = BuildCleanupRows(statistics, this._stringProvider);
	}

	/// <summary>
	/// 種類別の行を作ります。クリックするとその種類で検索します。
	/// </summary>
	/// <param name="statistics">集計結果。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <returns>行の一覧。</returns>
	public static IReadOnlyList<StatisticsRow> BuildMediaTypeRows(LibraryStatistics statistics, IStringProvider stringProvider) {
		var max = statistics.MediaTypes.Select(x => x.Count).DefaultIfEmpty(0).Max();
		return statistics.MediaTypes
			.Select(x => new StatisticsRow(
				stringProvider.GetString($"Group_MediaType_{x.MediaType}"),
				FormatCount(x.Count),
				StringUtility.LongToFileSize(x.FileSize),
				Ratio(x.Count, max),
				[CreatePropertyCondition("MediaType", SearchTypeComparison.Equal, x.MediaType.ToString())]))
			.ToArray();
	}

	/// <summary>
	/// 撮影年別の行を作ります。クリックするとその年に撮影したもので検索します。撮影日時の無いアイテムは最後に件数だけ出します。
	/// </summary>
	/// <param name="statistics">集計結果。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <returns>行の一覧。</returns>
	public static IReadOnlyList<StatisticsRow> BuildYearRows(LibraryStatistics statistics, IStringProvider stringProvider) {
		var max = statistics.TakenYears.Select(x => x.Count).Append(statistics.NoTakenTimeCount).Max();
		var rows = statistics.TakenYears
			.Select(x => new StatisticsRow(
				x.Year.ToString(CultureInfo.InvariantCulture),
				FormatCount(x.Count),
				string.Empty,
				Ratio(x.Count, max),
				[
					CreatePropertyCondition("TakenTime", SearchTypeComparison.GreaterThanOrEqual, $"{x.Year:D4}-01-01"),
					CreatePropertyCondition("TakenTime", SearchTypeComparison.LessThan, $"{x.Year + 1:D4}-01-01"),
				]))
			.ToList();
		if (statistics.NoTakenTimeCount > 0) {
			rows.Add(new StatisticsRow(
				stringProvider.GetString("Statistics_NoTakenTime"),
				FormatCount(statistics.NoTakenTimeCount),
				string.Empty,
				Ratio(statistics.NoTakenTimeCount, max),
				[]));
		}
		return rows;
	}

	/// <summary>
	/// タグの使用回数ランキングの行を作ります。クリックするとそのタグで検索します。
	/// </summary>
	/// <param name="statistics">集計結果。</param>
	/// <param name="createTagCondition">タグ ID からタグの検索条件を作る関数。</param>
	/// <returns>行の一覧。</returns>
	public static IReadOnlyList<StatisticsRow> BuildTagRows(LibraryStatistics statistics, Func<int, ISearchCondition> createTagCondition) {
		var max = statistics.TopTags.Select(x => x.Count).DefaultIfEmpty(0).Max();
		return statistics.TopTags
			.Select(x => new StatisticsRow(
				x.TagName,
				FormatCount(x.Count),
				string.Empty,
				Ratio(x.Count, max),
				[createTagCondition(x.TagId)]))
			.ToArray();
	}

	/// <summary>
	/// 整理が済んでいないアイテム（タグなし・評価なし・ファイルなし）の行を作ります。クリックするとそのアイテムで検索します。
	/// </summary>
	/// <param name="statistics">集計結果。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <returns>行の一覧。</returns>
	public static IReadOnlyList<StatisticsRow> BuildCleanupRows(LibraryStatistics statistics, IStringProvider stringProvider) {
		var total = statistics.TotalCount;
		return [
			new StatisticsRow(
				stringProvider.GetString("Statistics_Untagged"),
				FormatCount(statistics.UntaggedCount),
				string.Empty,
				Ratio(statistics.UntaggedCount, total),
				[CreatePropertyCondition("TagCount", SearchTypeComparison.Equal, "0")]),
			new StatisticsRow(
				stringProvider.GetString("Statistics_Unrated"),
				FormatCount(statistics.UnratedCount),
				string.Empty,
				Ratio(statistics.UnratedCount, total),
				// 未評価は -1 で保存され、0 のものもあるため、1 未満で検索する（件数の集計と同じ判定）
				[CreatePropertyCondition("Rate", SearchTypeComparison.LessThan, "1")]),
			new StatisticsRow(
				stringProvider.GetString("Statistics_Missing"),
				FormatCount(statistics.MissingCount),
				string.Empty,
				Ratio(statistics.MissingCount, total),
				[CreatePropertyCondition("IsExists", SearchTypeComparison.Equal, bool.FalseString)]),
		];
	}

	/// <summary>
	/// 値を指定したプロパティの検索条件を作ります。
	/// </summary>
	/// <param name="propertyName">プロパティ名。</param>
	/// <param name="comparison">比較方法。</param>
	/// <param name="value">比較する値。</param>
	/// <returns>検索条件。</returns>
	private static PropertySearchCondition CreatePropertyCondition(string propertyName, SearchTypeComparison comparison, string value) {
		return new PropertySearchCondition {
			PropertyName = propertyName,
			Operator = comparison,
			Value = value,
			IsConfigured = true,
		};
	}

	/// <summary>
	/// 件数を桁区切りの文字列にします。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の文字列。</returns>
	private static string FormatCount(long count) {
		return count.ToString("N0", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 棒グラフの長さに使う割合（0〜1）を求めます。
	/// </summary>
	/// <param name="value">値。</param>
	/// <param name="max">最大値。</param>
	/// <returns>割合。</returns>
	private static double Ratio(long value, long max) {
		return max <= 0 ? 0 : Math.Clamp((double)value / max, 0, 1);
	}
}

/// <summary>
/// 統計ウィンドウから、メインウィンドウでの検索を求める内容。
/// </summary>
/// <param name="Conditions">選んだ行の検索条件。</param>
/// <param name="AddTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
public sealed record StatisticsSearchRequest(IReadOnlyList<ISearchCondition> Conditions, SearchConditionRowTarget? AddTo);

/// <summary>
/// 統計ウィンドウの 1 行。
/// </summary>
/// <param name="Label">項目名。</param>
/// <param name="CountText">件数の表示。</param>
/// <param name="DetailText">補足（容量など）。無い場合は空。</param>
/// <param name="Ratio">棒グラフの長さに使う割合（0〜1）。</param>
/// <param name="SearchConditions">クリックしたときの検索条件。空なら検索しない。</param>
public sealed record StatisticsRow(string Label, string CountText, string DetailText, double Ratio, IReadOnlyList<ISearchCondition> SearchConditions) {
	/// <summary>
	/// クリックして検索できるかどうかを取得します。
	/// </summary>
	public bool CanSearch {
		get {
			return this.SearchConditions.Count > 0;
		}
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前（項目名、件数、補足）を取得します。
	/// </summary>
	public string AccessibleName {
		get {
			return $"{this.Label} {this.CountText} {this.DetailText}".TrimEnd();
		}
	}
}