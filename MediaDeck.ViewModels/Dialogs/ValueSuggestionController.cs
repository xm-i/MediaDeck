using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Core.Services.PropertyValues;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Dialogs;

/// <summary>
/// ダイアログ内の値入力欄におけるサジェスト候補の非同期読み込み・メモリ内絞り込み・DB 再検索を制御します。
/// </summary>
internal sealed class ValueSuggestionController : DisposableBase {
	/// <summary>
	/// サジェスト一覧へ表示する最大候補件数。
	/// </summary>
	public const int MaxSuggestions = 50;

	/// <summary>
	/// 初回ロード時にプロバイダーへ要求する最大候補件数。
	/// </summary>
	public const int InitialFetchLimit = PropertyValueSuggestionProvider.InitialCacheLimit;

	/// <summary>
	/// 全件未網羅時の DB 再検索にかける既定のデバウンス時間。
	/// </summary>
	public static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(150);

	private readonly ILogger _logger;
	private readonly TimeSpan _debounceDelay;
	private readonly CancellationTokenSource _disposeCts = new();
	private CancellationTokenSource? _initialLoadCts;
	private CancellationTokenSource? _filterCts;
	private Func<string?, int, CancellationToken, Task<PropertyValueSuggestionResult>>? _loader;
	private IReadOnlyList<string> _initialValues = [];
	private bool _isComplete;
	private bool _hasLoadedInitial;
	private string _filterText = string.Empty;

	/// <summary>
	/// <see cref="ValueSuggestionController"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logger">ロガー。</param>
	/// <param name="debounceDelay">DB 再検索のデバウンス時間（省略時は <see cref="DefaultDebounceDelay"/>）。</param>
	public ValueSuggestionController(ILogger logger, TimeSpan? debounceDelay = null) {
		this._logger = logger;
		this._debounceDelay = debounceDelay ?? DefaultDebounceDelay;
		this.Suggestions = new BindableReactiveProperty<IReadOnlyList<string>>([]).AddTo(this.CompositeDisposable);
		this.IsLoading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// AutoSuggestBox に表示する候補一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<string>> Suggestions {
		get;
	}

