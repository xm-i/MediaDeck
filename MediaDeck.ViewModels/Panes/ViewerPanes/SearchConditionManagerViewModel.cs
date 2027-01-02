using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 検索条件マネージャの ViewModel。
/// 適用中の検索条件一覧およびサジェスト候補の管理とディスパッチを行います。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class SearchConditionManagerViewModel : ViewModelBase {
	/// <summary>適用中の検索条件ごとに生成した ViewModel（条件が外されたら破棄する）</summary>
	private readonly List<SearchConditionViewModel> _conditionViewModels = [];

	/// <summary>多言語リソースプロバイダー（検索条件の表示文言の生成に使う）</summary>
	private readonly IStringProvider _stringProvider;

	/// <summary>アルバムリポジトリ（現在の検索条件をスマートアルバムとして保存するために使う）</summary>
	private readonly AlbumRepository _albumRepository;

	/// <summary>アプリケーション通知サービス（スマートアルバム保存完了通知に使う）</summary>
	private readonly IAppNotificationService _appNotificationService;

	/// <summary>適用中の検索条件のモデル一覧（検索欄から選んだ候補を直接追加する）</summary>
	private readonly ObservableList<ISearchCondition> _conditionModels;

	/// <summary>メディアコンテンツライブラリ（検索欄の候補の取得に使う）</summary>
	private readonly MediaContentLibrary _mediaContentLibrary;

	/// <summary>候補を絞り込んだ最後の入力</summary>
	private string _suggestionWord = string.Empty;

	/// <summary>候補の更新を予約済みかどうか</summary>
	private bool _isSuggestionRefreshScheduled;

	/// <summary>UI スレッドの同期コンテキスト（行の同期を、検索欄のコレクション変更通知の外で行うために使う）</summary>
	private readonly SynchronizationContext? _synchronizationContext;

	/// <summary>行の同期中かどうか（同期による行の変更を、利用者の追加として扱わないため）</summary>
	private bool _isSyncingRows;

	/// <summary>行の同期を予約済みかどうか</summary>
	private bool _isRowSyncScheduled;

	/// <summary>
	/// <see cref="SearchConditionManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaContentLibrary">メディアコンテンツライブラリ。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tagsManager">タグマネージャー。</param>
	/// <param name="navigationHistory">このタブの戻る・進むの履歴。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="albumRepository">アルバムリポジトリ。</param>
	/// <param name="appNotificationService">アプリケーション通知サービス。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	public SearchConditionManagerViewModel(
		MediaContentLibrary mediaContentLibrary,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		ITagsManager tagsManager,
		SearchNavigationHistory navigationHistory,
		IStringProvider stringProvider,
		AlbumRepository albumRepository,
		IAppNotificationService appNotificationService,
		CustomPropertiesManager customProperties) {
		this._stringProvider = stringProvider;
		this._albumRepository = albumRepository;
		this._appNotificationService = appNotificationService;
		this._mediaContentLibrary = mediaContentLibrary;
		this._conditionModels = mediaContentLibrary.SearchConditions;
		this._synchronizationContext = SynchronizationContext.Current;
		this.SearchConditions =
			mediaContentLibrary
				.SearchConditions
				.ToWritableNotifyCollectionChanged(this.CreateConditionViewModel,
					(SearchConditionViewModel scvm, ISearchCondition sc, ref bool setValue) => scvm.SearchCondition,
					SynchronizationContextCollectionEventDispatcher.Current)
				.AddTo(this.CompositeDisposable);

		// 検索条件が外されたら、その ViewModel を破棄する（以前は CompositeDisposable に積み続け、タブを閉じるまで残っていた）
		mediaContentLibrary.SearchConditions.ObserveChanged()
			.Subscribe(_ => this.DisposeRemovedConditionViewModels(mediaContentLibrary.SearchConditions))
			.AddTo(this.CompositeDisposable);
		Disposable.Create(() => {
			foreach (var vm in this._conditionViewModels) {
				vm.Dispose();
			}
			this._conditionViewModels.Clear();
		}).AddTo(this.CompositeDisposable);

		// OR の行: 条件の一覧を区切りで分けて行ごとに表示する（SyncRows より前に行へ渡すプロパティを初期化する）
		var conditions = mediaContentLibrary.SearchConditions;
		this.HasSearchConditionsToSave = conditions.ObserveChanged()
			.Select(_ => SearchConditionRows.HasSaveableConditions(conditions))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(SearchConditionRows.HasSaveableConditions(conditions))
			.AddTo(this.CompositeDisposable);
		this.SearchConditions.CollectionChanged += (_, _) => this.ScheduleRowSync();
		Disposable.Create(() => {
			foreach (var row in this.Rows) {
				row.Dispose();
			}
			this.Rows.Clear();
		}).AddTo(this.CompositeDisposable);
		this.SyncRows();

		// タグやフォルダが変わったら、出している候補を選び直す
		mediaContentLibrary.SearchConditionCandidates.ObserveChanged()
			.Subscribe(_ => this.ScheduleSuggestionRefresh())
			.AddTo(this.CompositeDisposable);
		Disposable.Create(() => {
			foreach (var vm in this.FilteredSearchConditionCandidates) {
				vm.Dispose();
			}
			this.FilteredSearchConditionCandidates.Clear();
		}).AddTo(this.CompositeDisposable);
		this.SearchConditionNotificationDispatcher = searchConditionNotificationDispatcher;

		this.GoBackCommand = navigationHistory.CanGoBack.ToReactiveCommand(navigationHistory.CanGoBack.CurrentValue).AddTo(this.CompositeDisposable);
		this.GoBackCommand.Subscribe(_ => navigationHistory.GoBack()).AddTo(this.CompositeDisposable);
		this.GoForwardCommand = navigationHistory.CanGoForward.ToReactiveCommand(navigationHistory.CanGoForward.CurrentValue).AddTo(this.CompositeDisposable);
		this.GoForwardCommand.Subscribe(_ => navigationHistory.GoForward()).AddTo(this.CompositeDisposable);

		this.RefreshCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RefreshCommand.Subscribe(_ => this.Reload()).AddTo(this.CompositeDisposable);

		this.HasRemovableConditions = conditions.ObserveChanged()
			.Select(_ => HasRemovableCondition(conditions))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(HasRemovableCondition(conditions))
			.AddTo(this.CompositeDisposable);
		this.IsFavoritesOnly = new BindableReactiveProperty<bool>(FavoriteSearchCondition.IsApplied(conditions)).AddTo(this.CompositeDisposable);
		conditions.ObserveChanged()
			.ObserveOnCurrentSynchronizationContext()
			// 切り替えの途中の状態に戻さないよう、通知された時点ではなく今の条件から求める
			.Subscribe(_ => this.IsFavoritesOnly.Value = FavoriteSearchCondition.IsApplied(conditions))
			.AddTo(this.CompositeDisposable);
		this.IsFavoritesOnly
			.Skip(1)
			.Where(x => x != FavoriteSearchCondition.IsApplied(conditions))
			.Subscribe(x => this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(x ? FavoriteSearchCondition.Apply : FavoriteSearchCondition.Remove))
			.AddTo(this.CompositeDisposable);

		this.ClearConditionsCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearConditionsCommand
			.Subscribe(_ => {
				this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list =>
					list.RemoveRange(list.Where(IsRemovableCondition).ToArray()));
			})
			.AddTo(this.CompositeDisposable);

		tagsManager.TagChanged?
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(tag => {
				RefreshTagDisplayTexts(this.SearchConditions, tag.TagId);
				RefreshTagDisplayTexts(this.FilteredSearchConditionCandidates, tag.TagId);
			})
			.AddTo(this.CompositeDisposable);

		tagsManager.Tags.ObserveChanged()
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => RefreshTagDisplayTexts(this.SearchConditions))
			.AddTo(this.CompositeDisposable);

		// カスタムプロパティや選択肢の名前を変えたときに、表示中の条件の名前も合わせる
		customProperties.Definitions
			.Skip(1)
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => {
				foreach (var vm in this.SearchConditions.Concat(this.FilteredSearchConditionCandidates).Where(x => x.SearchCondition is CustomPropertySearchCondition)) {
					vm.RefreshDisplayText();
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>適用中の検索条件一覧を取得します。</summary>
	public INotifyCollectionChangedSynchronizedViewList<SearchConditionViewModel> SearchConditions {
		get;
	}

	/// <summary>
	/// 検索欄の行（OR で結ぶ条件のまとまり）を取得します。常に 1 行以上あります。
	/// </summary>
	public ObservableCollection<SearchConditionRowViewModel> Rows {
		get;
	} = [];

	/// <summary>検索欄に出す候補の一覧（出す順）を取得します。</summary>
	public ObservableCollection<SearchConditionViewModel> FilteredSearchConditionCandidates {
		get;
	} = [];

	/// <summary>検索条件通知ディスパッチャを取得します。</summary>
	public ISearchConditionNotificationDispatcher SearchConditionNotificationDispatcher {
		get;
	}

	/// <summary>
	/// 適用中の検索条件の ViewModel を生成し、破棄の対象として記録します。
	/// </summary>
	/// <param name="condition">検索条件。</param>
	/// <returns>生成した ViewModel。</returns>
	private SearchConditionViewModel CreateConditionViewModel(ISearchCondition condition) {
		var vm = new SearchConditionViewModel(condition, this._stringProvider);
		this._conditionViewModels.Add(vm);
		return vm;
	}

	/// <summary>
	/// 適用中の検索条件から外された条件の ViewModel を破棄します。
	/// </summary>
	/// <param name="current">現在の検索条件一覧。</param>
	private void DisposeRemovedConditionViewModels(IEnumerable<ISearchCondition> current) {
		var remaining = current.ToHashSet<ISearchCondition>(ReferenceEqualityComparer.Instance);
		for (var i = this._conditionViewModels.Count - 1; i >= 0; i--) {
			var vm = this._conditionViewModels[i];
			if (!remaining.Contains(vm.SearchCondition)) {
				this._conditionViewModels.RemoveAt(i);
				vm.Dispose();
			}
		}
	}

	/// <summary>
	/// 入力文字列に基づいてサジェスト候補を選び直します。何も入力していない場合は、最近使った条件を候補にします。
	/// </summary>
	/// <param name="word">検索欄の入力。</param>
	/// <param name="row">入力先の行（省略時は先頭の行）。</param>
	public void RefreshSearchTokenCandidates(string word, SearchConditionRowViewModel? row = null) {
		this._suggestionWord = word.Trim();
		if (this._suggestionWord.Length > 0) {
			this.UpdateSuggestions(this._mediaContentLibrary.GetSearchSuggestions(this._suggestionWord, this._stringProvider));
			return;
		}
		this.UpdateSuggestions(this._mediaContentLibrary.GetRecentSearchSuggestions((row ?? this.Rows[0]).Items.Select(x => x.SearchCondition)));
	}

	/// <summary>
	/// 出しているサジェスト候補をすべて消します。条件を追加し終えたあとに、使い終わった候補が出直さないようにするために使います。
	/// </summary>
	public void ClearSearchTokenCandidates() {
		this._suggestionWord = string.Empty;
		this.UpdateSuggestions([]);
	}

	/// <summary>
	/// 検索欄に出す候補の一覧を、期待する並びに最小限の変更で合わせます。
	/// </summary>
	/// <param name="suggestions">出す候補。</param>
	private void UpdateSuggestions(IReadOnlyList<SearchConditionSuggestion> suggestions) {
		var items = this.FilteredSearchConditionCandidates;
		// 途中で一覧が空になると候補の表示が一瞬閉じるため、差し替えずに先頭から順に合わせ、余りを最後に取り除く
		for (var i = 0; i < suggestions.Count; i++) {
			var (condition, count, isRecent) = suggestions[i];
			var current = IndexOfCondition(items, condition, i);
			if (current < 0) {
				items.Insert(i, new SearchConditionViewModel(condition, this._stringProvider, isRecent));
			} else {
				if (current != i) {
					items.Move(current, i);
				}
				items[i].RefreshDisplayText();
			}
			items[i].UpdateCount(count);
		}
		while (items.Count > suggestions.Count) {
			var removed = items[^1];
			items.RemoveAt(items.Count - 1);
			removed.Dispose();
		}
	}

	/// <summary>
	/// 候補の一覧から、指定した検索条件の位置を探します。
	/// </summary>
	/// <param name="items">候補の一覧。</param>
	/// <param name="condition">探す検索条件。</param>
	/// <param name="startIndex">探し始める位置。</param>
	/// <returns>位置。見つからない場合は -1。</returns>
	private static int IndexOfCondition(ObservableCollection<SearchConditionViewModel> items, ISearchCondition condition, int startIndex) {
		for (var i = startIndex; i < items.Count; i++) {
			if (ReferenceEquals(items[i].SearchCondition, condition)) {
				return i;
			}
		}
		return -1;
	}

	/// <summary>
	/// 候補の更新を予約します。候補の元の一覧は 1 回の変化で何度も通知するため、まとめて 1 回だけ更新します。
	/// </summary>
	private void ScheduleSuggestionRefresh() {
		if (this._isSuggestionRefreshScheduled || !this.CanRefreshSuggestions()) {
			return;
		}
		if (this._synchronizationContext == null) {
			this.RefreshSearchTokenCandidates(this._suggestionWord);
			return;
		}
		this._isSuggestionRefreshScheduled = true;
		this._synchronizationContext.Post(_ => {
			this._isSuggestionRefreshScheduled = false;
			if (this.DisposeState == DisposeState.NotDisposed && this.CanRefreshSuggestions()) {
				this.RefreshSearchTokenCandidates(this._suggestionWord);
			}
		}, null);
	}

	/// <summary>
	/// 入力に一致した候補を出していて、元の一覧の変化に合わせて選び直してよいかどうかを判定します。
	/// </summary>
	/// <remarks>候補を出していないときに一覧を変えると、入力欄にフォーカスがあるだけで候補が開いてしまう。</remarks>
	/// <returns>選び直してよい場合は <see langword="true"/>。</returns>
	private bool CanRefreshSuggestions() {
		return this._suggestionWord.Length > 0 && this.FilteredSearchConditionCandidates.Count > 0;
	}

	/// <summary>
	/// 指定した一覧内のタグ検索条件の表示テキストを最新化します。
	/// </summary>
	/// <param name="viewModels">更新対象の ViewModel 列挙。</param>
	/// <param name="targetTagId">対象タグID（全タグ更新時は null）。</param>
	private static void RefreshTagDisplayTexts(IEnumerable<SearchConditionViewModel> viewModels, int? targetTagId = null) {
		foreach (var vm in viewModels) {
			if (vm.SearchCondition is TagSearchCondition tagCondition && (targetTagId == null || tagCondition.TagId == targetTagId.Value)) {
				vm.RefreshDisplayText();
			}
		}
	}

	/// <summary>
	/// 行を生成し、検索欄から候補が追加されたときの処理をつなぎます。
	/// </summary>
	/// <param name="isPending">まだ条件に反映していない行かどうか。</param>
	/// <returns>生成した行。</returns>
	private SearchConditionRowViewModel CreateRow(bool isPending) {
		var row = new SearchConditionRowViewModel(
			isPending,
			this.HasSearchConditionsToSave,
			this._stringProvider.GetString("Search_AddTokens.PlaceholderText"));
		row.Items.CollectionChanged += (_, e) => this.OnRowItemsChanged(row, e);
		return row;
	}

	/// <summary>
	/// 検索欄が行へ直接追加した候補（サジェストから選んだ条件）を、検索条件の一覧のその行に反映します。
	/// </summary>
	/// <param name="row">追加された行。</param>
	/// <param name="e">変更内容。</param>
	private void OnRowItemsChanged(SearchConditionRowViewModel row, NotifyCollectionChangedEventArgs e) {
		if (this._isSyncingRows || e.Action != NotifyCollectionChangedAction.Add || e.NewItems == null) {
			return;
		}
		var rowIndex = this.Rows.IndexOf(row);
		if (rowIndex < 0) {
			return;
		}
		if (row.IsPending) {
			row.IsPending = false;
		}
		foreach (var vm in e.NewItems.OfType<SearchConditionViewModel>()) {
			if (this._conditionModels.Contains(vm.SearchCondition)) {
				continue;
			}
			// 候補のインスタンスをそのまま入れる（未確定のプロパティ条件は、このインスタンスを目印に確定後の条件へ置き換える）
			SearchConditionRows.AddToRow(this._conditionModels, rowIndex, vm.SearchCondition);
			this._mediaContentLibrary.RecordRecentSearchCondition(vm.SearchCondition);
		}
		SearchConditionRows.Normalize(this._conditionModels);
		// 検索欄のコレクション変更通知の中では行を書き換えられないため、同期は後で行う
		this.ScheduleRowSync();
	}

	/// <summary>
	/// 行の同期を予約します。同期コンテキストがない場合はすぐに同期します。
	/// </summary>
	private void ScheduleRowSync() {
		if (this._synchronizationContext == null) {
			this.SyncRows();
			return;
		}
		if (this._isRowSyncScheduled) {
			return;
		}
		this._isRowSyncScheduled = true;
		this._synchronizationContext.Post(_ => {
			this._isRowSyncScheduled = false;
			if (this.DisposeState == DisposeState.NotDisposed) {
				this.SyncRows();
			}
		}, null);
	}

	/// <summary>
	/// 適用中の検索条件の一覧に合わせて、行と行の中の条件を最小限の変更で更新します。
	/// </summary>
	private void SyncRows() {
		this._isSyncingRows = true;
		try {
			var groups = new List<List<SearchConditionViewModel>> { new() };
			foreach (var vm in this.SearchConditions) {
				if (vm.SearchCondition is OrSeparatorSearchCondition) {
					groups.Add([]);
				} else {
					groups[^1].Add(vm);
				}
			}

			// 「＋ OR」で足したばかりの行は、条件の一覧にはまだないので末尾に残す
			// ただし、左ペインなどからその行へ直接条件が追加されてモデル側の行数が増えた場合は確定行へ昇格させる
			var pendingRow = this.Rows.Count > 0 && this.Rows[^1].IsPending ? this.Rows[^1] : null;
			var modelRowCount = this.Rows.Count - (pendingRow == null ? 0 : 1);
			if (pendingRow != null && groups.Count > modelRowCount) {
				pendingRow.IsPending = false;
				pendingRow = null;
				modelRowCount = this.Rows.Count;
			}
			while (modelRowCount > groups.Count) {
				var removed = this.Rows[modelRowCount - 1];
				this.Rows.RemoveAt(modelRowCount - 1);
				removed.Dispose();
				modelRowCount--;
			}
			while (modelRowCount < groups.Count) {
				this.Rows.Insert(modelRowCount, this.CreateRow(false));
				modelRowCount++;
			}
			for (var i = 0; i < groups.Count; i++) {
				SyncItems(this.Rows[i].Items, groups[i]);
			}
			this.UpdateRowPositions();
		} finally {
			this._isSyncingRows = false;
		}
	}

	/// <summary>
	/// 行の中の条件を、期待する並びに最小限の変更で合わせます。
	/// </summary>
	/// <param name="items">行の条件。</param>
	/// <param name="expected">期待する並び。</param>
	private static void SyncItems(ObservableCollection<SearchConditionViewModel> items, List<SearchConditionViewModel> expected) {
		for (var i = items.Count - 1; i >= 0; i--) {
			if (!expected.Contains(items[i])) {
				items.RemoveAt(i);
			}
		}
		for (var i = 0; i < expected.Count; i++) {
			if (i < items.Count && ReferenceEquals(items[i], expected[i])) {
				continue;
			}
			var current = items.IndexOf(expected[i]);
			if (current >= 0) {
				items.RemoveAt(current);
			}
			items.Insert(i, expected[i]);
		}
	}

	/// <summary>
	/// 各行が先頭かどうかを更新します。
	/// </summary>
	private void UpdateRowPositions() {
		for (var i = 0; i < this.Rows.Count; i++) {
			this.Rows[i].IsFirst.Value = i == 0;
		}
	}

	/// <summary>
	/// 行の番号を取得します。行が指定されないか見つからない場合は先頭の行とします。
	/// </summary>
	/// <param name="row">行。</param>
	/// <returns>行の番号。</returns>
	private int ResolveRowIndex(SearchConditionRowViewModel? row) {
		if (row == null) {
			return 0;
		}
		var index = this.Rows.IndexOf(row);
		if (index < 0) {
			return 0;
		}
		if (row.IsPending) {
			row.IsPending = false;
		}
		return index;
	}

	/// <summary>手動リロードを実行する（Dispatcher 経由で検索を発火する）。</summary>
	public void Reload() {
		this.SearchConditionNotificationDispatcher.ReloadRequested.OnNext(Unit.Default);
	}

	/// <summary>
	/// 除外の条件を表す先頭の記号。IME で入力される全角のハイフンマイナス「－」とマイナス記号「−」も受け付ける。
	/// </summary>
	private static readonly char[] ExclusionPrefixes = ['-', '\uFF0D', '\u2212'];

	/// <summary>
	/// 検索欄の区切り（半角の「,」はツールキット側で扱う）に加えて受け付ける、日本語・中国語の IME で入力される区切り。
	/// 読点「、」、半角の読点「､」、全角のカンマ「，」。
	/// </summary>
	private static readonly char[] ExtraTokenDelimiters = ['\u3001', '\uFF64', '\uFF0C'];

	/// <summary>
	/// 単語検索条件を指定した行に追加します。先頭が「-」（全角の「－」も可）の単語は、その単語を含まないものを探す除外の条件にします。
	/// </summary>
	/// <param name="word">検索する単語。</param>
	/// <param name="row">追加先の行（省略時は先頭の行）。</param>
	public void AddWordCondition(string word, SearchConditionRowViewModel? row = null) {
		if (string.IsNullOrWhiteSpace(word)) {
			return;
		}
		var trimmed = word.Trim();
		var isExcluded = trimmed.Length > 1 && Array.IndexOf(ExclusionPrefixes, trimmed[0]) >= 0;
		var condition = new WordSearchCondition { Word = isExcluded ? trimmed[1..].TrimStart() : trimmed, IsExcluded = isExcluded };
		var rowIndex = this.ResolveRowIndex(row);
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => SearchConditionRows.AddToRow(list, rowIndex, condition));
		this._mediaContentLibrary.RecordRecentSearchCondition(condition);
	}

	/// <summary>
	/// 検索欄の入力に IME の区切り（「、」「，」など）が含まれていれば、区切りまでの単語を単語検索条件として追加します。
	/// </summary>
	/// <param name="text">検索欄の入力。</param>
	/// <param name="row">追加先の行（省略時は先頭の行）。</param>
	/// <param name="remainder">最後の区切りより後ろの、入力中の文字列。区切りがない場合は <paramref name="text"/> のまま。</param>
	/// <returns>区切りが含まれていた場合は <see langword="true"/>。</returns>
	public bool TryAddDelimitedWordConditions(string text, SearchConditionRowViewModel? row, out string remainder) {
		var words = SplitByExtraDelimiters(text, out remainder);
		if (words is null) {
			return false;
		}
		foreach (var word in words) {
			this.AddWordCondition(word, row);
		}
		return true;
	}

	/// <summary>
	/// 入力を IME の区切り（「、」「，」など）で分け、確定した単語と入力中の残りを返します。
	/// </summary>
	/// <param name="text">検索欄の入力。</param>
	/// <param name="remainder">最後の区切りより後ろの、入力中の文字列。区切りがない場合は <paramref name="text"/> のまま。</param>
	/// <returns>区切りまでの空でない単語。区切りがない場合は <see langword="null"/>。</returns>
	internal static IReadOnlyList<string>? SplitByExtraDelimiters(string? text, out string remainder) {
		remainder = text ?? string.Empty;
		var lastIndex = remainder.LastIndexOfAny(ExtraTokenDelimiters);
		if (lastIndex < 0) {
			return null;
		}
		var words = remainder[..lastIndex]
			.Split(ExtraTokenDelimiters, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		remainder = remainder[(lastIndex + 1)..];
		return words;
	}

	/// <summary>
	/// 指定した検索条件の除外を切り替えます。
	/// </summary>
	/// <param name="condition">対象の検索条件 ViewModel。</param>
	public void ToggleExcluded(SearchConditionViewModel condition) {
		if (condition.SearchCondition is not IExcludableSearchCondition excludable) {
			return;
		}
		var replacement = excludable.WithExcluded(!excludable.IsExcluded);
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(excludable);
			if (index >= 0) {
				list[index] = replacement;
			}
		});
	}

	/// <summary>
	/// 「＋ OR」: 条件を入力する新しい行を末尾に追加します。追加したばかりの行が既にあれば追加しません。
	/// </summary>
	/// <returns>入力先の行。</returns>
	public SearchConditionRowViewModel AddOrRow() {
		var last = this.Rows[^1];
		if (last.IsPending) {
			return last;
		}
		var row = this.CreateRow(true);
		this.Rows.Add(row);
		this.UpdateRowPositions();
		return row;
	}

	/// <summary>
	/// 指定した行を、その行の条件ごと削除します（先頭の行は削除しない）。
	/// </summary>
	/// <param name="row">削除する行。</param>
	public void RemoveRow(SearchConditionRowViewModel row) {
		var rowIndex = this.Rows.IndexOf(row);
		if (rowIndex <= 0) {
			return;
		}
		if (row.IsPending) {
			this.Rows.Remove(row);
			row.Dispose();
			this.UpdateRowPositions();
			return;
		}
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			SearchConditionRows.RemoveRow(list, rowIndex);
		});
	}

	/// <summary>
	/// 指定した検索条件を削除します。
	/// </summary>
	/// <param name="condition">削除対象の検索条件 ViewModel。</param>
	public void RemoveCondition(SearchConditionViewModel condition) {
		this.SearchConditionNotificationDispatcher.RemoveRequest.OnNext(condition.SearchCondition);
	}

	/// <summary>
	/// 指定した検索条件を削除します。
	/// </summary>
	/// <param name="condition">削除対象の検索条件。</param>
	public void RemoveCondition(ISearchCondition condition) {
		this.SearchConditionNotificationDispatcher.RemoveRequest.OnNext(condition);
	}

	/// <summary>
	/// 未確定のプロパティ検索条件スタブを、確定したプロパティ検索条件に置換します。
	/// </summary>
	/// <param name="stub">置換対象の未確定スタブ。</param>
	/// <param name="propertyName">プロパティ名。</param>
	/// <param name="op">比較演算子。</param>
	/// <param name="rawValue">入力値の文字列表現。</param>
	public void ConfigurePropertyCondition(ISearchCondition stub, string propertyName, SearchTypeComparison op, string rawValue) {
		var condition = new PropertySearchCondition {
			PropertyName = propertyName,
			Operator = op,
			Value = rawValue,
			IsConfigured = true,
		};
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			if (index >= 0) {
				list.RemoveAt(index);
				list.Insert(index, condition);
			}
		});
		this._mediaContentLibrary.RecordRecentSearchCondition(condition);
	}

	/// <summary>
	/// 指定されたアイテムが未確定のプロパティ検索条件スタブである場合、対応するプロパティ記述情報を取得します。
	/// </summary>
	/// <param name="item">判定対象のアイテム。</param>
	/// <param name="stub">未確定のプロパティ検索条件スタブ。</param>
	/// <param name="descriptor">プロパティ記述情報。</param>
	/// <returns>未確定のプロパティ検索条件スタブであり、記述子が存在する場合は <c>true</c>。</returns>
	public bool TryGetUnconfiguredPropertyDescriptor(
		object? item,
		[NotNullWhen(true)] out ISearchCondition? stub,
		[NotNullWhen(true)] out MediaItemPropertyDescriptor? descriptor) {
		if (item is SearchConditionViewModel { SearchCondition: PropertySearchCondition { IsConfigured: false } propertyStub }) {
			descriptor = MediaItemPropertyCatalog.Find(propertyStub.PropertyName);
			if (descriptor != null) {
				stub = propertyStub;
				return true;
			}
			this.RemoveCondition(propertyStub);
		}
		stub = null;
		descriptor = null;
		return false;
	}

	/// <summary>
	/// 未確定のメタデータ検索条件スタブを、確定したメタデータ検索条件に置換します。
	/// </summary>
	/// <param name="stub">置換対象の未確定スタブ。</param>
	/// <param name="key">メタデータキー（空欄なら全キー対象）。</param>
	/// <param name="op">比較演算子。</param>
	/// <param name="value">検索値。</param>
	public void ConfigureMetadataCondition(ISearchCondition stub, string key, SearchTypeComparison op, string value) {
		var condition = new MetadataSearchCondition {
			Key = key,
			Operator = op,
			Value = value,
			IsConfigured = true,
		};
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			if (index >= 0) {
				list.RemoveAt(index);
				list.Insert(index, condition);
			}
		});
		this._mediaContentLibrary.RecordRecentSearchCondition(condition);
	}

	/// <summary>
	/// 指定されたアイテムが未確定のメタデータ検索条件スタブである場合、そのスタブを取得します。
	/// </summary>
	/// <param name="item">判定対象のアイテム。</param>
	/// <param name="stub">未確定のメタデータ検索条件スタブ。</param>
	/// <returns>未確定のメタデータ検索条件スタブである場合は <c>true</c>。</returns>
	public bool TryGetUnconfiguredMetadataStub(
		object? item,
		[NotNullWhen(true)] out ISearchCondition? stub) {
		if (item is SearchConditionViewModel { SearchCondition: MetadataSearchCondition { IsConfigured: false } metadataStub }) {
			stub = metadataStub;
			return true;
		}
		stub = null;
		return false;
	}

	/// <summary>
	/// 未確定のカスタムプロパティ検索条件スタブを、演算子と値を決めた検索条件に置換します。
	/// </summary>
	/// <param name="stub">置換対象の未確定スタブ。</param>
	/// <param name="searchOperator">演算子。</param>
	/// <param name="value">比べる値。</param>
	public void ConfigureCustomPropertyCondition(CustomPropertySearchCondition stub, CustomPropertySearchOperator searchOperator, string value) {
		var condition = stub.Configure(searchOperator, value);
		this.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			if (index >= 0) {
				list[index] = condition;
			}
		});
		this._mediaContentLibrary.RecordRecentSearchCondition(condition);
	}

	/// <summary>
	/// 指定されたアイテムが未確定のカスタムプロパティ検索条件スタブである場合、そのスタブとカスタムプロパティの設定を取得します。
	/// </summary>
	/// <param name="item">判定対象のアイテム。</param>
	/// <param name="stub">未確定のカスタムプロパティ検索条件スタブ。</param>
	/// <param name="definition">カスタムプロパティの設定。</param>
	/// <returns>未確定のカスタムプロパティ検索条件スタブである場合は <c>true</c>。</returns>
	public bool TryGetUnconfiguredCustomPropertyStub(
		object? item,
		[NotNullWhen(true)] out CustomPropertySearchCondition? stub,
		[NotNullWhen(true)] out CustomPropertyDefinition? definition) {
		if (item is SearchConditionViewModel { SearchCondition: CustomPropertySearchCondition { IsConfigured: false } customPropertyStub }) {
			definition = customPropertyStub.FindDefinition();
			if (definition != null) {
				stub = customPropertyStub;
				return true;
			}
			this.RemoveCondition(customPropertyStub);
		}
		stub = null;
		definition = null;
		return false;
	}

	/// <summary>
	/// 検索条件の変更を通知します。
	/// </summary>
	public void NotifySearchConditionChanged() {
		this.SearchConditionNotificationDispatcher.SearchConditionChanged.OnNext(Unit.Default);
	}

	/// <summary>
	/// 1 つ前の検索条件に戻るコマンドを取得します（戻れないときは実行できない）。
	/// </summary>
	public ReactiveCommand GoBackCommand {
		get;
	}

	/// <summary>
	/// 1 つ先の検索条件に進むコマンドを取得します（進めないときは実行できない）。
	/// </summary>
	public ReactiveCommand GoForwardCommand {
		get;
	}

	/// <summary>
	/// リロードを実行するコマンドを取得します。
	/// </summary>
	public ReactiveCommand RefreshCommand {
		get;
	}

	/// <summary>
	/// フォルダ・アルバムの選択以外の検索条件（単語・タグ・プロパティなど）が適用されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasRemovableConditions {
		get;
	}

	/// <summary>
	/// お気に入りだけを表示しているかどうかを取得・設定します。設定すると、検索条件に「お気に入り」を付け外しします。
	/// </summary>
	public BindableReactiveProperty<bool> IsFavoritesOnly {
		get;
	}

	/// <summary>
	/// スマートアルバムとして保存できる検索条件（OR 区切りおよび未確定スタブ以外）があるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasSearchConditionsToSave {
		get;
	}

	/// <summary>
	/// 現在の検索条件をスマートアルバムとして保存し、成功時は対象ウィンドウへ通知します。
	/// </summary>
	/// <param name="path">作成するスマートアルバムのパス。</param>
	/// <returns>保存処理の結果。</returns>
	public async Task<SmartAlbumSaveResult> SaveCurrentSearchAsSmartAlbumAsync(string path) {
		var snapshot = SearchConditionRows.CreateSaveableSnapshot(this._conditionModels);
		if (snapshot.Count == 0) {
			return SmartAlbumSaveResult.NoConditions;
		}
		var created = await this._albumRepository.CreateSmartAlbumAsync(path, snapshot);
		if (!created) {
			return SmartAlbumSaveResult.DuplicatePath;
		}
		var displayPath = AlbumRepository.NormalizePath(path);
		this._appNotificationService.Notify(AppNotification.Success(
			this._stringProvider.GetString("AlbumRepository_SmartAlbumSaved", displayPath)));
		return SmartAlbumSaveResult.Created;
	}

	/// <summary>
	/// フォルダ・アルバムの選択を残して、それ以外の検索条件をすべて外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearConditionsCommand {
		get;
	}

	/// <summary>
	/// 検索行が 2 行以上あるかどうかを取得します（未確定の空行を含む）。
	/// </summary>
	public bool HasMultipleRows {
		get {
			return this.Rows.Count > 1;
		}
	}

	/// <summary>
	/// 「＋ OR」で足したまま、まだ条件を入れていない行を取り除きます（今の条件をすべて外して検索し直すときに使う）。
	/// </summary>
	public void RemovePendingRow() {
		if (this.Rows[^1].IsPending) {
			this.RemoveRow(this.Rows[^1]);
		}
	}

	/// <summary>
	/// 適用中の検索条件に、指定した条件を満たすものが含まれているかどうかを判定します。
	/// </summary>
	/// <param name="predicate">判定条件。</param>
	/// <returns>1 件以上含まれていれば <c>true</c>。</returns>
	public bool HasCondition(Func<ISearchCondition, bool> predicate) {
		return this._conditionModels.Any(predicate);
	}

	/// <summary>
	/// 左ペインなどから検索条件を適用する際の行選択肢一覧を生成します。
	/// </summary>
	/// <returns>各行・新規 OR 行・全行適用の選択肢一覧。</returns>
	public IReadOnlyList<SearchConditionRowOption> GetRowTargetOptions() {
		var options = new List<SearchConditionRowOption>(this.Rows.Count + 2);
		for (var i = 0; i < this.Rows.Count; i++) {
			var row = this.Rows[i];
			var label = row.Items.Count == 0
				? this._stringProvider.GetString("SearchRowMenu_EmptyRowFormat", i + 1)
				: this._stringProvider.GetString("SearchRowMenu_RowFormat", i + 1, FormatRowSummary(row.Items, this._stringProvider));
			options.Add(new SearchConditionRowOption(SearchConditionRowTarget.ForRow(i), label));
		}

		// 末尾が既に未確定の空行である場合は重複追加を避けるため「新しい OR 行に追加」を出さない
		if (this.Rows.Count == 0 || !this.Rows[^1].IsPending) {
			options.Add(new SearchConditionRowOption(
				SearchConditionRowTarget.ForNewRow(),
				this._stringProvider.GetString("SearchRowMenu_NewRow")));
		}

		options.Add(new SearchConditionRowOption(
			SearchConditionRowTarget.ForAllRows(this.Rows.Count),
			this._stringProvider.GetString("SearchRowMenu_AllRows")));
		return options;
	}

	/// <summary>
	/// メニュー表示用に、行内の条件を短い要約文字列へ整形します。
	/// </summary>
	/// <param name="items">行内の条件 ViewModel 一覧。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー（一覧の区切りの取得に使う）。</param>
	/// <returns>要約文字列。</returns>
	private static string FormatRowSummary(ObservableCollection<SearchConditionViewModel> items, IStringProvider stringProvider) {
		const int maxTokens = 3;
		const int maxLength = 36;
		var parts = new List<string>(Math.Min(items.Count, maxTokens));
		for (var i = 0; i < items.Count && i < maxTokens; i++) {
			var vm = items[i];
			var token = vm.SearchCondition is PropertySearchCondition or CustomPropertySearchCondition or MetadataSearchCondition
				? $"{vm.KindName.Value} {vm.Value.Value}"
				: !string.IsNullOrEmpty(vm.Value.Value) ? vm.Value.Value : vm.KindName.Value;
			if (vm.IsExcluded) {
				token = $"-{token}";
			}
			parts.Add(token);
		}
		var separator = stringProvider.GetListSeparator();
		var summary = string.Join(separator, parts);
		if (items.Count > maxTokens) {
			summary = $"{summary}{separator}…";
		}
		return summary.Length > maxLength ? $"{summary[..(maxLength - 1)]}…" : summary;
	}

	/// <summary>
	/// 一括クリアの対象となる検索条件かどうかを判定します。
	/// </summary>
	/// <remarks>フォルダ・アルバムの選択や OR 区切り自体はクリアの対象外とする。</remarks>
	/// <param name="condition">検索条件。</param>
	/// <returns>クリアの対象であれば true。</returns>
	private static bool IsRemovableCondition(ISearchCondition condition) {
		return condition is not IRepositorySearchCondition and not OrSeparatorSearchCondition;
	}

	/// <summary>
	/// 一括クリアの対象となる検索条件が含まれているかどうかを判定します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧。</param>
	/// <returns>対象が 1 件以上あれば true。</returns>
	private static bool HasRemovableCondition(IEnumerable<ISearchCondition> conditions) {
		return conditions.Any(IsRemovableCondition);
	}
}