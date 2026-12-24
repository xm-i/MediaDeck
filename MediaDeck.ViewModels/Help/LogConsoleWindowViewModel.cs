using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.Logging;

namespace MediaDeck.ViewModels.Help;

/// <summary>
/// アプリ内ログコンソールのViewModel。
/// 起動中のログをリアルタイムに表示し、絞り込み・詳細表示・コピーを行う。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class LogConsoleWindowViewModel : ViewModelBase {
	private readonly IAppLogBuffer _logBuffer;
	private readonly IClipboardService _clipboardService;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<AppLogEntry> _source = [];
	private readonly ISynchronizedView<AppLogEntry, AppLogEntry> _view;
	private readonly string _environmentInfo;
	private readonly string _userProfilePath;
	private long _lastSequence;

	/// <summary>
	/// <see cref="LogConsoleWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logBuffer">アプリ内ログバッファ</param>
	/// <param name="feedbackService">フィードバックサービス（環境情報の取得に使う）</param>
	/// <param name="clipboardService">クリップボードサービス</param>
	/// <param name="appPathProvider">アプリケーションパスプロバイダー</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public LogConsoleWindowViewModel(
		IAppLogBuffer logBuffer,
		IFeedbackService feedbackService,
		IClipboardService clipboardService,
		IAppPathProvider appPathProvider,
		IStringProvider stringProvider) {
		this._logBuffer = logBuffer;
		this._clipboardService = clipboardService;
		this._stringProvider = stringProvider;
		this._environmentInfo = feedbackService.GetEnvironmentInfo();
		this._userProfilePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		this.LogFolderPath = Path.Combine(appPathProvider.BaseDirectory, "log");

		this.LevelFilters = [
			new DisplayObject<AppLogLevel>(stringProvider.GetString("LogConsole_LevelFilter_All"), AppLogLevel.Verbose),
			new DisplayObject<AppLogLevel>(stringProvider.GetString("LogConsole_LevelFilter_WarningOrAbove"), AppLogLevel.Warning),
			new DisplayObject<AppLogLevel>(stringProvider.GetString("LogConsole_LevelFilter_ErrorOnly"), AppLogLevel.Error)
		];

		// 既定は警告以上（通常の動作ログに埋もれず、原因の調査に必要なものだけを出す）
		this.SelectedLevelFilter = new BindableReactiveProperty<DisplayObject<AppLogLevel>>(this.LevelFilters[1]).AddTo(this.CompositeDisposable);
		this.SearchText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsAutoScrollEnabled = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		// 外部の AI や Issue へ安心して貼り付けられるよう、ユーザー名は既定で伏せる
		this.MaskUserInformation = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.IncludeEnvironmentInfo = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.StatusMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.TotalCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.FilteredCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SelectedEntries = new BindableReactiveProperty<IReadOnlyList<AppLogEntry>>([]).AddTo(this.CompositeDisposable);
		this.HasSelectedEntries = this.SelectedEntries
			.Select(entries => entries.Count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.SelectedEntriesDetail = this.SelectedEntries
			.Select(FormatDetail)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		this._view = this._source.CreateView(x => x).AddTo(this.CompositeDisposable);
		this.Entries = this._view.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (sender, e) => h(e),
				h => this.Entries.CollectionChanged += h,
				h => this.Entries.CollectionChanged -= h)
			.Subscribe(_ => this.UpdateCounts())
			.AddTo(this.CompositeDisposable);

		// レベルとキーワードが変わるたびに絞り込み条件を付け直す
		this.SelectedLevelFilter
			.CombineLatest(this.SearchText, (level, keyword) => (MinimumLevel: level.Value, Keyword: keyword))
			.Subscribe(filter => {
				var keyword = filter.Keyword.Trim();
				this._view.AttachFilter(entry => Matches(entry, filter.MinimumLevel, keyword));
				this.UpdateCounts();
			})
			.AddTo(this.CompositeDisposable);

		this.SubscribeLogBuffer();

		this.CopySelectedCommand = this.HasSelectedEntries
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.CopySelectedCommand.Subscribe(_ => {
			var entries = SortBySequence(this.SelectedEntries.Value);
			if (entries.Length > 0) {
				this.CopyToClipboard(entries, this._stringProvider.GetPluralString("LogConsole_CopiedSelectedFormat", entries.Length));
			}
		}).AddTo(this.CompositeDisposable);

		this.CopyFilteredCommand = this.FilteredCount
			.Select(count => count > 0)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.CopyFilteredCommand.Subscribe(_ => {
			var entries = this._view.ToArray();
			if (entries.Length > 0) {
				this.CopyToClipboard(entries, this._stringProvider.GetPluralString("LogConsole_CopiedFilteredFormat", entries.Length));
			}
		}).AddTo(this.CompositeDisposable);

		this.ClearCommand = this.TotalCount
			.Select(count => count > 0)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.ClearCommand.Subscribe(_ => {
			this._logBuffer.Clear();
		}).AddTo(this.CompositeDisposable);

		this.OpenLogFolderCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.OpenLogFolderCommand.Subscribe(_ => {
			if (Directory.Exists(this.LogFolderPath)) {
				ShellUtility.ShellExecute(this.LogFolderPath);
			} else {
				this.StatusMessage.Value = this._stringProvider.GetString("LogConsole_LogFolderNotFound");
			}
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 選択可能なログレベルの絞り込み条件
	/// </summary>
	public IReadOnlyList<DisplayObject<AppLogLevel>> LevelFilters {
		get;
	}

	/// <summary>
	/// 選択中のログレベルの絞り込み条件（この値以上のレベルを表示する）
	/// </summary>
	public BindableReactiveProperty<DisplayObject<AppLogLevel>> SelectedLevelFilter {
		get;
	}

	/// <summary>
	/// 絞り込みのキーワード（メッセージ・発生源・例外の詳細から大文字小文字を区別せずに探す）
	/// </summary>
	public BindableReactiveProperty<string> SearchText {
		get;
	}

	/// <summary>
	/// 絞り込み後のログ一覧（古い順）
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<AppLogEntry> Entries {
		get;
	}

	/// <summary>
	/// 保持しているログの件数
	/// </summary>
	public BindableReactiveProperty<int> TotalCount {
		get;
	}

	/// <summary>
	/// 絞り込み後のログの件数
	/// </summary>
	public BindableReactiveProperty<int> FilteredCount {
		get;
	}

	/// <summary>
	/// 選択中のログ（一覧で Shift / Ctrl を使って複数選択できる。並びは選択した順）
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<AppLogEntry>> SelectedEntries {
		get;
	}

	/// <summary>
	/// ログを 1 件以上選択しているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasSelectedEntries {
		get;
	}

	/// <summary>
	/// 選択中のログの詳細（古い順に並べ、例外のメッセージ全文・スタックトレースを含む）
	/// </summary>
	public BindableReactiveProperty<string> SelectedEntriesDetail {
		get;
	}

	/// <summary>
	/// 新しいログが届いたときに末尾へ自動でスクロールするかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsAutoScrollEnabled {
		get;
	}

	/// <summary>
	/// コピー時にローカルパス中のユーザー名を伏せるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> MaskUserInformation {
		get;
	}

	/// <summary>
	/// コピー時にアプリのバージョンや OS などの環境情報を先頭に添えるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IncludeEnvironmentInfo {
		get;
	}

	/// <summary>
	/// 直前の操作の結果を伝えるメッセージ
	/// </summary>
	public BindableReactiveProperty<string> StatusMessage {
		get;
	}

	/// <summary>
	/// ログファイルの保存フォルダのパス
	/// </summary>
	public string LogFolderPath {
		get;
	}

	/// <summary>
	/// 選択中のログ（複数可）をまとめてコピーするコマンド
	/// </summary>
	public ReactiveCommand CopySelectedCommand {
		get;
	}

	/// <summary>
	/// 絞り込み後のログをまとめてコピーするコマンド
	/// </summary>
	public ReactiveCommand CopyFilteredCommand {
		get;
	}

	/// <summary>
	/// 表示中のログをクリアするコマンド
	/// </summary>
	public ReactiveCommand ClearCommand {
		get;
	}

	/// <summary>
	/// ログファイルの保存フォルダを開くコマンド
	/// </summary>
	public ReactiveCommand OpenLogFolderCommand {
		get;
	}

	/// <summary>
	/// ログが絞り込み条件に一致するかどうかを判定します。
	/// </summary>
	/// <param name="entry">判定するログ</param>
	/// <param name="minimumLevel">表示する最低のログレベル</param>
	/// <param name="keyword">キーワード（空の場合はレベルのみで判定する）</param>
	/// <returns>一致する場合は <c>true</c></returns>
	internal static bool Matches(AppLogEntry entry, AppLogLevel minimumLevel, string keyword) {
		if (entry.Level < minimumLevel) {
			return false;
		}
		if (string.IsNullOrEmpty(keyword)) {
			return true;
		}
		return Contains(entry.Message, keyword)
			|| Contains(entry.Category, keyword)
			|| Contains(entry.ExceptionDetail, keyword);
	}

	/// <summary>
	/// 選択中のログを詳細欄に表示する文字列にします。
	/// </summary>
	/// <param name="entries">選択中のログ</param>
	/// <returns>古い順に 1 件ずつ改行でつないだ詳細。選択がない場合は空文字列</returns>
	private static string FormatDetail(IReadOnlyList<AppLogEntry> entries) {
		return entries.Count == 0
			? string.Empty
			: string.Join(Environment.NewLine, SortBySequence(entries).Select(AppLogTextFormatter.FormatEntry));
	}

	/// <summary>
	/// ログを記録された順（通し番号の昇順）に並べ替えます。
	/// </summary>
	/// <param name="entries">並べ替えるログ</param>
	/// <returns>並べ替えたログ</returns>
	private static AppLogEntry[] SortBySequence(IReadOnlyList<AppLogEntry> entries) {
		// 一覧で選んだ順に関係なく、記録された順で読めるようにする
		return [.. entries.OrderBy(entry => entry.Sequence)];
	}

	/// <summary>
	/// 大文字小文字を区別せずに文字列を含むかどうかを判定します。
	/// </summary>
	/// <param name="text">対象の文字列</param>
	/// <param name="keyword">探す文字列</param>
	/// <returns>含む場合は <c>true</c></returns>
	private static bool Contains(string? text, string keyword) {
		return text?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true;
	}

	/// <summary>
	/// ログバッファの追加・クリアを購読し、現在保持しているログを読み込みます。
	/// </summary>
	private void SubscribeLogBuffer() {
		var added = this._logBuffer.EntryAdded;
		var cleared = this._logBuffer.Cleared;
		// ログはどのスレッドからも届くため、一覧の更新は UI スレッドで行う
		if (SynchronizationContext.Current != null) {
			added = added.ObserveOnCurrentSynchronizationContext();
			cleared = cleared.ObserveOnCurrentSynchronizationContext();
		}

		// 取りこぼしを防ぐため、購読を開始してから現在の内容を取り出す（重複は通し番号で除く）
		added.Subscribe(this.AppendEntry).AddTo(this.CompositeDisposable);
		cleared.Subscribe(_ => this.ResetEntries()).AddTo(this.CompositeDisposable);

		var snapshot = this._logBuffer.GetSnapshot().Where(entry => entry.Sequence > this._lastSequence).ToArray();
		if (snapshot.Length > 0) {
			this._source.AddRange(snapshot);
			this._lastSequence = snapshot[^1].Sequence;
			this.TrimToCapacity();
			this.UpdateCounts();
		}
	}

	/// <summary>
	/// 届いたログを一覧の末尾へ追加します。
	/// </summary>
	/// <param name="entry">追加するログ</param>
	private void AppendEntry(AppLogEntry entry) {
		if (entry.Sequence <= this._lastSequence) {
			return;
		}
		this._lastSequence = entry.Sequence;
		this._source.Add(entry);
		this.TrimToCapacity();
		this.UpdateCounts();
	}

	/// <summary>
	/// 一覧をバッファと同じ件数に保つため、古いログから取り除きます。
	/// </summary>
	private void TrimToCapacity() {
		var overflow = this._source.Count - this._logBuffer.Capacity;
		if (overflow <= 0) {
			return;
		}
		// 取り除くログを選択から外す（一覧は通し番号の昇順のため、境界の番号以下が取り除く対象になる）
		var removedMaxSequence = this._source[overflow - 1].Sequence;
		var selected = this.SelectedEntries.Value;
		if (selected.Any(entry => entry.Sequence <= removedMaxSequence)) {
			this.SelectedEntries.Value = [.. selected.Where(entry => entry.Sequence > removedMaxSequence)];
		}
		this._source.RemoveRange(0, overflow);
	}

	/// <summary>
	/// バッファがクリアされたときに一覧と選択を空にします。
	/// </summary>
	private void ResetEntries() {
		this.SelectedEntries.Value = [];
		this._source.Clear();
		this.StatusMessage.Value = string.Empty;
		this.UpdateCounts();
	}

	/// <summary>
	/// 保持件数と絞り込み後の件数を更新します。
	/// </summary>
	private void UpdateCounts() {
		this.TotalCount.Value = this._source.Count;
		this.FilteredCount.Value = ((ICollection<AppLogEntry>)this.Entries).Count;
	}

	/// <summary>
	/// ログを共有用のテキストに整形してクリップボードへコピーします。
	/// </summary>
	/// <param name="entries">コピーするログ</param>
	/// <param name="successMessage">成功時に表示するメッセージ</param>
	private void CopyToClipboard(IReadOnlyList<AppLogEntry> entries, string successMessage) {
		var text = AppLogTextFormatter.FormatForSharing(entries, new AppLogShareOptions {
			MaskUserInformation = this.MaskUserInformation.Value,
			UserProfilePath = this._userProfilePath,
			EnvironmentInfo = this.IncludeEnvironmentInfo.Value ? this._environmentInfo : null
		});

		try {
			this._clipboardService.SetText(text);
			this.StatusMessage.Value = successMessage;
		} catch (Exception) {
			// 他のアプリがクリップボードを使用中などで失敗することがある
			this.StatusMessage.Value = this._stringProvider.GetString("LogConsole_CopyFailed");
		}
	}
}