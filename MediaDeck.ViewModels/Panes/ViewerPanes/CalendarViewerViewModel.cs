using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 検索結果のファイルを日付ごとにまとめて表示するカレンダービューの ViewModel。
/// </summary>
/// <remarks>
/// 一覧に読み込んだファイルではなく、検索結果の全体をデータベースで日ごとに数えて表示します。
/// 数え直しは、このビューアを表示している間に検索が行われたときと、表示していない間に検索が行われてから表示したときにだけ行います。
/// </remarks>
[Inject(InjectServiceLifetime.Transient)]
public class CalendarViewerViewModel : ViewerPaneViewModelBase {
	private readonly TabStateModel _tabState;
	private readonly MediaContentLibrary _library;
	private readonly FilesLoader _filesLoader;
	private readonly IFilePathService _filePathService;
	private readonly IStringProvider _stringProvider;
	private readonly LibraryFileSelector _fileSelector;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger<CalendarViewerViewModel> _logger;
	private readonly CalendarLayoutBuilder _layoutBuilder;

	/// <summary>日ごとの件数の数え直しの通知</summary>
	private readonly Subject<Unit> _countRequested = new();

	/// <summary>月表示のマスの作り直しの通知</summary>
	private readonly Subject<Unit> _cellsRequested = new();

	/// <summary>最後に数えた、日ごとの件数</summary>
	private MediaCalendar _calendar = MediaCalendar.Empty;

	/// <summary>表示中の月の 1 日（年表示では、月表示に戻したときに表示する月）。まだ決まっていない場合は <c>null</c></summary>
	private DateOnly? _month;

	/// <summary>選択中の日</summary>
	private DateOnly? _selectedDate;

	/// <summary>検索が 1 回以上行われたかどうか（行われるまでは、検索条件もまだ読み込まれていないことがある）</summary>
	private bool _hasSearched;

	/// <summary>数えた後に検索が行われ、数え直しが必要かどうか</summary>
	private bool _isStale;