	/// <summary>
	/// 候補一覧を読み込み中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
		get;
	}

	/// <summary>
	/// 現在進行中の初回ロードまたはフィルタ問い合わせタスクを取得します（テストでの決定的待機用）。
	/// </summary>
	internal Task PendingTask {
		get;
		private set;
	} = Task.CompletedTask;

	/// <summary>
	/// 指定されたローダーを用いて初回候補一覧を非同期に読み込みます。
	/// </summary>
	/// <param name="loader">絞り込み文字列と最大件数を受け取って候補を返す関数。</param>
	/// <returns>読み込み完了（必要時は継続するフィルタ検索完了を含む）を表すタスク。</returns>
	public Task LoadAsync(Func<string?, int, CancellationToken, Task<PropertyValueSuggestionResult>> loader) {
		ArgumentNullException.ThrowIfNull(loader);
		if (this.DisposeState != DisposeState.NotDisposed) {
			return Task.CompletedTask;
		}

		this.CancelInitialLoad();
		this.CancelFilterLoad();
		this._loader = loader;
		this._hasLoadedInitial = false;
		this._isComplete = false;
		this._initialValues = [];
		this.Suggestions.Value = [];

		var task = this.LoadInitialCoreAsync(loader);
		this.PendingTask = task;
		return task;
	}

	/// <summary>
	/// ユーザー直接入力による絞り込み文字列を更新し、候補一覧を再計算または再検索します。
	/// 候補の矢印キー選択によるテキスト変更では呼び出さないこと。
	/// </summary>
	/// <param name="text">ユーザーが入力した検索文字列。</param>
	public void UpdateFilter(string? text) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._filterText = text ?? string.Empty;
		if (!this._hasLoadedInitial) {
			return;
		}
		if (this._isComplete || string.IsNullOrWhiteSpace(this._filterText)) {
			this.CancelFilterLoad();
			this.UpdateLoadingState();
			this.ApplyInMemoryFilter();
			return;
		}
		this.CancelFilterLoad();
		var loader = this._loader;
		if (loader is null) {
			this.UpdateLoadingState();
			return;
		}
		this.PendingTask = this.StartFilteredQuery(loader, this._filterText, immediate: false);
	}

	/// <summary>
	/// 進行中の問い合わせをキャンセルし、候補・絞り込み状態を初期化します。
	/// </summary>
	public void Reset() {
		this.CancelInitialLoad();
		this.CancelFilterLoad();
		this._loader = null;
		this._initialValues = [];
		this._isComplete = false;
		this._hasLoadedInitial = false;
		this._filterText = string.Empty;
		if (!this.Suggestions.IsDisposed) {
			this.Suggestions.Value = [];
		}
		if (!this.IsLoading.IsDisposed) {
			this.IsLoading.Value = false;
		}
		this.PendingTask = Task.CompletedTask;
	}

	/// <summary>
	/// 初回候補一覧を読み込み、必要であればロード中に入力されたフィルタで即時 DB 検索へ移行します。
	/// </summary>
	/// <param name="loader">候補取得関数。</param>
	/// <returns>読み込みタスク。</returns>
	private async Task LoadInitialCoreAsync(Func<string?, int, CancellationToken, Task<PropertyValueSuggestionResult>> loader) {
		var loadCts = CancellationTokenSource.CreateLinkedTokenSource(this._disposeCts.Token);
		this._initialLoadCts = loadCts;
		var token = loadCts.Token;
		this.IsLoading.Value = true;
		Task? followUpTask = null;

		try {
			// 完了後に UI スレッドへ戻って BindableReactiveProperty を更新するため ConfigureAwait(false) は付けない
			var result = await loader(null, InitialFetchLimit, token);
			if (token.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed || !ReferenceEquals(this._initialLoadCts, loadCts)) {
				return;
			}
			this._initialValues = result.Values;
			this._isComplete = result.IsComplete;
			this._hasLoadedInitial = true;

			if (string.IsNullOrWhiteSpace(this._filterText) || this._isComplete) {
				this.ApplyInMemoryFilter();
			} else {
				this._initialLoadCts = null;
				followUpTask = this.StartFilteredQuery(loader, this._filterText, immediate: true);
				this.PendingTask = followUpTask;
			}
		} catch (OperationCanceledException) {
			// 再初期化・キャンセル・ダイアログ終了時のキャンセルは無視する
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "プロパティ値候補の読み込みに失敗しました。");
			if (!token.IsCancellationRequested && this.DisposeState == DisposeState.NotDisposed && ReferenceEquals(this._initialLoadCts, loadCts)) {
				this._initialValues = [];
				this._isComplete = false;
				this._hasLoadedInitial = false;
				this.Suggestions.Value = [];
			}
		} finally {
			if (ReferenceEquals(this._initialLoadCts, loadCts)) {
				this._initialLoadCts = null;
			}
			loadCts.Dispose();
			this.UpdateLoadingState();
		}

		if (followUpTask is not null) {
			await followUpTask;
		}
	}

	/// <summary>
	/// DB へのフィルタ付き再検索を開始します。
	/// </summary>
	/// <param name="loader">候補取得関数。</param>
	/// <param name="filterText">絞り込み文字列。</param>
	/// <param name="immediate">デバウンスをスキップして即座に問い合わせる場合は <see langword="true"/>。</param>
	/// <returns>再検索タスク。</returns>
	private async Task StartFilteredQuery(
		Func<string?, int, CancellationToken, Task<PropertyValueSuggestionResult>> loader,
		string filterText,
		bool immediate) {
		var filterCts = CancellationTokenSource.CreateLinkedTokenSource(this._disposeCts.Token);
		this._filterCts = filterCts;
		var token = filterCts.Token;
		this.IsLoading.Value = true;

		try {
			if (!immediate && this._debounceDelay > TimeSpan.Zero) {
				await Task.Delay(this._debounceDelay, token);
			}
			if (token.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed || !ReferenceEquals(this._filterCts, filterCts)) {
				return;
			}
			// 完了後に UI スレッドへ戻って BindableReactiveProperty を更新するため ConfigureAwait(false) は付けない
			var result = await loader(filterText, MaxSuggestions, token);
			if (token.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed || !ReferenceEquals(this._filterCts, filterCts)) {
				return;
			}
			this.Suggestions.Value = result.Values.Count <= MaxSuggestions
				? result.Values
				: result.Values.Take(MaxSuggestions).ToArray();
		} catch (OperationCanceledException) {
			// 後続入力・リセット・ダイアログ終了時のキャンセルは無視する
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "プロパティ値候補の絞り込み読み込みに失敗しました。");
			if (!token.IsCancellationRequested && this.DisposeState == DisposeState.NotDisposed && ReferenceEquals(this._filterCts, filterCts)) {
				this.Suggestions.Value = [];
			}
		} finally {
			if (ReferenceEquals(this._filterCts, filterCts)) {
				this._filterCts = null;
			}
			filterCts.Dispose();
			this.UpdateLoadingState();
		}
	}

	/// <summary>
	/// メモリ内の初回候補一覧に対して現在の絞り込み文字列を適用し、<see cref="Suggestions"/> を更新します。
	/// </summary>
	private void ApplyInMemoryFilter() {
		if (this.Suggestions.IsDisposed) {
			return;
		}
		var text = this._filterText;
		IEnumerable<string> filtered = string.IsNullOrWhiteSpace(text)
			? this._initialValues
			: this._initialValues.Where(x => SearchTextNormalizer.Contains(x, text));
		this.Suggestions.Value = filtered.Take(MaxSuggestions).ToArray();
	}

	/// <summary>
	/// 進行中の初回ロードをキャンセルします。
	/// </summary>
	private void CancelInitialLoad() {
		var current = this._initialLoadCts;
		if (current is not null) {
			this._initialLoadCts = null;
			current.Cancel();
		}
	}

	/// <summary>
	/// 進行中のフィルタ再検索をキャンセルします。
	/// </summary>
	private void CancelFilterLoad() {
		var current = this._filterCts;
		if (current is not null) {
			this._filterCts = null;
			current.Cancel();
		}
	}

	/// <summary>
	/// 進行中タスクの有無に応じて <see cref="IsLoading"/> を更新します。
	/// </summary>
	private void UpdateLoadingState() {
		if (!this.IsLoading.IsDisposed) {
			this.IsLoading.Value = this._initialLoadCts is not null || this._filterCts is not null;
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing && this.DisposeState == DisposeState.NotDisposed) {
			this.CancelInitialLoad();
			this.CancelFilterLoad();
			this._disposeCts.Cancel();
			this._disposeCts.Dispose();
		}
		base.Dispose(disposing);
	}
}