	/// <summary>
	/// <see cref="CalendarViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイル管理モデル。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="executionConfig">外部実行設定モデル。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス。</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口。</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス。</param>
	/// <param name="library">メディアライブラリ（適用中の検索条件を取得するために使う）。</param>
	/// <param name="filesLoader">日ごとの件数の集計に使うローダー。</param>
	/// <param name="filePathService">サムネイルのパスを求めるサービス。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="fileSelector">選んだ日のファイルを選択するクラス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="timeProvider">今日の日付を求めるための時計。省略した場合はシステムの時計。</param>
	public CalendarViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer fileReanalyzer,
		MediaContentLibrary library,
		FilesLoader filesLoader,
		IFilePathService filePathService,
		IStringProvider stringProvider,
		LibraryFileSelector fileSelector,
		ILogger<CalendarViewerViewModel> logger,
		TimeProvider? timeProvider = null)
		: base(ViewerType.Calendar, "Calendar", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, uiConfig, clipboardService, fileRecycler, internalViewerLauncher, fileReanalyzer) {
		this._tabState = tabState;
		this._library = library;
		this._filesLoader = filesLoader;
		this._filePathService = filePathService;
		this._stringProvider = stringProvider;
		this._fileSelector = fileSelector.AddTo(this.CompositeDisposable);
		this._timeProvider = timeProvider ?? TimeProvider.System;
		this._logger = logger;
		this._layoutBuilder = new CalendarLayoutBuilder(stringProvider, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
		this._countRequested.AddTo(this.CompositeDisposable);
		this._cellsRequested.AddTo(this.CompositeDisposable);

		this.WeekdayNames = this._layoutBuilder.BuildWeekdayNames();
		this.DisplayModes = Enum.GetValues<CalendarDisplayMode>()
			.Select(x => new DisplayObject<CalendarDisplayMode>(stringProvider.GetString($"Calendar_DisplayMode_{x}"), x))
			.ToArray();
		this.DateBases = Enum.GetValues<CalendarDateBasis>()
			.Select(x => new DisplayObject<CalendarDateBasis>(stringProvider.GetString($"SearchProperty_{x}"), x))
			.ToArray();
		this.SelectedDisplayMode = this.CreateSelection(tabState.ViewerState.CalendarDisplayMode, this.DisplayModes).AddTo(this.CompositeDisposable);
		this.SelectedDateBasis = this.CreateSelection(tabState.ViewerState.CalendarDateBasis, this.DateBases).AddTo(this.CompositeDisposable);
		this.IsYearMode = tabState.ViewerState.CalendarDisplayMode
			.Select(x => x == CalendarDisplayMode.Year)
			.ToBindableReactiveProperty(tabState.ViewerState.CalendarDisplayMode.Value == CalendarDisplayMode.Year)
			.AddTo(this.CompositeDisposable);

		this.Title = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CountText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.DayCells = new BindableReactiveProperty<IReadOnlyList<CalendarDayCell>>([]).AddTo(this.CompositeDisposable);
		this.SelectedDayCell = new BindableReactiveProperty<CalendarDayCell?>().AddTo(this.CompositeDisposable);
		this.MonthCards = new BindableReactiveProperty<IReadOnlyList<CalendarMonthCard>>([]).AddTo(this.CompositeDisposable);
		this.IndexItems = new BindableReactiveProperty<IReadOnlyList<CalendarIndexItem>>([]).AddTo(this.CompositeDisposable);
		this.SelectedIndexItem = new BindableReactiveProperty<CalendarIndexItem?>().AddTo(this.CompositeDisposable);
		this.HasUndatedItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		// 日付がないことがあるのは、撮影日時と閲覧日時だけ
		this.UndatedText = this.CreateUndatedText("Group_TakenTime_None", "Calendar_UndatedText_ViewedTime").AddTo(this.CompositeDisposable);
		this.UndatedToolTip = this.CreateUndatedText("Calendar_UndatedToolTip_TakenTime", "Calendar_UndatedToolTip_ViewedTime").AddTo(this.CompositeDisposable);
		this.UndatedCountText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ShowInListText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CanShowInList = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.PreviousCommand = new ReactiveCommand(_ => this.MoveBy(-1)).AddTo(this.CompositeDisposable);
		this.NextCommand = new ReactiveCommand(_ => this.MoveBy(1)).AddTo(this.CompositeDisposable);
		this.TodayCommand = new ReactiveCommand(_ => this.MoveTo(this.GetToday())).AddTo(this.CompositeDisposable);
		this.ShowInListCommand = new ReactiveCommand(_ => this.ShowInList()).AddTo(this.CompositeDisposable);
		this.ShowUndatedInListCommand = new ReactiveCommand(_ => this.ShowInList(null)).AddTo(this.CompositeDisposable);

		this.SubscribeChanges();
	}

	/// <summary>
	/// 曜日の名前を、週の始まりから順に取得します。
	/// </summary>
	public IReadOnlyList<string> WeekdayNames {
		get;
	}

	/// <summary>
	/// 表示する期間（月・年）の選択肢を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<CalendarDisplayMode>> DisplayModes {
		get;
	}

	/// <summary>
	/// 選択中の表示する期間を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CalendarDisplayMode>?> SelectedDisplayMode {
		get;
	}

	/// <summary>
	/// 日付の基準の選択肢を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<CalendarDateBasis>> DateBases {
		get;
	}

	/// <summary>
	/// 選択中の日付の基準を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CalendarDateBasis>?> SelectedDateBasis {
		get;
	}

	/// <summary>
	/// 年表示かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsYearMode {
		get;
	}

	/// <summary>
	/// 表示中の期間の見出しを取得します。
	/// </summary>
	public BindableReactiveProperty<string> Title {
		get;
	}

	/// <summary>
	/// 表示中の期間の件数を取得します。
	/// </summary>
	public BindableReactiveProperty<string> CountText {
		get;
	}

	/// <summary>
	/// 月表示のマスを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CalendarDayCell>> DayCells {
		get;
	}

	/// <summary>
	/// 選択中のマスを取得します。
	/// </summary>
	public BindableReactiveProperty<CalendarDayCell?> SelectedDayCell {
		get;
	}

	/// <summary>
	/// 年表示の月のカードを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CalendarMonthCard>> MonthCards {
		get;
	}

	/// <summary>
	/// 年表示の凡例を取得します。
	/// </summary>
	public IReadOnlyList<CalendarLegendItem> LegendItems {
		get;
	} = CalendarLayoutBuilder.BuildLegend();

	/// <summary>
	/// 年月の一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CalendarIndexItem>> IndexItems {
		get;
	}

	/// <summary>
	/// 年月の一覧のうち、表示中の期間の行を取得します。
	/// </summary>
	public BindableReactiveProperty<CalendarIndexItem?> SelectedIndexItem {
		get;
	}

	/// <summary>
	/// 日付のないファイルがあるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasUndatedItems {
		get;
	}

	/// <summary>
	/// 日付のないファイルを表す文言を取得します。
	/// </summary>
	public BindableReactiveProperty<string> UndatedText {
		get;
	}

	/// <summary>
	/// 日付のないファイルを一覧表示するボタンの説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> UndatedToolTip {
		get;
	}

	/// <summary>
	/// 日付のないファイルの件数を取得します。
	/// </summary>
	public BindableReactiveProperty<string> UndatedCountText {
		get;
	}

	/// <summary>
	/// 選択中の日または表示中の期間を一覧表示するボタンの文言を取得します。
	/// </summary>
	public BindableReactiveProperty<string> ShowInListText {
		get;
	}

	/// <summary>
	/// 選択中の日または表示中の期間に、一覧表示できるファイルがあるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanShowInList {
		get;
	}

	/// <summary>
	/// 前の月（年表示では前の年）に移るコマンドを取得します。
	/// </summary>
	public ReactiveCommand PreviousCommand {
		get;
	}

	/// <summary>
	/// 次の月（年表示では次の年）に移るコマンドを取得します。
	/// </summary>
	public ReactiveCommand NextCommand {
		get;
	}

	/// <summary>
	/// 今日を含む月（年表示では今年）に移るコマンドを取得します。
	/// </summary>
	public ReactiveCommand TodayCommand {
		get;
	}

	/// <summary>
	/// 選択中の日または表示中の期間のファイルを、グリッドで一覧表示するコマンドを取得します。
	/// </summary>
	public ReactiveCommand ShowInListCommand {
		get;
	}

	/// <summary>
	/// 日付のないファイルを、グリッドで一覧表示するコマンドを取得します。
	/// </summary>
	public ReactiveCommand ShowUndatedInListCommand {
		get;
	}

	/// <summary>
	/// 表示中の期間（年表示では年、月表示では月）を取得します。
	/// </summary>
	private CalendarPeriod DisplayedPeriod {
		get {
			var month = this._month ?? this.GetToday();
			return this._tabState.ViewerState.CalendarDisplayMode.Value == CalendarDisplayMode.Year
				? CalendarPeriod.YearOf(month)
				: CalendarPeriod.MonthOf(month);
		}
	}

	/// <summary>
	/// マスの選択の変更を反映します。
	/// </summary>
	/// <remarks>
	/// マスを作り直すと、選択が外れたという通知も届きます。作り直す前のマスについての通知は無視します。
	/// </remarks>
	/// <param name="selected">選択されたマス。選択が外れただけの場合は <c>null</c>。</param>
	/// <param name="deselected">選択が外れたマス。</param>
	public void ChangeSelectedCell(CalendarDayCell? selected, CalendarDayCell? deselected) {
		if (selected is not null) {
			if (this.IsCurrentCell(selected)) {
				this.SelectDay(selected.Date);
			}
		} else if (deselected is not null && this.IsCurrentCell(deselected) && ReferenceEquals(this.SelectedDayCell.Value, deselected)) {
			this.SelectDay(null);
		}
	}

	/// <summary>
	/// 前後の月（年表示では前後の年）に移ります。
	/// </summary>
	/// <param name="offset">移る数。負の場合は前に移ります。</param>
	public void MoveBy(int offset) {
		var months = this._tabState.ViewerState.CalendarDisplayMode.Value == CalendarDisplayMode.Year ? offset * 12 : offset;
		var month = this._month ?? this.GetToday();
		var target = (month.Year * 12) + month.Month - 1 + months;
		if (target / 12 is < 1 or > 9999) {
			return;
		}
		this.MoveTo(month.AddMonths(months));
	}

	/// <summary>
	/// 指定した月を月表示で開きます。
	/// </summary>
	/// <param name="month">開く月に含まれる日。</param>
	public void OpenMonth(DateOnly month) {
		this.MoveTo(month);
		this._tabState.ViewerState.CalendarDisplayMode.Value = CalendarDisplayMode.Month;
	}

	/// <summary>
	/// 年月の一覧で選んだ年または月に移ります。月を選んだ場合は月表示にします。
	/// 月表示で年を選んだ場合は、その年のファイルのある最も新しい月に移ります。
	/// </summary>
	/// <param name="item">選んだ行。</param>
	public void OpenIndexItem(CalendarIndexItem item) {
		ArgumentNullException.ThrowIfNull(item);
		if (item.Period.Month is { } month) {
			this.OpenMonth(new DateOnly(item.Period.Year, month, 1));
			return;
		}
		var latestMonth = this._calendar.GetMonths(item.Period.Year).LastOrDefault().Period.Month ?? 1;
		this.MoveTo(new DateOnly(item.Period.Year, latestMonth, 1));
	}

	/// <summary>
	/// 選択中の日または表示中の期間のファイルを、検索条件に加えて一覧表示します。1 件もない場合は何もしません。
	/// </summary>
	public void ShowInList() {
		if (this.CanShowInList.Value) {
			this.ShowInList(this._selectedDate is { } date ? CalendarPeriod.DayOf(date) : this.DisplayedPeriod);
		}
	}

	/// <summary>
	/// 期間を検索条件に加えて、一覧表示します。
	/// </summary>
	/// <param name="period">期間。日付のないファイルを一覧表示する場合は <c>null</c>。</param>
	private void ShowInList(CalendarPeriod? period) {
		var basis = this._tabState.ViewerState.CalendarDateBasis.Value;
		this.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => CalendarPeriodSearchCondition.ApplyToAllRows(list, basis, period));
		this.SwitchToFileListViewer();
	}

	/// <summary>
	/// 検索・表示の切り替え・設定の変更に合わせて、件数と表示を更新します。
	/// </summary>
	private void SubscribeChanges() {
		this._countRequested
			.SubscribeAwait(async (_, ct) => await this.CountAsync(ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
		this._cellsRequested
			.SubscribeAwait(async (_, ct) => await this.UpdateDayCellsAsync(ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
		// 検索の通知はスレッドプールで届くことがある
		this.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher.SearchRequested
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => {
				this._hasSearched = true;
				this.RequestCount();
			})
			.AddTo(this.CompositeDisposable);
		this._tabState.ViewerState.CalendarDateBasis
			.Skip(1)
			.Subscribe(_ => this.RequestCount())
			.AddTo(this.CompositeDisposable);
		this._tabState.ViewerState.CalendarDisplayMode
			.Skip(1)
			.Subscribe(_ => {
				this.SetSelectedDate(null);
				this.UpdateView();
			})
			.AddTo(this.CompositeDisposable);
		this.IsSelected
			.Skip(1)
			.Subscribe(isSelected => {
				if (isSelected) {
					this.OnShown();
				} else {
					this._fileSelector.Clear();
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 他のビューアから切り替えられたときに、カレンダーから加えた期間の条件を外して、その期間の月に戻します。
	/// </summary>
	private void OnShown() {
		if (!this._hasSearched) {
			// 検索条件が読み込まれる前。最初の検索の通知で数える
			return;
		}
		if (this.RemovePeriodConditions() is { } removed) {
			this.RestorePosition(removed);
			// 条件を外したことによる検索の通知で数え直す
			return;
		}
		// ほかのビューアで開いたファイルは検索し直さなくても増えるため、閲覧日時では毎回数え直す
		if (this._isStale || this._tabState.ViewerState.CalendarDateBasis.Value == CalendarDateBasis.ViewedTime) {
			this.RequestCount();
		} else {
			this.SelectFiles();
		}
	}

	/// <summary>
	/// カレンダーから加えた期間の条件を外します。
	/// </summary>
	/// <returns>外した条件。なければ <c>null</c>。</returns>
	private CalendarPeriodSearchCondition? RemovePeriodConditions() {
		// 条件がないときに検索し直したり、戻る・進むの履歴に残したりしないよう、先に写しで確かめる
		var removed = CalendarPeriodSearchCondition.RemoveFromAllRows([.. this._library.SearchConditions]);
		if (removed is not null) {
			this.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => CalendarPeriodSearchCondition.RemoveFromAllRows(list));
		}
		return removed;
	}

	/// <summary>
	/// 外した条件の期間を表示します。
	/// </summary>
	/// <param name="condition">外した条件。</param>
	private void RestorePosition(CalendarPeriodSearchCondition condition) {
		if (condition.Basis != this._tabState.ViewerState.CalendarDateBasis.Value
			|| condition.GetPeriod() is not { } period
			|| !period.TryGetRange(out var start, out _)) {
			return;
		}
		var date = DateOnly.FromDateTime(start);
		if (period.Month is not null || this._month?.Year != period.Year) {
			this._month = new DateOnly(date.Year, date.Month, 1);
		}
		this._selectedDate = period.Day is null ? null : date;
		this.UpdateView();
	}

	/// <summary>
	/// 日ごとの件数を数え直します。表示していない間は、次に表示したときに数え直します。
	/// </summary>
	private void RequestCount() {
		this._isStale = true;
		if (this._hasSearched && this.IsSelected.Value) {
			this._countRequested.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// 日ごとの件数を数えて、表示に反映します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	private async ValueTask CountAsync(CancellationToken cancellationToken) {
		this._isStale = false;
		try {
			ISearchCondition[] conditions = [.. this._library.SearchConditions];
			var basis = this._tabState.ViewerState.CalendarDateBasis.Value;
			// SQLite は同期的に読み取るため、UI スレッドを止めないように別スレッドで数える
			var calendar = await Task.Run(() => this._filesLoader.GetCalendarAsync(conditions, basis, cancellationToken), cancellationToken);
			if (cancellationToken.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this.ApplyCalendar(calendar);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 次の数え直しが始まった、またはタブが閉じられた
		} catch (Exception ex) {
			this._isStale = true;
			this._logger.LogError(ex, "カレンダーの件数の集計に失敗しました。");
		}
	}

	/// <summary>
	/// 数えた結果を表示に反映します。結果が変わって、見ていた月に 1 件もなくなった場合は、最も近い月に移ります。
	/// </summary>
	/// <param name="calendar">日ごとの集計結果。</param>
	private void ApplyCalendar(MediaCalendar calendar) {
		var previousCount = this._calendar.DatedCount;
		this._calendar = calendar;
		var month = this._month ?? this.GetToday();
		if ((this._month is null || calendar.DatedCount != previousCount) && calendar.GetCount(CalendarPeriod.MonthOf(month)) == 0) {
			month = calendar.FindNearestMonth(month) ?? month;
		}
		this._month = new DateOnly(month.Year, month.Month, 1);
		if (this._selectedDate is { } date && calendar.GetDay(date) is null) {
			this._selectedDate = null;
		}
		this.UpdateView();
		// 検索し直すと一覧の選択が外れるため、選んでいた日のファイルを選択し直す
		this.SelectFiles();
	}

	/// <summary>
	/// 指定した日を含む月（年表示では年）に移り、日の選択を外します。
	/// </summary>
	/// <param name="date">日付。</param>
	private void MoveTo(DateOnly date) {
		this._month = new DateOnly(date.Year, date.Month, 1);
		this.SetSelectedDate(null);
		this.UpdateView();
	}

	/// <summary>
	/// 日を選択します。
	/// </summary>
	/// <param name="date">選択する日。選択を外す場合は <c>null</c>。</param>
	private void SelectDay(DateOnly? date) {
		if (!this.SetSelectedDate(date)) {
			return;
		}
		this.SelectedDayCell.Value = this.FindSelectedCell();
		this.UpdateShowInList();
	}

	/// <summary>
	/// 選択中の日を変え、その日のファイルを選択します。
	/// </summary>
	/// <param name="date">選択する日。選択を外す場合は <c>null</c>。</param>
	/// <returns>選択が変わった場合は <c>true</c>。</returns>
	private bool SetSelectedDate(DateOnly? date) {
		if (this._selectedDate == date) {
			return false;
		}
		this._selectedDate = date;
		this.SelectFiles();
		return true;
	}

	/// <summary>
	/// 選択中の日のファイルを、詳細ペインの対象として選択します。
	/// </summary>
	private void SelectFiles() {
		if (!this.IsSelected.Value) {
			return;
		}
		if (this._selectedDate is not { } date || this._calendar.GetDay(date) is null) {
			this._fileSelector.Clear();
			return;
		}
		List<ISearchCondition> conditions = [.. this._library.SearchConditions];
		CalendarPeriodSearchCondition.ApplyToAllRows(conditions, this._tabState.ViewerState.CalendarDateBasis.Value, CalendarPeriod.DayOf(date));
		this._fileSelector.Select(conditions);
	}

	/// <summary>
	/// 表示中の期間に合わせて、見出し・年月の一覧・マスを作り直します。
	/// </summary>
	private void UpdateView() {
		var period = this.DisplayedPeriod;
		this.Title.Value = CalendarPeriodFormatter.Format(period, this._stringProvider);
		this.CountText.Value = this._layoutBuilder.FormatCount(this._calendar.GetCount(period));
		this.UpdateIndex(period);
		this.UpdateShowInList();
		if (period.Month is null) {
			this.MonthCards.Value = this._layoutBuilder.BuildYear(this._calendar, period.Year);
		} else {
			this._cellsRequested.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// 年月の一覧と、日付のないファイルの件数を更新します。
	/// </summary>
	/// <param name="period">表示中の期間。</param>
	private void UpdateIndex(CalendarPeriod period) {
		// 日付のないファイルのボタンが出ると一覧が低くなり、下端の行が隠れるため、一覧をスクロールする前に更新する
		this.HasUndatedItems.Value = this._calendar.UndatedCount > 0;
		this.UndatedCountText.Value = this._layoutBuilder.FormatCount(this._calendar.UndatedCount);
		// 移る先が前と同じ行のときも選択し直されるよう、いったん選択を外す
		this.SelectedIndexItem.Value = null;
		// 作り直すと一覧のスクロール位置が先頭に戻るため、内容が変わったときだけ差し替える
		var items = this._layoutBuilder.BuildIndex(this._calendar, period.Year);
		if (!items.SequenceEqual(this.IndexItems.Value)) {
			this.IndexItems.Value = items;
		}
		this.SelectedIndexItem.Value = this.IndexItems.Value.FirstOrDefault(x => x.Period == period);
	}

	/// <summary>
	/// 一覧表示するボタンの文言と、押せるかどうかを更新します。
	/// </summary>
	private void UpdateShowInList() {
		var (name, count) = this._selectedDate is { } date
			? (CalendarPeriodFormatter.FormatMonthDay(date), this._calendar.GetDay(date)?.Count ?? 0)
			: (CalendarPeriodFormatter.Format(this.DisplayedPeriod, this._stringProvider), this._calendar.GetCount(this.DisplayedPeriod));
		this.ShowInListText.Value = this._stringProvider.GetString("Calendar_ShowInListFormat", name);
		this.CanShowInList.Value = count > 0;
	}

	/// <summary>
	/// 月表示のマスを作り直します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	private async ValueTask UpdateDayCellsAsync(CancellationToken cancellationToken) {
		var calendar = this._calendar;
		var month = this._month ?? this.GetToday();
		var thumbnails = await this.ReadThumbnailsAsync(calendar, month, cancellationToken);
		if (cancellationToken.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		// 同じ内容のマスに変わったときも選択し直されるよう、いったん選択を外す
		this.SelectedDayCell.Value = null;
		this.DayCells.Value = this._layoutBuilder.BuildMonth(calendar, new DateOnly(month.Year, month.Month, 1), this.GetToday(), id => thumbnails.GetValueOrDefault(id));
		this.SelectedDayCell.Value = this.FindSelectedCell();
	}

	/// <summary>
	/// 月の日ごとの代表のファイルの、サムネイルを読み込みます。読み込めない場合は、サムネイルなしで表示します。
	/// </summary>
	/// <param name="calendar">日ごとの集計結果。</param>
	/// <param name="month">月。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ファイルの ID ごとのサムネイル。</returns>
	private async Task<Dictionary<long, CalendarDayThumbnail>> ReadThumbnailsAsync(MediaCalendar calendar, DateOnly month, CancellationToken cancellationToken) {
		var ids = Enumerable.Range(1, DateTime.DaysInMonth(month.Year, month.Month))
			.Select(x => calendar.GetDay(new DateOnly(month.Year, month.Month, x))?.RepresentativeId)
			.OfType<long>()
			.ToArray();
		if (ids.Length == 0) {
			return [];
		}
		try {
			var thumbnails = await Task.Run(() => this._filesLoader.GetCalendarThumbnailsAsync(ids, cancellationToken), cancellationToken);
			return thumbnails.ToDictionary(x => x.Key, x => new CalendarDayThumbnail(this.GetThumbnailUri(x.Value), x.Value.MediaType, x.Value.SourceWidth, x.Value.SourceHeight));
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			return [];
		} catch (Exception ex) {
			this._logger.LogError(ex, "カレンダーに出すサムネイルの読み込みに失敗しました。");
			return [];
		}
	}

	/// <summary>
	/// サムネイルのファイルの URI を取得します。
	/// </summary>
	/// <param name="thumbnail">サムネイルのファイル。</param>
	/// <returns>URI。</returns>
	private string GetThumbnailUri(CalendarThumbnail thumbnail) {
		return FileUriUtility.ToFileUri(this._filePathService.GetThumbnailAbsoluteFilePath(thumbnail.FileName, thumbnail.Size));
	}

	/// <summary>
	/// 選択中の日のマスを探します。
	/// </summary>
	/// <returns>マス。選択していない、または表示中の月にない場合は <c>null</c>。</returns>
	private CalendarDayCell? FindSelectedCell() {
		return this._selectedDate is { } date ? this.DayCells.Value.FirstOrDefault(x => x.Date == date) : null;
	}

	/// <summary>
	/// 今表示しているマスかどうかを判定します（作り直す前のマスは、内容が同じでも該当しません）。
	/// </summary>
	/// <param name="cell">マス。</param>
	/// <returns>今表示しているマスの場合は <c>true</c>。</returns>
	private bool IsCurrentCell(CalendarDayCell cell) {
		return this.DayCells.Value.Any(x => ReferenceEquals(x, cell));
	}

	/// <summary>
	/// 今日の日付を取得します。
	/// </summary>
	/// <returns>今日の日付。</returns>
	private DateOnly GetToday() {
		return DateOnly.FromDateTime(this._timeProvider.GetLocalNow().DateTime);
	}

	/// <summary>
	/// 日付の基準に合わせて切り替わる、日付のないファイルについての文言を作ります。
	/// </summary>
	/// <param name="takenTimeKey">撮影日時などのときのリソースキー。</param>
	/// <param name="viewedTimeKey">閲覧日時のときのリソースキー。</param>
	/// <returns>文言。</returns>
	private BindableReactiveProperty<string> CreateUndatedText(string takenTimeKey, string viewedTimeKey) {
		return this._tabState.ViewerState.CalendarDateBasis
			.Select(x => this._stringProvider.GetString(x == CalendarDateBasis.ViewedTime ? viewedTimeKey : takenTimeKey))
			.ToBindableReactiveProperty(string.Empty);
	}

	/// <summary>
	/// 状態モデルの値と連動する、選択肢の選択中の項目を作ります。
	/// </summary>
	/// <typeparam name="T">値の型。</typeparam>
	/// <param name="source">状態モデルの値。</param>
	/// <param name="options">選択肢。</param>
	/// <returns>選択中の項目。</returns>
	private BindableReactiveProperty<DisplayObject<T>?> CreateSelection<T>(ReactiveProperty<T> source, IReadOnlyList<DisplayObject<T>> options) where T : struct, Enum {
		return source.ToTwoWayBindableReactiveProperty(
			value => options.FirstOrDefault(x => x.Value.Equals(value)),
			// 選択肢の差し替えなどで選択が外れても、状態モデルの値は変えない
			option => option?.Value ?? source.Value,
			options.FirstOrDefault(x => x.Value.Equals(source.Value)),
			this.CompositeDisposable);
	}
}